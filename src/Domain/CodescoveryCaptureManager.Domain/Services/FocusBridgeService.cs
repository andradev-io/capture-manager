using CodescoveryCaptureManager.Domain.Diagnostics;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using CodescoveryCaptureManager.Domain.Interfaces;
using CodescoveryCaptureManager.Domain.Interop;
using CodescoveryCaptureManager.Domain.Remote;
using CodescoveryCaptureManager.Domain.Streaming;
using CodescoveryCaptureManager.Domain.Structs;

namespace CodescoveryCaptureManager.Domain.Services
{
    /// <summary>
    /// Loopback WebSocket server for browser pages: serves the web UI, tells which picked window is focused
    /// (text frames) and streams that window as H.264 (binary frames).
    /// Only windows the user picked are ever published, and only to allowed origins.
    /// </summary>
    internal sealed class FocusBridgeService : IFocusBridge
    {
        private const int TitleBufferSize = 1024;
        private const byte VideoFrameType = 1;
        private const byte KeyFrameFlag = 1;

        private const string AppInfoPath = "/app-info.json";
        private const string AppName = "Capture Manager";
        private static readonly string BlurredMessage = JsonSerializer.Serialize(new { focused = false });
        private static readonly string PausedMessage = JsonSerializer.Serialize(new { focused = false, paused = true });

        private readonly FocusBridgeOptions _options;
        private readonly IVideoStream _videoStream;
        private readonly StaticSiteResponder _site;
        private HttpListener _listener;
        private int _port;
        private readonly ConcurrentDictionary<Guid, ViewerConnection> _clients = new ConcurrentDictionary<Guid, ViewerConnection>();
        // A viewer that keeps losing frames would otherwise turn every frame into a key frame, for every viewer.
        private readonly RequestLimiter _lostFrameKeyFrames = new RequestLimiter(TimeSpan.FromSeconds(1));
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
        private readonly CancellationTokenSource _cancellationTokenSource = new CancellationTokenSource();
        private IntPtr _lastPublishedHandle = IntPtr.Zero;
        private volatile string _lastMessage = BlurredMessage;
        private bool _started;
        private volatile SharedViewState _sharedViewState = SharedViewState.Blurred;
        private static readonly SharedViewState FocusedViewState = new SharedViewState(true, false);
        private static readonly SharedViewState PausedViewState = new SharedViewState(false, true);

        public event Action<SharedViewState> SharedViewStateChanged;

        public SharedViewState SharedViewState => _sharedViewState;

        public FocusBridgeService(FocusBridgeOptions options, IVideoStream videoStream)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _videoStream = videoStream ?? throw new ArgumentNullException(nameof(videoStream));
            _site = new StaticSiteResponder(typeof(FocusBridgeService).Assembly);
            _port = _options.Port;
        }

        public bool IsRunning => _started;

        public string Url => UrlFor(_port);

        public bool UsesAlternativePort => _started && _port != _options.Port;

        private static string UrlFor(int port) => $"http://127.0.0.1:{port}/";

        public int ViewerCount => _clients.Count;

        public void Start()
        {
            if (_started) return;

            if (!CandidatePorts().Any(TryListen))
            {
                AppLog.Error("Web viewer not started: no local port could be opened.");
                return;
            }

            _started = true;
            _videoStream.FrameEncoded += OnFrameEncoded;
            _ = AcceptLoopAsync(_cancellationTokenSource.Token);
            AppLog.Info($"Web viewer listening on {Url}");
        }

        // The usual port, then fixed alternates far from it, then whatever port Windows hands out.
        private IEnumerable<int> CandidatePorts()
        {
            foreach (var port in BridgePorts.Candidates(_options.Port)) yield return port;
            yield return FindFreePort();
        }

        private bool TryListen(int port)
        {
            var listener = new HttpListener();
            try
            {
                listener.Prefixes.Add(UrlFor(port));
                listener.Start();
            }
            catch (Exception ex) when (ex is HttpListenerException || ex is InvalidOperationException || ex is ArgumentException)
            {
                listener.Abort();
                AppLog.Warning($"Port {port} cannot be used for the web viewer. {ex.Message}");
                return false;
            }

            _listener = listener;
            _port = port;
            return true;
        }

