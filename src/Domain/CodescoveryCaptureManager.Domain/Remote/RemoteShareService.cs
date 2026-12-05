using System;
using System.Buffers.Text;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using CodescoveryCaptureManager.Domain.Diagnostics;
using CodescoveryCaptureManager.Domain.Interfaces;
using CodescoveryCaptureManager.Domain.Profiles;
using CodescoveryCaptureManager.Domain.Services;
using CodescoveryCaptureManager.Domain.Streaming;

namespace CodescoveryCaptureManager.Domain.Remote
{
    /// <summary>
    /// "Invite" sender: one share at a time, viewers approved by hand, one WebRTC peer per allowed viewer.
    /// Design: .claude/plans/remote-invite-design.md; app-side doc: .claude/docs/invite.md.
    /// </summary>
    /// <remarks>
    /// Threading: one lock (<c>_gate</c>) guards share and viewer state and is never held while calling out
    /// (transport, peers, encoder, events). Events are raised in order on one background loop. Frames go through a
    /// latest-wins slot and one sender loop, so the encoder thread never waits. Every timer uses <see cref="TimeProvider"/>.
    /// Privacy: never logs the link, code, secret, token, viewer names, SDP or addresses.
    /// </remarks>
    internal sealed class RemoteShareService : IRemoteShareService
    {
        private const int VideoClockRate = 90_000;
        private const uint FirstFrameDuration = VideoClockRate / 30;
        private static readonly TimeSpan ReadyTimeout = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan GoodbyeTimeout = TimeSpan.FromSeconds(2);
        private static readonly TimeSpan StateRefreshInterval = TimeSpan.FromMilliseconds(200);
        internal static readonly TimeSpan PolicyCheckInterval = TimeSpan.FromSeconds(60);
        internal static readonly string EndedViewState = new RemoteViewState(false, false).ToJson();
        private static readonly TimeSpan[] ReconnectBackoff = { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(8) };

        private readonly IRemoteSharePolicy _policy;
        private readonly Func<AppSettings> _settings;
        private readonly IVideoStream _videoStream;
        private readonly IFocusBridge _focusBridge;
        private readonly RemoteShareOptions _options;
        private readonly TimeProvider _time;
        private readonly IInviteTransport _transport;
        private readonly IRemotePeerFactory _peers;
        private readonly RequestLimiter _keyFrames;
        private readonly long _epoch;

        private readonly object _gate = new object();
        private readonly Channel<Action> _events = Channel.CreateUnbounded<Action>(new UnboundedChannelOptions { SingleReader = true });
        private int _eventPumpStarted;

        private RemoteShareState _state = RemoteShareState.Off;
        private RemoteShareEndReason _lastEndReason = RemoteShareEndReason.None;
        private Session _session;
        private TaskCompletionSource<bool> _stopping;
        private int _encoderDemand;
        private long _lastFrameTimestamp = long.MinValue;
        private bool _disposed;

        /// <summary>
        /// Wait between the last state message and closing the peers, so SIPSorcery's SCTP sender can flush it
        /// (its shutdown does not wait for queued data). Tests set it to zero.
        /// </summary>
        internal TimeSpan EndFlushDelay { get; set; } = TimeSpan.FromMilliseconds(150);

        public RemoteShareService(IRemoteSharePolicy policy, IProfileService profiles, IVideoStream videoStream, IFocusBridge focusBridge, RemoteShareOptions options)
            : this(policy, () => profiles.Settings, videoStream, focusBridge, options, TimeProvider.System, new InviteSignalingClient(), new RemoteViewerConnectionFactory())
        {
            ArgumentNullException.ThrowIfNull(profiles);
        }

        internal RemoteShareService(IRemoteSharePolicy policy, Func<AppSettings> settings, IVideoStream videoStream, IFocusBridge focusBridge,
            RemoteShareOptions options, TimeProvider time, IInviteTransport transport, IRemotePeerFactory peers)
        {
            _policy = policy ?? throw new ArgumentNullException(nameof(policy));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _videoStream = videoStream ?? throw new ArgumentNullException(nameof(videoStream));
            _focusBridge = focusBridge ?? throw new ArgumentNullException(nameof(focusBridge));
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _time = time ?? throw new ArgumentNullException(nameof(time));
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _peers = peers ?? throw new ArgumentNullException(nameof(peers));
            _keyFrames = new RequestLimiter(options.KeyFrameRequestInterval);
            _epoch = time.GetTimestamp();
        }

        public event Action Changed;
        public event Action<RemoteJoinRequest> JoinRequested;
        public event Action<RemoteViewer> ViewerConnectFailed;

        public bool IsAvailable => !_policy.IsDisabled;

        public RemoteShareState State
        {
            get { lock (_gate) return _state; }
        }

        public RemoteShareInfo Current
        {
            get
            {
                lock (_gate)
                    return _state is RemoteShareState.Live or RemoteShareState.Reconnecting ? _session?.Info : null;
            }
        }

        public RemoteShareEndReason LastEndReason
        {
            get { lock (_gate) return _lastEndReason; }
        }

