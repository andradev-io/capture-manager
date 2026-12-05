// Proof of concept: send the window Capture Manager is showing to browsers over WebRTC (peer to peer, encrypted
// end to end by DTLS-SRTP). NOT a product feature: see .claude/docs/remote-share-poc.md.
//
//   dotnet run -- --app ws://127.0.0.1:<app port> [--port 8788] [--max-viewers 3]
//
// It is one more viewer of the app (reads the H.264 frames from the app's local WebSocket) and re-sends them
// over WebRTC without re-encoding. This process serves only the viewer page and the connection hand-shake
// (offer / answer); the video never passes through whatever carries that hand-shake.
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SIPSorcery.Net;
using SIPSorceryMedia.Abstractions;

namespace CcmWebRtcPoc;

internal static class Program
{
    private const string CookieName = "cm_share";
    private const int VideoClockRate = 90000;
    private const string H264Format = "level-asymmetry-allowed=1;packetization-mode=1;profile-level-id=42e01f";
    private static readonly ConcurrentDictionary<string, Viewer> Viewers = new();
    private static readonly string Token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)).Replace('+', '-').Replace('/', '_').TrimEnd('=');
    private static volatile string _lastState = "{\"show\":false,\"paused\":false}";
    private static volatile bool _focused;
    private static volatile bool _paused;
    private static long _lastFrameAt;
    private static ClientWebSocket _appSocket;
    private static int _maxViewers = 3;

    private static async Task Main(string[] args)
    {
        var appUrl = Read(args, "--app", "ws://127.0.0.1:47800");
        var port = int.Parse(Read(args, "--port", "8788"));
        _maxViewers = int.Parse(Read(args, "--max-viewers", "3"));

        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        // Loopback only: whatever exposes the hand-shake (a tunnel, later a small public service) runs on this machine.
        builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, port));
        var web = builder.Build();

        web.Use(async (context, next) =>
        {
            context.Response.Headers["Cache-Control"] = "no-store";
            context.Response.Headers["Referrer-Policy"] = "no-referrer";
            if (context.Request.Query.TryGetValue("k", out var key))
            {
                if (!SameSecret(key)) { context.Response.StatusCode = 403; await context.Response.WriteAsync("This link is not valid."); return; }
                // Secret out of the address bar; the cookie is what the page's requests carry from here on.
                var secure = context.Request.Headers["X-Forwarded-Proto"] == "https";
                context.Response.Cookies.Append(CookieName, Token, new CookieOptions { HttpOnly = true, SameSite = SameSiteMode.Strict, Secure = secure, Path = "/" });
                context.Response.Redirect("/");
                return;
            }
            if (!SameSecret(context.Request.Cookies[CookieName])) { context.Response.StatusCode = 403; await context.Response.WriteAsync("Ask the presenter for a share link."); return; }
            await next();
        });
        web.MapGet("/", () => Results.File(Path.Combine(AppContext.BaseDirectory, "viewer.html"), "text/html; charset=utf-8"));
        web.MapPost("/offer", CreateOfferAsync);
        web.MapPost("/answer", AcceptAnswer);
        web.MapPost("/stats", LogStats);

        Log($"hand-shake server on http://127.0.0.1:{port}, at most {_maxViewers} viewer(s)");
        Log($"share path (append to the public address): /?k={Token}");
        _ = Task.Run(() => PumpAppFramesAsync(appUrl));
        _ = Task.Run(WatchStateAsync);
        await web.RunAsync();
    }

    // ------------------------------------------------------------------ hand-shake

    private static async Task<IResult> CreateOfferAsync()
    {
        if (Viewers.Count >= _maxViewers)
        {
            Log($"viewer refused: limit of {_maxViewers} reached");
            return Results.StatusCode(503);
        }

        var id = Guid.NewGuid().ToString("N");
        var connection = new RTCPeerConnection(new RTCConfiguration
        {
            // STUN only tells each side its public address; no video goes through it.
            iceServers = new List<RTCIceServer> { new RTCIceServer { urls = "stun:stun.l.google.com:19302" } },
        });
        var viewer = new Viewer(id, connection);
        // Browsers answer H.264 with a format line; without the same line in the offer the answer is refused.
        connection.addTrack(new MediaStreamTrack(new VideoFormat(VideoCodecsEnum.H264, 96, VideoClockRate, H264Format), MediaStreamStatusEnum.SendOnly));
        viewer.State = await connection.createDataChannel("state");
        viewer.State.onopen += () => viewer.SendState(_lastState);

        var candidates = new ConcurrentQueue<string>();
        connection.onicecandidate += candidate => { if (candidate != null) candidates.Enqueue(candidate.toJSON()); };
        connection.onconnectionstatechange += state =>
        {
            Log($"viewer {id[..6]}: {state}");
            if (state == RTCPeerConnectionState.connected) RequestKeyFrame();
            if (state is RTCPeerConnectionState.failed or RTCPeerConnectionState.closed or RTCPeerConnectionState.disconnected) Remove(id);
        };

        var offer = connection.createOffer(null);
        await connection.setLocalDescription(offer);
        Viewers[id] = viewer;
        // Give address discovery a moment, so the offer already carries the public address.
        var clock = Stopwatch.StartNew();
        while (connection.iceGatheringState != RTCIceGatheringState.complete && clock.ElapsedMilliseconds < 2500) await Task.Delay(50);
        // Abandoned hand-shakes must not hold a viewer slot.
        _ = Task.Delay(TimeSpan.FromSeconds(30)).ContinueWith(_ => { if (connection.connectionState != RTCPeerConnectionState.connected) Remove(id); });
        return Results.Json(new { id, sdp = offer.sdp, candidates = candidates.ToArray() });
    }

    private static async Task<IResult> AcceptAnswer(HttpRequest request)
    {
        var body = await JsonSerializer.DeserializeAsync<JsonElement>(request.Body);
        if (!Viewers.TryGetValue(body.GetProperty("id").GetString() ?? "", out var viewer)) return Results.NotFound();

        var result = viewer.Connection.setRemoteDescription(new RTCSessionDescriptionInit { type = RTCSdpType.answer, sdp = body.GetProperty("sdp").GetString() });
        if (result != SetDescriptionResultEnum.OK) { Log($"viewer {viewer.Id[..6]}: answer refused ({result})"); return Results.BadRequest(); }
        return Results.Ok();
    }

    // What the viewer's browser measured: the only way to see, from here, how the remote side is doing.
    private static async Task<IResult> LogStats(HttpRequest request)
    {
        using var reader = new StreamReader(request.Body);
        var text = await reader.ReadToEndAsync();
        if (text.Length < 600) Log("viewer reports " + text);
        return Results.Ok();
    }

    private static void Remove(string id)
    {
        if (!Viewers.TryRemove(id, out var viewer)) return;
        try { viewer.Connection.close(); } catch (Exception) { }
        Log($"viewer {id[..6]} gone ({Viewers.Count} now)");
    }

    // ------------------------------------------------------------------ frames from the app

    private static async Task PumpAppFramesAsync(string appUrl)
    {
        var buffer = new byte[8 * 1024 * 1024];
        while (true)
        {
            try
            {
                using var socket = new ClientWebSocket();
                await socket.ConnectAsync(new Uri(appUrl), CancellationToken.None);
                _appSocket = socket;
                Log("connected to the app at " + appUrl);
                var lastFrame = Stopwatch.GetTimestamp();
                while (socket.State == WebSocketState.Open)
                {
                    var count = 0;
                    WebSocketReceiveResult part;
                    do
                    {
                        part = await socket.ReceiveAsync(new ArraySegment<byte>(buffer, count, buffer.Length - count), CancellationToken.None);
                        count += part.Count;
                    } while (!part.EndOfMessage);
                    if (part.MessageType == WebSocketMessageType.Close) break;
                    if (part.MessageType == WebSocketMessageType.Text) { PublishState(Encoding.UTF8.GetString(buffer, 0, count)); continue; }
                    if (count < 3) continue;
                    Volatile.Write(ref _lastFrameAt, Stopwatch.GetTimestamp());
                    if (Viewers.IsEmpty) continue;

                    var now = Stopwatch.GetTimestamp();
                    var duration = (uint)Math.Clamp((now - lastFrame) * VideoClockRate / Stopwatch.Frequency, 1, VideoClockRate);
                    lastFrame = now;
                    // App frame layout: [0] = 1 (video), [1] bit 0 = key frame, [2..] = H.264 Annex-B access unit.
                    var accessUnit = new byte[count - 2];
                    Buffer.BlockCopy(buffer, 2, accessUnit, 0, accessUnit.Length);
                    foreach (var viewer in Viewers.Values) viewer.SendVideo(duration, accessUnit);
                }
            }
            catch (Exception ex)
            {
                Log("app connection lost: " + ex.Message);
            }
            _appSocket = null;
            PublishState("{\"focused\":false}");
            await Task.Delay(2000);
        }
    }

    // Remote viewers get only "show the picture or not" and "paused": never the window title, the process name
    // or the window handle the app's own page receives.
    private static void PublishState(string appMessage)
    {
        using var document = JsonDocument.Parse(appMessage);
        _focused = document.RootElement.TryGetProperty("focused", out var f) ? f.GetBoolean() : document.RootElement.TryGetProperty("focusedTitle", out _);
        _paused = document.RootElement.TryGetProperty("paused", out var p) && p.GetBoolean();
        RefreshState();
        if (_focused) RequestKeyFrame();
    }

    // The app decides what leaves the machine: with "keep the last window" it keeps sending frames while no picked
    // window is focused, otherwise it stops. So the picture is shown while a picked window is focused or frames
    // are still arriving, and never while paused.
    private static void RefreshState()
    {
        var framesArriving = Stopwatch.GetElapsedTime(Volatile.Read(ref _lastFrameAt)) < TimeSpan.FromMilliseconds(700);
        var state = JsonSerializer.Serialize(new { show = !_paused && (_focused || framesArriving), paused = _paused });
        if (state == _lastState) return;
        _lastState = state;
        Log("state " + state);
        foreach (var viewer in Viewers.Values) viewer.SendState(state);
    }

    private static async Task WatchStateAsync()
    {
        while (true)
        {
            await Task.Delay(200);
            try { RefreshState(); } catch (Exception) { }
        }
    }

    private static void RequestKeyFrame()
    {
        var socket = _appSocket;
        if (socket?.State != WebSocketState.Open) return;
        _ = socket.SendAsync(Encoding.ASCII.GetBytes("key"), WebSocketMessageType.Text, true, CancellationToken.None);
    }

    private static bool SameSecret(string candidate)
        => candidate != null && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(candidate), Encoding.UTF8.GetBytes(Token));

    private static string Read(string[] args, string name, string fallback)
    {
        var index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : fallback;
    }

    private static void Log(string text) => Console.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {text}");

    private sealed class Viewer(string id, RTCPeerConnection connection)
    {
        public string Id { get; } = id;
        public RTCPeerConnection Connection { get; } = connection;
        public RTCDataChannel State { get; set; }

        public void SendVideo(uint duration, byte[] accessUnit)
        {
            if (Connection.connectionState != RTCPeerConnectionState.connected) return;
            try { Connection.SendVideo(duration, accessUnit); } catch (Exception) { }
        }

        public void SendState(string state)
        {
            try { if (State?.readyState == RTCDataChannelState.open) State.send(state); } catch (Exception) { }
        }
    }
}