        private static int FindFreePort()
        {
            var probe = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
            try
            {
                probe.Start();
                return ((IPEndPoint)probe.LocalEndpoint).Port;
            }
            catch (System.Net.Sockets.SocketException)
            {
                return 0;
            }
            finally
            {
                probe.Stop();
            }
        }

        public void Publish(CapturableWindow focusedWindow)
        {
            PublishSharedViewState(FocusedViewState);
            if (!_started || focusedWindow.Handle == _lastPublishedHandle) return;

            _lastPublishedHandle = focusedWindow.Handle;
            _lastMessage = BuildMessage(focusedWindow);
            _videoStream.RequestKeyFrame();
            _ = BroadcastTextAsync(_lastMessage);
        }

        public void PublishBlurred()
        {
            PublishSharedViewState(SharedViewState.Blurred);
            PublishUnfocused(BlurredMessage);
        }

        public void PublishPaused()
        {
            PublishSharedViewState(PausedViewState);
            PublishUnfocused(PausedMessage);
        }

        // Remote viewers ("Invite") follow the same calls as local ones, even when the local port did not open.
        private void PublishSharedViewState(SharedViewState state)
        {
            if (_sharedViewState == state) return;
            _sharedViewState = state;
            SharedViewStateChanged?.Invoke(state);
        }

        private void PublishUnfocused(string message)
        {
            if (!_started || _lastMessage == message) return;

            _lastPublishedHandle = IntPtr.Zero;
            _lastMessage = message;
            _ = BroadcastTextAsync(_lastMessage);
        }

        private static string BuildMessage(CapturableWindow window)
        {
            var title = new StringBuilder(TitleBufferSize);
            NativeMethods.GetWindowText(window.Handle, title, title.Capacity);
            return JsonSerializer.Serialize(new
            {
                focused = true,
                focusedTitle = title.ToString(),
                processName = ReadProcessName(window),
                handle = window.Handle.ToInt64(),
            });
        }

