using System;
using System.Buffers.Text;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using CodescoveryCaptureManager.Domain.Interfaces;
using CodescoveryCaptureManager.Domain.Profiles;
using CodescoveryCaptureManager.Domain.Remote;
using CodescoveryCaptureManager.Domain.Streaming;
using CodescoveryCaptureManager.Domain.Structs;
using SharpDX.Direct3D11;
using Xunit;

namespace CodescoveryCaptureManager.Domain.Tests.Remote
{
    internal sealed class FakePresenterSocket : IPresenterSocket
    {
        private readonly Channel<string> _incoming = Channel.CreateUnbounded<string>();

        public ConcurrentQueue<string> Sent { get; } = new ConcurrentQueue<string>();
        public bool Closed { get; private set; }
        public bool Disposed { get; private set; }

        public void Push(string json) => _incoming.Writer.TryWrite(json);

        public void Push(object message) => Push(JsonSerializer.Serialize(message, InviteProtocol.Json));

        /// <summary>The service went away: the next receive returns null.</summary>
        public void Drop() => _incoming.Writer.TryComplete();

        public Task SendAsync(string json, CancellationToken cancellationToken)
        {
            Sent.Enqueue(json);
            return Task.CompletedTask;
        }

        public async Task<string> ReceiveAsync(CancellationToken cancellationToken)
        {
            try
            {
                return await _incoming.Reader.ReadAsync(cancellationToken);
            }
            catch (ChannelClosedException)
            {
                return null;
            }
        }

        public Task CloseAsync(CancellationToken cancellationToken)
        {
            Closed = true;
            _incoming.Writer.TryComplete();
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            Disposed = true;
            _incoming.Writer.TryComplete();
        }

        public IReadOnlyList<JsonElement> SentMessages()
            => Sent.Select(s => JsonDocument.Parse(s).RootElement.Clone()).ToArray();

        public IReadOnlyList<JsonElement> SentOfType(string type)
            => SentMessages().Where(m => m.GetProperty("t").GetString() == type).ToArray();
    }

    internal sealed class FakeTransport : IInviteTransport
    {
        public const string Code = "oKGio6SlpqeoqaqrrK2urw";
        public const string Token = "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8";

        private readonly ManualTimeProvider _time;

        public FakeTransport(ManualTimeProvider time)
        {
            _time = time;
        }

        public int CreateCalls;
        public int ConnectCalls;
        public CreateShareRequest LastRequest { get; private set; }
        public InviteServiceException CreateFailure { get; set; }
        /// <summary>Connects fail (unreachable) while true.</summary>
        public bool ConnectFails { get; set; }
        /// <summary>Thrown by every connect while set (takes precedence over <see cref="ConnectFails"/>).</summary>
        public InviteServiceException ConnectFailure { get; set; }
        /// <summary>First frame on a new socket instead of ready, e.g. an error not-found.</summary>
        public object FirstFrame { get; set; }
        public bool SendReady { get; set; } = true;
        public int ServiceMaxViewers { get; set; } = 10;
        public List<FakePresenterSocket> Sockets { get; } = new List<FakePresenterSocket>();
        public FakePresenterSocket Socket => Sockets.LastOrDefault();

        public Task<CreateShareResponse> CreateShareAsync(Uri serviceUrl, CreateShareRequest request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref CreateCalls);
            LastRequest = request;
            if (CreateFailure != null) throw CreateFailure;
            var expiresAt = _time.GetUtcNow().AddSeconds(request.LifetimeSeconds).ToUnixTimeMilliseconds();
            return Task.FromResult(new CreateShareResponse(Code, Token, expiresAt, Math.Min(ServiceMaxViewers, request.MaxViewers)));
        }