        public IReadOnlyList<RemoteViewer> Viewers
        {
            get
            {
                lock (_gate)
                    return _session == null
                        ? Array.Empty<RemoteViewer>()
                        : _session.Viewers.Values.OrderBy(v => v.Order).Select(v => v.Snapshot()).ToArray();
            }
        }

        // ------------------------------------------------------------------ start

        public async Task<RemoteShareStartResult> StartAsync(CancellationToken cancellationToken = default)
        {
            if (_policy.IsDisabled)
                return new RemoteShareStartResult(RemoteShareStartError.DisabledByPolicy, "Invite is turned off by your administrator.");

            var serviceUrl = _options.ServiceUrl;
            if (!InviteServiceAddress.IsUsable(serviceUrl))
                return new RemoteShareStartResult(RemoteShareStartError.ServiceNotConfigured, "Invite service not configured.");

            var session = new Session(serviceUrl);
            lock (_gate)
            {
                if (_disposed || _state != RemoteShareState.Off) return new RemoteShareStartResult(RemoteShareStartError.AlreadyLive);
                _session = session;
                _state = RemoteShareState.Starting;
            }
            RaiseChanged();

            var settings = _settings() ?? new AppSettings();
            var maxViewers = Math.Clamp(settings.InviteViewerLimit, RemoteShareOptions.MinViewerLimit, RemoteShareOptions.MaxViewerLimit);
            var lifetimeMinutes = Math.Clamp(settings.InviteLinkLifetimeMinutes, RemoteShareOptions.MinLinkLifetimeMinutes, RemoteShareOptions.MaxLinkLifetimeMinutes);
            var lifetime = TimeSpan.FromMinutes(lifetimeMinutes);

            IPresenterSocket socket = null;
            try
            {
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, session.Cancellation.Token);
                var request = new CreateShareRequest(InviteProtocol.Version, maxViewers,
                    Math.Clamp((int)lifetime.TotalSeconds, InviteProtocol.LifetimeSecondsMin, InviteProtocol.LifetimeSecondsMax));
                var response = await _transport.CreateShareAsync(serviceUrl, request, linked.Token).ConfigureAwait(false);
                if (response == null || !InviteProtocol.IsId(response.Code) || !InviteProtocol.IsSecret(response.PresenterToken))
                    throw new InviteServiceException(true, "Unexpected answer.");

                var secret = RandomNumberGenerator.GetBytes(InviteSeal.SecretBytes);
                var secretText = Base64Url.EncodeToString(secret);
                session.Code = response.Code;
                session.PresenterToken = response.PresenterToken;
                session.Seal = new InviteSeal(secret, response.Code);
                CryptographicOperations.ZeroMemory(secret);

                socket = await _transport.ConnectPresenterAsync(serviceUrl, response.Code, response.PresenterToken, linked.Token).ConfigureAwait(false);
                if (!await WaitForReadyAsync(socket, linked.Token).ConfigureAwait(false))
                    throw new InviteServiceException(true, "The service did not accept the presenter connection.");

                var now = _time.GetUtcNow();
                var expiresAt = Min(UnixTime.FromMilliseconds(response.ExpiresAt), now + lifetime);
                var limit = Math.Clamp(Math.Min(response.MaxViewers, maxViewers), RemoteShareOptions.MinViewerLimit, RemoteShareOptions.MaxViewerLimit);
                var info = new RemoteShareInfo(InviteServiceAddress.Link(serviceUrl, response.Code, secretText), now, expiresAt, limit);

                lock (_gate)
                {
                    if (_session != session || _state != RemoteShareState.Starting)
                    {
                        socket.Dispose();
                        return new RemoteShareStartResult(RemoteShareStartError.ServiceUnreachable, "Stopped while starting.");
                    }
                    session.Info = info;
                    session.Socket = socket;
                    _state = RemoteShareState.Live;
                }

                GoLive(session, socket, expiresAt - now);
                AppLog.Info($"Invite: share live (limit {limit}, {lifetimeMinutes} min).");
                return RemoteShareStartResult.Success;
            }
            catch (InviteServiceException ex)
            {
                socket?.Dispose();
                AppLog.Warning($"Invite: share not started. {ex.Message}");
                var refused = ex.Refused;
                FailStart(session, refused ? RemoteShareEndReason.ServiceRefused : RemoteShareEndReason.ServiceLost);
                return new RemoteShareStartResult(refused ? RemoteShareStartError.ServiceRefused : RemoteShareStartError.ServiceUnreachable, ex.Message);
            }
            catch (OperationCanceledException)
            {
                socket?.Dispose();
                FailStart(session, RemoteShareEndReason.UserStopped);
                return new RemoteShareStartResult(RemoteShareStartError.ServiceUnreachable, "Cancelled.");
            }
        }