        private static string ReadProcessName(CapturableWindow window)
        {
            try
            {
                return window.Process?.ProcessName;
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }

        private async Task AcceptLoopAsync(CancellationToken cancellationToken)
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                var context = await AcceptContextAsync();
                if (context == null) return;
                _ = HandleAsync(context, cancellationToken);
            }
        }

        private async Task<HttpListenerContext> AcceptContextAsync()
        {
            try
            {
                return await _listener.GetContextAsync();
            }
            catch (Exception ex) when (ex is HttpListenerException || ex is ObjectDisposedException || ex is InvalidOperationException)
            {
                return null;
            }
        }

        private async Task HandleAsync(HttpListenerContext context, CancellationToken cancellationToken)
        {
            if (!context.Request.IsWebSocketRequest)
            {
                await ServeSiteAsync(context);
                return;
            }

            if (!await RejectIfNotAllowedAsync(context)) return;

            try
            {
                var webSocketContext = await context.AcceptWebSocketAsync(null);
                await ServeClientAsync(webSocketContext.WebSocket, cancellationToken);
            }
            catch (Exception ex)
            {
                AppLog.Warning($"Focus bridge client failed. {ex.Message}");
            }
        }

        private async Task<bool> RejectIfNotAllowedAsync(HttpListenerContext context)
        {
            var statusCode = ResolveRejection(context.Request);
            if (statusCode == 0) return true;

            context.Response.StatusCode = statusCode;
            context.Response.Close();
            await Task.CompletedTask;
            return false;
        }

        private async Task ServeSiteAsync(HttpListenerContext context)
        {
            try
            {
                if (IsAppInfoRequest(context.Request))
                {
                    await WriteAppInfoAsync(context.Response);
                    return;
                }

                if (_site.IsAvailable)
                {
                    await _site.RespondAsync(context);
                    return;
                }

                context.Response.StatusCode = (int)HttpStatusCode.UpgradeRequired;
                context.Response.Close();
            }
            catch (Exception ex)
            {
                AppLog.Error("Focus bridge site failed.", ex);
            }
        }

        private static bool IsAppInfoRequest(HttpListenerRequest request)
            => request.HttpMethod == "GET" && request.Url.AbsolutePath == AppInfoPath;

        // What the page needs to label itself and pre-fill an issue: name and version, nothing about windows.
        private static async Task WriteAppInfoAsync(HttpListenerResponse response)
        {
            try
            {
                var payload = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new { name = AppName, version = AppVersion.Current }));
                response.ContentType = "application/json; charset=utf-8";
                response.ContentLength64 = payload.Length;
                response.Headers["X-Content-Type-Options"] = "nosniff";
                response.Headers["Cache-Control"] = "no-store";
                await response.OutputStream.WriteAsync(payload, 0, payload.Length);
            }
            finally
            {
                response.Close();
            }
        }

        private int ResolveRejection(HttpListenerRequest request)
        {
            if (!IsAllowedOrigin(request.Headers["Origin"])) return (int)HttpStatusCode.Forbidden;
            return 0;
        }

        private bool IsAllowedOrigin(string origin)
        {
            if (string.IsNullOrEmpty(origin)) return true;
            if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri)) return false;
            if (uri.IsLoopback) return true;
            return _options.AllowedOrigins.Contains(origin.TrimEnd('/'), StringComparer.OrdinalIgnoreCase);
        }

        private async Task ServeClientAsync(WebSocket socket, CancellationToken cancellationToken)
        {
            var clientId = Guid.NewGuid();
            var client = new ViewerConnection(socket, ViewerConnection.DefaultSendTimeout);
            _clients[clientId] = client;
            _videoStream.SetViewerCount(_clients.Count);
            AppLog.Info($"Viewer connected ({_clients.Count} now).");
            try
            {
                await client.SendTextAsync(_lastMessage, cancellationToken);
                _videoStream.RequestKeyFrame();
                await DrainUntilClosedAsync(socket, cancellationToken);
            }
            finally
            {
                _clients.TryRemove(clientId, out _);
                _videoStream.SetViewerCount(_clients.Count);
                AppLog.Info($"Viewer disconnected ({_clients.Count} now).");
                client.Dispose();
            }
        }

        // The only message a page may send: "key" = I lost frames, send a key frame.
        private async Task DrainUntilClosedAsync(WebSocket socket, CancellationToken cancellationToken)
        {
            var buffer = new byte[256];
            while (socket.State == WebSocketState.Open)
            {
                var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);
                if (result.MessageType == WebSocketMessageType.Close) return;
                if (IsKeyFrameRequest(buffer, result)) _videoStream.RequestKeyFrame();
            }
        }

        private static bool IsKeyFrameRequest(byte[] buffer, WebSocketReceiveResult result)
            => result.MessageType == WebSocketMessageType.Text && result.Count == 3 && Encoding.ASCII.GetString(buffer, 0, 3) == "key";

        private Task BroadcastTextAsync(string message)
            => ViewerConnection.BroadcastTextAsync(_clients.Values, message, _cancellationTokenSource.Token);

        private void OnFrameEncoded(EncodedFrame frame)
        {
            var payload = BuildVideoPayload(frame);
            var lostFrames = false;
            foreach (var client in _clients.Values)
                if (!client.TrySendVideo(payload, frame.IsKeyFrame, _cancellationTokenSource.Token))
                    lostFrames = true;
            if (lostFrames && _lostFrameKeyFrames.TryEnter(_clock.Elapsed.Ticks)) _videoStream.RequestKeyFrame();
        }

        private static byte[] BuildVideoPayload(EncodedFrame frame)
        {
            var payload = new byte[frame.Data.Length + 2];
            payload[0] = VideoFrameType;
            payload[1] = frame.IsKeyFrame ? KeyFrameFlag : (byte)0;
            Buffer.BlockCopy(frame.Data, 0, payload, 2, frame.Data.Length);
            return payload;
        }

        public void Dispose()
        {
            _cancellationTokenSource.Cancel();
            _videoStream.FrameEncoded -= OnFrameEncoded;
            if (_started) _listener?.Close();
            foreach (var client in _clients.Values) client.Dispose();
            _cancellationTokenSource.Dispose();
        }
    }
}