        public Task<IPresenterSocket> ConnectPresenterAsync(Uri serviceUrl, string code, string presenterToken, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref ConnectCalls);
            if (ConnectFailure != null) throw ConnectFailure;
            if (ConnectFails) throw new InviteServiceException(false, "unreachable");
            var socket = new FakePresenterSocket();
            if (FirstFrame != null) socket.Push(FirstFrame);
            else if (SendReady) socket.Push(new { t = "ready", code, expiresAt = 0, maxViewers = 5 });
            lock (Sockets) Sockets.Add(socket);
            return Task.FromResult<IPresenterSocket>(socket);
        }
    }

    internal sealed class FakePeer : IRemotePeer
    {
        public event Action Connected;
        public event Action Lost;
        public event Action KeyFrameRequested;
        public event Action StateChannelOpened;

        public int OffersCreated;
        public string AppliedAnswer { get; private set; }
        public bool AcceptAnswer { get; set; } = true;
        public bool Disposed { get; private set; }
        public ConcurrentQueue<string> States { get; } = new ConcurrentQueue<string>();
        /// <summary>"state:{json}" and "dispose" in call order.</summary>
        public ConcurrentQueue<string> Calls { get; } = new ConcurrentQueue<string>();
        public ConcurrentQueue<(uint Duration, byte[] Data)> Video { get; } = new ConcurrentQueue<(uint, byte[])>();

        public Task<string> CreateOfferAsync(TimeSpan iceGatheringTimeout, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref OffersCreated);
            return Task.FromResult("v=0\r\no=- 1 0 IN IP4 127.0.0.1\r\n");
        }

        public bool TrySetAnswer(string sdp)
        {
            AppliedAnswer = sdp;
            return AcceptAnswer;
        }

        public void SendVideo(uint durationRtpUnits, byte[] accessUnit) => Video.Enqueue((durationRtpUnits, accessUnit));

        public void SendState(string json)
        {
            States.Enqueue(json);
            Calls.Enqueue("state:" + json);
        }

        public void RaiseConnected() => Connected?.Invoke();
        public void RaiseLost() => Lost?.Invoke();
        public void RaiseKeyFrameRequested() => KeyFrameRequested?.Invoke();
        public void RaiseStateChannelOpened() => StateChannelOpened?.Invoke();

        public void Dispose()
        {
            Disposed = true;
            Calls.Enqueue("dispose");
        }
    }

    internal sealed class FakePeerFactory : IRemotePeerFactory
    {
        public List<FakePeer> Created { get; } = new List<FakePeer>();

        public IRemotePeer Create(IReadOnlyList<string> stunServers)
        {
            var peer = new FakePeer();
            lock (Created) Created.Add(peer);
            return peer;
        }

        public FakePeer Last
        {
            get { lock (Created) return Created.LastOrDefault(); }
        }

        public int Count
        {
            get { lock (Created) return Created.Count; }
        }
    }

    internal sealed class FakeVideoStream : IVideoStream
    {
        public event Action<EncodedFrame> FrameEncoded;

        public int RemoteViewerCount;
        public int KeyFrameRequests;

        public VideoStreamStats Stats => VideoStreamStats.Idle;

        public bool HasSubscribers => FrameEncoded != null;

        public bool IsShowingPicture { get; set; }

        public void SetViewerCount(int viewers)
        {
        }

        public void SetRemoteViewerCount(int viewers) => Volatile.Write(ref RemoteViewerCount, viewers);

        public void RequestKeyFrame() => Interlocked.Increment(ref KeyFrameRequests);

        public void Encode(bool keyFrame = false) => FrameEncoded?.Invoke(new EncodedFrame(new byte[] { 0, 0, 0, 1, 0x65 }, keyFrame));

        public void OnFrame(Texture2D frame, int contentWidth, int contentHeight)
        {
        }

        public void OnCaptureStopped()
        {
        }
    }

    internal sealed class FakeFocusBridge : IFocusBridge
    {
        public event Action<SharedViewState> SharedViewStateChanged;

        public bool IsRunning => false;
        public string Url => "http://127.0.0.1:47800/";
        public bool UsesAlternativePort => false;
        public int ViewerCount => 0;
        public SharedViewState SharedViewState { get; private set; } = SharedViewState.Blurred;

        public void Set(bool focused, bool paused)
        {
            SharedViewState = new SharedViewState(focused, paused);
            SharedViewStateChanged?.Invoke(SharedViewState);
        }

        public void Start()
        {
        }

        public void Publish(CapturableWindow focusedWindow) => Set(true, false);

        public void PublishBlurred() => Set(false, false);

        public void PublishPaused() => Set(false, true);

        public void Dispose()
        {
        }
    }

    internal sealed class FakePolicy : IRemoteSharePolicy
    {
        public bool IsDisabled { get; set; }
    }

    /// <summary>Everything a service test needs, wired together.</summary>
    internal sealed class RemoteShareRig : IDisposable
    {
        public ManualTimeProvider Time { get; } = new ManualTimeProvider();
        public FakePolicy Policy { get; } = new FakePolicy();
        public FakeVideoStream Video { get; } = new FakeVideoStream();
        public FakeFocusBridge Bridge { get; } = new FakeFocusBridge();
        public FakePeerFactory Peers { get; } = new FakePeerFactory();
        public FakeTransport Transport { get; }
        public RemoteShareOptions Options { get; } = new RemoteShareOptions { ServiceUrl = new Uri("http://127.0.0.1:8787") };
        public AppSettings Settings { get; set; } = new AppSettings();
        public RemoteShareService Service { get; }

        public ConcurrentQueue<RemoteJoinRequest> Joins { get; } = new ConcurrentQueue<RemoteJoinRequest>();
        public ConcurrentQueue<RemoteViewer> ConnectFailures { get; } = new ConcurrentQueue<RemoteViewer>();

        public RemoteShareRig()
        {
            Transport = new FakeTransport(Time);
            Service = new RemoteShareService(Policy, () => Settings, Video, Bridge, Options, Time, Transport, Peers) { EndFlushDelay = TimeSpan.Zero };
            Service.JoinRequested += Joins.Enqueue;
            Service.ViewerConnectFailed += ConnectFailures.Enqueue;
        }

        public FakePresenterSocket Socket => Transport.Socket;

        public async Task<RemoteShareInfo> StartLiveAsync()
        {
            var result = await Service.StartAsync();
            if (!result.Succeeded) throw new InvalidOperationException("Start failed: " + result.Error);
            return Service.Current;
        }

        public InviteSeal SealFromLink()
        {
            var link = Service.Current.Link;
            var secret = Base64Url.DecodeFromChars(link.Fragment.Substring("#k=".Length));
            return new InviteSeal(secret, FakeTransport.Code);
        }

        public static string ViewerId(int n) => Base64Url.EncodeToString(Enumerable.Repeat((byte)n, 16).ToArray());

        public void PushJoin(string viewerId, string name)
        {
            var sealedJoin = SealFromLink().Seal("join", viewerId, JsonSerializer.Serialize(new { name }));
            Socket.Push(new { t = "join", viewerId, @sealed = sealedJoin });
        }

        public async Task<string> JoinAsync(int n, string name = "Ana")
        {
            var id = ViewerId(n);
            PushJoin(id, name);
            await Wait.Until(() => Service.Viewers.Any(v => v.Id == id));
            return id;
        }

        /// <summary>Join, allow, offer sent, answer applied.</summary>
        public async Task<(string Id, FakePeer Peer)> AnsweredViewerAsync(int n)
        {
            var id = await JoinAsync(n);
            var before = Peers.Count;
            Assert.Equal(RemoteDecisionResult.Done, Service.Allow(id));
            await Wait.Until(() => Socket.SentOfType("offer").Any(m => m.GetProperty("viewerId").GetString() == id));
            var peer = Peers.Created[before];
            var timersBefore = Time.ActiveTimers;
            var answer = SealFromLink().Seal("answer", id, JsonSerializer.Serialize(new { sdp = "v=0\r\nanswer" }));
            Socket.Push(new { t = "answer", viewerId = id, @sealed = answer });
            await Wait.Until(() => peer.AppliedAnswer != null && Time.ActiveTimers > timersBefore);
            return (id, peer);
        }

        public async Task<(string Id, FakePeer Peer)> WatchingViewerAsync(int n)
        {
            var (id, peer) = await AnsweredViewerAsync(n);
            peer.RaiseConnected();
            await Wait.Until(() => Service.Viewers.Any(v => v.Id == id && v.Status == RemoteViewerStatus.Watching));
            return (id, peer);
        }

        /// <summary>Moves time in steps, letting background continuations run in between.</summary>
        public async Task AdvanceAsync(TimeSpan total, TimeSpan step)
        {
            for (var done = TimeSpan.Zero; done < total; done += step)
            {
                Time.Advance(step);
                await Task.Delay(15);
            }
        }

        public void Dispose() => Service.Dispose();
    }

    internal static class Wait
    {
        public static async Task Until(Func<bool> condition, int timeoutMs = 5000)
        {
            var deadline = Environment.TickCount64 + timeoutMs;
            while (!condition())
            {
                if (Environment.TickCount64 > deadline) throw new TimeoutException("Condition not met in time.");
                await Task.Delay(5);
            }
        }
    }
}