        private async Task<bool> WaitForReadyAsync(IPresenterSocket socket, CancellationToken cancellationToken)
        {
            using var timeout = new CancellationTokenSource(ReadyTimeout, _time);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
            try
            {
                var message = WorkerMessage.TryParse(await socket.ReceiveAsync(linked.Token).ConfigureAwait(false));
                if (message?.T == WorkerMessageTypes.Ready) return true;
                // The service no longer knows the share (restarted: rooms live in memory only).
                if (message?.T == WorkerMessageTypes.Error && message.Code is "not-found" or "unauthorized" or "ended" or "expired")
                    throw new InviteServiceException(true, "The service no longer knows the share.", gone: true);
                return false;
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                return false;
            }
        }

        private void FailStart(Session session, RemoteShareEndReason reason)
        {
            lock (_gate)
            {
                if (_session != session || _state != RemoteShareState.Starting) return;
                _session = null;
                _state = RemoteShareState.Off;
                _lastEndReason = reason;
            }
            session.Cancellation.Cancel();
            RaiseChanged();
        }

        private void GoLive(Session session, IPresenterSocket socket, TimeSpan untilExpiry)
        {
            var token = session.Cancellation.Token;
            session.ExpiryTimer = _time.CreateTimer(_ => _ = StopIfCurrentAsync(session, RemoteShareEndReason.Expired), null, Max(untilExpiry, TimeSpan.Zero), Timeout.InfiniteTimeSpan);
            session.PingTimer = _time.CreateTimer(_ => Send(session, new BareMessage(WorkerMessageTypes.Ping)), null, _options.PingInterval, _options.PingInterval);
            session.StateTimer = _time.CreateTimer(_ => RefreshViewState(session), null, StateRefreshInterval, StateRefreshInterval);
            session.PolicyTimer = _time.CreateTimer(_ => CheckPolicy(session), null, PolicyCheckInterval, PolicyCheckInterval);

            _videoStream.FrameEncoded += OnFrameEncoded;
            _focusBridge.SharedViewStateChanged += OnSharedViewStateChanged;
            session.Subscribed = true;

            _ = Task.Run(() => ReceiveLoopAsync(session, socket), token);
            _ = Task.Run(() => SendFramesAsync(session), token);
            RefreshViewState(session);
            RaiseChanged();
        }

        // An administrator may turn Invite off while a share is live: the share ends within a minute.
        private void CheckPolicy(Session session)
        {
            bool disabled;
            try
            {
                disabled = _policy.IsDisabled;
            }
            catch (Exception ex)
            {
                AppLog.Error("Invite: reading the policy failed.", ex);
                return;
            }
            if (!disabled) return;
            AppLog.Info("Invite: turned off by policy while live; ending the share.");
            _ = StopIfCurrentAsync(session, RemoteShareEndReason.DisabledByPolicy);
        }

        // ------------------------------------------------------------------ stop

        public Task StopAsync(RemoteShareEndReason reason = RemoteShareEndReason.UserStopped)
        {
            Session session;
            TaskCompletionSource<bool> stopping;
            lock (_gate)
            {
                if (_state == RemoteShareState.Off) return Task.CompletedTask;
                if (_state == RemoteShareState.Stopping) return _stopping.Task;
                session = _session;
                _state = RemoteShareState.Stopping;
                stopping = _stopping = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            }
            _ = StopCoreAsync(session, reason, stopping);
            return stopping.Task;
        }

        // Any end (user, expiry, policy, service lost): pages drop the last picture at once instead of keeping it
        // until their own connection times out. Same message shape as always: no new fields.
        private async Task TellPeersEndedAsync(ViewerEntry[] viewers)
        {
            var told = false;
            foreach (var viewer in viewers)
            {
                if (viewer.Peer == null) continue;
                try
                {
                    viewer.Peer.SendState(EndedViewState);
                    told = true;
                }
                catch (Exception ex)
                {
                    AppLog.Error("Invite: telling a viewer the share ended failed.", ex);
                }
            }
            if (told && EndFlushDelay > TimeSpan.Zero) await Task.Delay(EndFlushDelay, _time).ConfigureAwait(false);
        }

        private Task StopIfCurrentAsync(Session session, RemoteShareEndReason reason)
        {
            lock (_gate)
                if (_session != session) return Task.CompletedTask;
            return StopAsync(reason);
        }

        private async Task StopCoreAsync(Session session, RemoteShareEndReason reason, TaskCompletionSource<bool> stopping)
        {
            try
            {
                RaiseChanged();
                if (session.Subscribed)
                {
                    _videoStream.FrameEncoded -= OnFrameEncoded;
                    _focusBridge.SharedViewStateChanged -= OnSharedViewStateChanged;
                }
                session.DisposeTimers();

                ViewerEntry[] viewers;
                IPresenterSocket socket;
                lock (_gate)
                {
                    viewers = session.Viewers.Values.ToArray();
                    session.Viewers.Clear();
                    session.Watching = Array.Empty<IRemotePeer>();
                    socket = session.Socket;
                    session.Socket = null;
                }
                await TellPeersEndedAsync(viewers).ConfigureAwait(false);
                foreach (var viewer in viewers) viewer.Close();

                if (socket != null)
                {
                    using var goodbye = new CancellationTokenSource(GoodbyeTimeout, _time);
                    await SendSafeAsync(socket, InviteProtocol.Serialize(new BareMessage(WorkerMessageTypes.End)), goodbye.Token).ConfigureAwait(false);
                    await socket.CloseAsync(goodbye.Token).ConfigureAwait(false);
                    socket.Dispose();
                }
                session.Cancellation.Cancel();
            }
            catch (Exception ex)
            {
                AppLog.Error("Invite: stopping the share failed.", ex);
            }
            finally
            {
                lock (_gate)
                {
                    if (_session == session) _session = null;
                    _state = RemoteShareState.Off;
                    _lastEndReason = reason;
                }
                UpdateEncoderDemand();
                AppLog.Info($"Invite: share ended ({reason}).");
                RaiseChanged();
                stopping.TrySetResult(true);
            }
        }

        public void Dispose()
        {
            lock (_gate)
            {
                if (_disposed) return;
                _disposed = true;
            }
            _ = StopAsync(RemoteShareEndReason.AppClosing);
        }

        // ------------------------------------------------------------------ presenter socket

        private async Task ReceiveLoopAsync(Session session, IPresenterSocket socket)
        {
            try
            {
                while (true)
                {
                    var text = await socket.ReceiveAsync(session.Cancellation.Token).ConfigureAwait(false);
                    if (text == null) break;
                    HandleMessage(session, text);
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                AppLog.Warning($"Invite: connection to the service failed. {ex.GetType().Name}");
            }
            OnSocketLost(session, socket);
        }

        private void HandleMessage(Session session, string text)
        {
            var message = WorkerMessage.TryParse(text);
            if (message == null)
            {
                AppLog.Warning("Invite: unreadable message from the service ignored.");
                return;
            }

            switch (message.T)
            {
                case WorkerMessageTypes.Join:
                    OnJoin(session, message);
                    break;
                case WorkerMessageTypes.Answer:
                    OnAnswer(session, message);
                    break;
                case WorkerMessageTypes.Left:
                    OnLeft(session, message.ViewerId);
                    break;
                case WorkerMessageTypes.Error:
                    OnServiceError(session, message);
                    break;
                case WorkerMessageTypes.Ended:
                    AppLog.Info($"Invite: the service ended the share ({(message.Reason == "expired" ? "expired" : "replaced")}).");
                    _ = StopIfCurrentAsync(session, message.Reason == "expired" ? RemoteShareEndReason.Expired : RemoteShareEndReason.ServiceRefused);
                    break;
            }
        }

        private void OnSocketLost(Session session, IPresenterSocket socket)
        {
            lock (_gate)
            {
                if (_session != session || _state != RemoteShareState.Live || session.Socket != socket) return;
                session.Socket = null;
                _state = RemoteShareState.Reconnecting;
            }
            socket.Dispose();
            AppLog.Warning("Invite: connection to the service lost, reconnecting.");
            RaiseChanged();
            _ = ReconnectAsync(session);
        }

        private async Task ReconnectAsync(Session session)
        {
            using var grace = new CancellationTokenSource(_options.ReconnectGrace, _time);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(grace.Token, session.Cancellation.Token);
            var token = linked.Token;
            for (var attempt = 0; !token.IsCancellationRequested; attempt++)
            {
                IPresenterSocket socket = null;
                try
                {
                    await Task.Delay(ReconnectBackoff[Math.Min(attempt, ReconnectBackoff.Length - 1)], _time, token).ConfigureAwait(false);
                    socket = await _transport.ConnectPresenterAsync(session.ServiceUrl, session.Code, session.PresenterToken, token).ConfigureAwait(false);
                    if (await WaitForReadyAsync(socket, token).ConfigureAwait(false) && TryResume(session, socket))
                    {
                        AppLog.Info("Invite: reconnected to the service.");
                        return;
                    }
                    socket.Dispose();
                }
                catch (InviteServiceException ex) when (ex.Gone)
                {
                    socket?.Dispose();
                    AppLog.Warning("Invite: the service no longer knows the share, ending it.");
                    await StopIfReconnectingAsync(session).ConfigureAwait(false);
                    return;
                }
                catch (InviteServiceException)
                {
                    // Connection error or 5xx: try again within the grace.
                    socket?.Dispose();
                }
                catch (OperationCanceledException)
                {
                    socket?.Dispose();
                    break;
                }
            }

            AppLog.Warning("Invite: the service stayed unreachable, ending the share.");
            await StopIfReconnectingAsync(session).ConfigureAwait(false);
        }

        private Task StopIfReconnectingAsync(Session session)
        {
            lock (_gate)
                if (_session != session || _state != RemoteShareState.Reconnecting) return Task.CompletedTask;
            return StopAsync(RemoteShareEndReason.ServiceLost);
        }

        private bool TryResume(Session session, IPresenterSocket socket)
        {
            lock (_gate)
            {
                if (_session != session || _state != RemoteShareState.Reconnecting) return false;
                session.Socket = socket;
                _state = RemoteShareState.Live;
            }
            _ = Task.Run(() => ReceiveLoopAsync(session, socket));
            RaiseChanged();
            return true;
        }

        private void Send<T>(Session session, T message)
        {
            IPresenterSocket socket;
            lock (_gate) socket = session.Socket;
            if (socket == null) return;
            _ = SendSafeAsync(socket, InviteProtocol.Serialize(message), session.Cancellation.Token);
        }

        private async Task SendAsync<T>(Session session, T message)
        {
            IPresenterSocket socket;
            lock (_gate) socket = session.Socket;
            if (socket == null) return;
            await SendSafeAsync(socket, InviteProtocol.Serialize(message), session.Cancellation.Token).ConfigureAwait(false);
        }

        private static async Task SendSafeAsync(IPresenterSocket socket, string json, CancellationToken cancellationToken)
        {
            try
            {
                await socket.SendAsync(json, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException || ex is ObjectDisposedException || ex is InviteServiceException)
            {
                // Lost connection: the receive loop notices and reconnects.
            }
        }

        // ------------------------------------------------------------------ viewers

        private void OnJoin(Session session, WorkerMessage message)
        {
            if (_policy.IsDisabled)
            {
                // The administrator turned Invite off while the share was live.
                AppLog.Warning("Invite: turned off by policy, ending the share.");
                _ = StopIfCurrentAsync(session, RemoteShareEndReason.DisabledByPolicy);
                return;
            }
            var viewerId = message.ViewerId;
            if (!InviteProtocol.IsId(viewerId)) return;
            lock (_gate)
            {
                if (_session != session || _state != RemoteShareState.Live || session.Viewers.ContainsKey(viewerId)) return;
            }

            var name = OpenJoin(session, viewerId, message.Sealed);
            if (name == null)
            {
                // Wrong secret or tampered: refused silently, the presenter never sees it.
                AppLog.Info("Invite: join refused (link not valid).");
                Send(session, new DecisionMessage(viewerId, false, InviteProtocol.InvalidLinkReason));
                return;
            }

            var request = new RemoteJoinRequest(viewerId, name, _time.GetUtcNow());
            lock (_gate)
            {
                if (_session != session || session.Viewers.ContainsKey(viewerId)) return;
                session.Viewers[viewerId] = new ViewerEntry(viewerId, name, request.RequestedAt, ++session.ViewerOrder);
            }
            AppLog.Info("Invite: someone asks to join.");
            Raise(() => JoinRequested?.Invoke(request));
            RaiseChanged();
        }

        private static string OpenJoin(Session session, string viewerId, string sealedText)
        {
            if (!session.Seal.TryOpen(InviteProtocol.PurposeJoin, viewerId, sealedText, InviteProtocol.MaxJoinSealedChars, out var plaintext)) return null;
            try
            {
                return ViewerNameSanitizer.Sanitize(JsonSerializer.Deserialize<JoinPlaintext>(plaintext, InviteProtocol.Json)?.Name);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        public RemoteDecisionResult Allow(string viewerId)
        {
            Session session;
            ViewerEntry viewer;
            lock (_gate)
            {
                session = _session;
                if (session == null || _state != RemoteShareState.Live) return RemoteDecisionResult.NotLive;
                if (viewerId == null || !session.Viewers.TryGetValue(viewerId, out viewer) || viewer.Status != RemoteViewerStatus.Waiting) return RemoteDecisionResult.UnknownViewer;
                if (session.ActiveCount >= session.Info.MaxViewers) return RemoteDecisionResult.ShareFull;

                viewer.Status = RemoteViewerStatus.Connecting;
                viewer.Since = _time.GetUtcNow();
                viewer.HandshakeTimer = _time.CreateTimer(_ => FailViewer(session, viewer, "no answer"), null, _options.HandshakeTimeout, Timeout.InfiniteTimeSpan);
            }
            UpdateEncoderDemand();
            RaiseChanged();
            _ = Task.Run(() => ConnectViewerAsync(session, viewer));
            return RemoteDecisionResult.Done;
        }

        // The offer (with this machine's addresses) exists only after Allow.
        private async Task ConnectViewerAsync(Session session, ViewerEntry viewer)
        {
            try
            {
                await SendAsync(session, new DecisionMessage(viewer.Id, true)).ConfigureAwait(false);
                if (!IsConnecting(session, viewer)) return;

                var peer = _peers.Create(_options.StunServers);
                lock (_gate)
                {
                    if (_session != session || viewer.Status != RemoteViewerStatus.Connecting || !session.Viewers.ContainsKey(viewer.Id))
                    {
                        peer.Dispose();
                        return;
                    }
                    viewer.Peer = peer;
                }
                peer.Connected += () => OnPeerConnected(session, viewer);
                peer.Lost += () => OnPeerLost(session, viewer);
                peer.KeyFrameRequested += OnKeyFrameRequested;
                peer.StateChannelOpened += () => SendCurrentState(session, peer);

                var sdp = await peer.CreateOfferAsync(_options.IceGatheringTimeout, session.Cancellation.Token).ConfigureAwait(false);
                if (!IsConnecting(session, viewer)) return;

                var sealedOffer = session.Seal.Seal(InviteProtocol.PurposeOffer, viewer.Id, InviteProtocol.Serialize(new SdpPlaintext(sdp)));
                if (sealedOffer.Length > InviteProtocol.MaxSdpSealedChars)
                {
                    FailViewer(session, viewer, "offer too large");
                    return;
                }
                lock (_gate) viewer.OfferSent = true;
                await SendAsync(session, new OfferMessage(viewer.Id, sealedOffer)).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                AppLog.Warning($"Invite: connection offer failed. {ex.GetType().Name}");
                FailViewer(session, viewer, "offer failed");
            }
        }

        private bool IsConnecting(Session session, ViewerEntry viewer)
        {
            lock (_gate)
                return _session == session && viewer.Status == RemoteViewerStatus.Connecting && session.Viewers.ContainsKey(viewer.Id);
        }

        private void OnAnswer(Session session, WorkerMessage message)
        {
            IRemotePeer peer;
            ViewerEntry viewer;
            lock (_gate)
            {
                if (_session != session || message.ViewerId == null || !session.Viewers.TryGetValue(message.ViewerId, out viewer)) return;
                if (viewer.Status != RemoteViewerStatus.Connecting || !viewer.OfferSent || viewer.AnswerApplied || viewer.Peer == null) return;
                viewer.AnswerApplied = true;
                peer = viewer.Peer;
            }

            string sdp = null;
            if (session.Seal.TryOpen(InviteProtocol.PurposeAnswer, viewer.Id, message.Sealed, InviteProtocol.MaxSdpSealedChars, out var plaintext))
            {
                try
                {
                    sdp = JsonSerializer.Deserialize<SdpPlaintext>(plaintext, InviteProtocol.Json)?.Sdp;
                }
                catch (JsonException)
                {
                }
            }

            if (sdp == null || !peer.TrySetAnswer(sdp))
            {
                FailViewer(session, viewer, "answer refused");
                return;
            }

            lock (_gate)
            {
                if (viewer.Status != RemoteViewerStatus.Connecting) return;
                viewer.ConnectTimer = _time.CreateTimer(_ => FailViewer(session, viewer, "connect timeout"), null, _options.ConnectTimeout, Timeout.InfiniteTimeSpan);
            }
        }

        private void OnPeerConnected(Session session, ViewerEntry viewer)
        {
            int watching;
            lock (_gate)
            {
                if (_session != session || viewer.Status != RemoteViewerStatus.Connecting || !session.Viewers.ContainsKey(viewer.Id)) return;
                viewer.Status = RemoteViewerStatus.Watching;
                viewer.Since = _time.GetUtcNow();
                viewer.DisposeTimers();
                session.RebuildWatching();
                watching = session.Watching.Length;
            }
            _videoStream.RequestKeyFrame();
            SendCurrentState(session, viewer.Peer);
            AppLog.Info($"Invite: viewer watching ({watching} now).");
            RaiseChanged();
        }

        private void OnPeerLost(Session session, ViewerEntry viewer)
        {
            RemoteViewerStatus status;
            RemoteViewer snapshot;
            lock (_gate)
            {
                if (_session != session || !session.Viewers.ContainsKey(viewer.Id)) return;
                status = viewer.Status;
                snapshot = viewer.Snapshot();
            }
            if (status == RemoteViewerStatus.Connecting)
            {
                FailViewer(session, viewer, "connection failed");
                return;
            }
            // `failed` (not `remove`): the page says the connection failed, not that the presenter removed the viewer.
            // The service frees the slot and closes the viewer's socket.
            if (!DropViewer(session, viewer.Id)) return;
            Send(session, new ViewerCommandMessage(WorkerMessageTypes.Failed, viewer.Id));
            AppLog.Info("Invite: viewer connection lost.");
            // Same event as a failed connect; Status = Watching tells the UI an established connection was lost.
            Raise(() => ViewerConnectFailed?.Invoke(snapshot));
        }

        /// <summary>Allowed viewer that did not get connected (handshake or connect timeout, bad answer): slot freed, service told.</summary>
        private void FailViewer(Session session, ViewerEntry viewer, string why)
        {
            RemoteViewer snapshot;
            lock (_gate)
            {
                if (_session != session || viewer.Status != RemoteViewerStatus.Connecting || !session.Viewers.Remove(viewer.Id)) return;
                snapshot = viewer.Snapshot();
            }
            viewer.Close();
            Send(session, new ViewerCommandMessage(WorkerMessageTypes.Failed, viewer.Id));
            UpdateEncoderDemand();
            AppLog.Info($"Invite: viewer could not connect ({why}).");
            Raise(() => ViewerConnectFailed?.Invoke(snapshot));
            RaiseChanged();
        }

        public RemoteDecisionResult Deny(string viewerId)
        {
            Session session;
            lock (_gate)
            {
                session = _session;
                if (session == null || _state != RemoteShareState.Live) return RemoteDecisionResult.NotLive;
                if (viewerId == null || !session.Viewers.TryGetValue(viewerId, out var viewer) || viewer.Status != RemoteViewerStatus.Waiting) return RemoteDecisionResult.UnknownViewer;
                session.Viewers.Remove(viewerId);
            }
            Send(session, new DecisionMessage(viewerId, false));
            RaiseChanged();
            return RemoteDecisionResult.Done;
        }

        public RemoteDecisionResult Remove(string viewerId)
        {
            Session session;
            lock (_gate)
            {
                session = _session;
                if (session == null || _state is not (RemoteShareState.Live or RemoteShareState.Reconnecting)) return RemoteDecisionResult.NotLive;
                if (viewerId == null || !session.Viewers.TryGetValue(viewerId, out var viewer) || viewer.Status == RemoteViewerStatus.Waiting) return RemoteDecisionResult.UnknownViewer;
            }
            if (!DropViewer(session, viewerId)) return RemoteDecisionResult.UnknownViewer;
            Send(session, new ViewerCommandMessage(WorkerMessageTypes.Remove, viewerId));
            AppLog.Info("Invite: viewer removed by the presenter.");
            return RemoteDecisionResult.Done;
        }

        private void OnLeft(Session session, string viewerId)
        {
            if (DropViewer(session, viewerId)) AppLog.Info("Invite: viewer left.");
        }

        private void OnServiceError(Session session, WorkerMessage message)
        {
            var code = message.Code ?? "unknown";
            // A viewer that already left (tab reloaded, socket closed) races with our last message for it: not a problem.
            if (code == "unknown-viewer")
            {
                DropViewer(session, message.ViewerId);
                return;
            }
            AppLog.Warning($"Invite: the service refused a message ({SafeCode(code)}).");
            if (message.ViewerId != null && code is "share-full" or "not-allowed")
                DropViewer(session, message.ViewerId);
        }

        // Error codes are a closed set in protocol.ts; anything else is not echoed into the log.
        private static string SafeCode(string code)
            => code.Length <= 24 && code.All(c => (c >= 'a' && c <= 'z') || c == '-') ? code : "unknown";

        /// <returns>True when the viewer existed and was removed.</returns>
        private bool DropViewer(Session session, string viewerId)
        {
            ViewerEntry viewer;
            lock (_gate)
            {
                if (_session != session || viewerId == null || !session.Viewers.TryGetValue(viewerId, out viewer)) return false;
                session.Viewers.Remove(viewerId);
                session.RebuildWatching();
            }
            viewer.Close();
            UpdateEncoderDemand();
            RaiseChanged();
            return true;
        }

        // ------------------------------------------------------------------ encoder demand and key frames

        private void UpdateEncoderDemand()
        {
            lock (_gate) _encoderDemand = _session?.ActiveCount ?? 0;
            // Each caller passes the latest value: the last call always carries the final count.
            _videoStream.SetRemoteViewerCount(Volatile.Read(ref _encoderDemand));
        }

        private void OnKeyFrameRequested()
        {
            if (_keyFrames.TryEnter(_time.GetElapsedTime(_epoch).Ticks)) _videoStream.RequestKeyFrame();
        }

        // ------------------------------------------------------------------ frames

        // Encoder thread: never waits. Latest frame wins; one sender loop per share does the sending.
        private void OnFrameEncoded(EncodedFrame frame)
        {
            Volatile.Write(ref _lastFrameTimestamp, _time.GetTimestamp());
            var session = Volatile.Read(ref _session);
            if (session == null || session.Watching.Length == 0 || frame?.Data == null) return;

            var replaced = Interlocked.Exchange(ref session.PendingFrame, frame);
            // A key frame overtaken by a delta frame would leave viewers without a picture until the next one.
            if (replaced != null && replaced.IsKeyFrame && !frame.IsKeyFrame) OnKeyFrameRequested();
            session.FrameSignal.Writer.TryWrite(true);
        }

        private async Task SendFramesAsync(Session session)
        {
            var reader = session.FrameSignal.Reader;
            var lastSent = 0L;
            try
            {
                while (await reader.WaitToReadAsync(session.Cancellation.Token).ConfigureAwait(false))
                {
                    reader.TryRead(out _);
                    var frame = Interlocked.Exchange(ref session.PendingFrame, null);
                    if (frame == null) continue;

                    var now = _time.GetTimestamp();
                    var duration = lastSent == 0 ? FirstFrameDuration : RtpDuration(now - lastSent, _time.TimestampFrequency);
                    lastSent = now;
                    foreach (var peer in session.Watching) peer.SendVideo(duration, frame.Data);
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                AppLog.Error("Invite: frame sender stopped.", ex);
            }
        }

        /// <summary>Elapsed time at 90 kHz, at least 1 and at most one second.</summary>
        internal static uint RtpDuration(long elapsedTimestampTicks, long timestampFrequency)
        {
            if (timestampFrequency <= 0) return FirstFrameDuration;
            var units = (double)elapsedTimestampTicks * VideoClockRate / timestampFrequency;
            return (uint)Math.Clamp(units, 1, VideoClockRate);
        }

        // ------------------------------------------------------------------ view state

        private void OnSharedViewStateChanged(SharedViewState state)
        {
            var session = Volatile.Read(ref _session);
            if (session == null) return;
            // Raised on the UI thread: do the sending elsewhere.
            ThreadPool.QueueUserWorkItem(_ => RefreshViewState(session));
        }

        private RemoteViewState CurrentViewState()
        {
            var lastFrame = Volatile.Read(ref _lastFrameTimestamp);
            TimeSpan? sinceLastFrame = lastFrame == long.MinValue ? null : _time.GetElapsedTime(lastFrame);
            return ViewStateReducer.Reduce(_focusBridge.SharedViewState, sinceLastFrame, _videoStream.IsShowingPicture);
        }

        private void RefreshViewState(Session session)
        {
            var state = CurrentViewState();
            IRemotePeer[] peers;
            bool shownAgain;
            lock (_gate)
            {
                if (_session != session || session.LastViewState == state) return;
                shownAgain = state.Show && session.LastViewState is { Show: false };
                session.LastViewState = state;
                peers = session.Viewers.Values.Select(v => v.Peer).Where(p => p != null).ToArray();
            }
            if (shownAgain) OnKeyFrameRequested();
            var json = state.ToJson();
            foreach (var peer in peers) peer.SendState(json);
        }

        private void SendCurrentState(Session session, IRemotePeer peer)
        {
            if (peer == null) return;
            RemoteViewState state;
            lock (_gate)
            {
                if (_session != session) return;
                state = session.LastViewState ?? CurrentViewState();
            }
            peer.SendState(state.ToJson());
        }

        // ------------------------------------------------------------------ events

        private void RaiseChanged() => Raise(() => Changed?.Invoke());

        private void Raise(Action action)
        {
            if (Interlocked.CompareExchange(ref _eventPumpStarted, 1, 0) == 0) _ = Task.Run(PumpEventsAsync);
            _events.Writer.TryWrite(action);
        }

        private async Task PumpEventsAsync()
        {
            await foreach (var action in _events.Reader.ReadAllAsync().ConfigureAwait(false))
            {
                try
                {
                    action();
                }
                catch (Exception ex)
                {
                    AppLog.Error("Invite: an event handler failed.", ex);
                }
            }
        }

        private static DateTimeOffset Min(DateTimeOffset a, DateTimeOffset b) => a < b ? a : b;

        private static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;

        // ------------------------------------------------------------------ state holders

        private sealed class Session
        {
            public Session(Uri serviceUrl)
            {
                ServiceUrl = serviceUrl;
            }

            public Uri ServiceUrl { get; }
            public CancellationTokenSource Cancellation { get; } = new CancellationTokenSource();
            public Channel<bool> FrameSignal { get; } = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite, SingleReader = true });
            public Dictionary<string, ViewerEntry> Viewers { get; } = new Dictionary<string, ViewerEntry>(StringComparer.Ordinal);

            public string Code { get; set; }
            public string PresenterToken { get; set; }
            public InviteSeal Seal { get; set; }
            public RemoteShareInfo Info { get; set; }
            public IPresenterSocket Socket { get; set; }
            public bool Subscribed { get; set; }
            public long ViewerOrder { get; set; }
            public RemoteViewState? LastViewState { get; set; }
            public ITimer ExpiryTimer { get; set; }
            public ITimer PingTimer { get; set; }
            public ITimer StateTimer { get; set; }
            public ITimer PolicyTimer { get; set; }

            public EncodedFrame PendingFrame;
            private IRemotePeer[] _watching = Array.Empty<IRemotePeer>();

            /// <summary>Peers of watching viewers; replaced (never mutated) so the sender loop reads it without the lock.</summary>
            public IRemotePeer[] Watching
            {
                get => Volatile.Read(ref _watching);
                set => Volatile.Write(ref _watching, value);
            }

            /// <summary>Connecting + watching: what counts against the limit and for encoder demand.</summary>
            public int ActiveCount => Viewers.Values.Count(v => v.Status != RemoteViewerStatus.Waiting);

            public void RebuildWatching()
                => Watching = Viewers.Values.Where(v => v.Status == RemoteViewerStatus.Watching && v.Peer != null).Select(v => v.Peer).ToArray();

            public void DisposeTimers()
            {
                ExpiryTimer?.Dispose();
                PingTimer?.Dispose();
                StateTimer?.Dispose();
                PolicyTimer?.Dispose();
            }
        }

        private sealed class ViewerEntry
        {
            public ViewerEntry(string id, string name, DateTimeOffset since, long order)
            {
                Id = id;
                Name = name;
                Since = since;
                Order = order;
            }

            public string Id { get; }
            public string Name { get; }
            public long Order { get; }
            public RemoteViewerStatus Status { get; set; } = RemoteViewerStatus.Waiting;
            public DateTimeOffset Since { get; set; }
            public IRemotePeer Peer { get; set; }
            public ITimer HandshakeTimer { get; set; }
            public ITimer ConnectTimer { get; set; }
            public bool OfferSent { get; set; }
            public bool AnswerApplied { get; set; }

            public RemoteViewer Snapshot() => new RemoteViewer(Id, Name, Status, Since);

            public void DisposeTimers()
            {
                HandshakeTimer?.Dispose();
                ConnectTimer?.Dispose();
            }

            public void Close()
            {
                DisposeTimers();
                Peer?.Dispose();
            }
        }
    }
}
