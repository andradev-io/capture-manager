#if DEBUG
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using CodescoveryCaptureManager.Domain.Diagnostics;
using CodescoveryCaptureManager.Domain.Interfaces;
using CodescoveryCaptureManager.Domain.Remote;

namespace CodescoveryCaptureManager.App.Remote
{
    /// <summary>
    /// Debug-only stand-in for the real service, registered by <c>Startup</c> only when CAPTURE_MANAGER_FAKE_INVITE=1.
    /// It never touches the network. Every event is raised from a thread-pool thread, like the real service.
    /// Script after Start (seconds): 5 "Ana", 8 "&lt;b&gt;Bo&lt;/b&gt;" with a direction override, 11 "Cy", 14 "Dee", 17 "Eve", 18 "Fay", 19 "Gus" join.
    /// Allow: Connecting, Watching after 1.5 s; a name starting with "Dee" fails 3 s later (ViewerConnectFailed, status Connecting); "Eve", "Fay" and "Gus" connect, then drop 4 s later (ViewerConnectFailed, status Watching).
    /// From 18 s the share is Reconnecting for 5 s, every 20 s. The first share lasts min(settings lifetime, 300 s), the second and
    /// later ones 15 s, to see expiry (CAPTURE_MANAGER_FAKE_INVITE_LIFETIME_SECONDS overrides). Other variables:
    /// CAPTURE_MANAGER_FAKE_INVITE_AVAILABLE=0 (IsAvailable false), CAPTURE_MANAGER_FAKE_INVITE_ERROR=&lt;RemoteShareStartError&gt;.
    /// </summary>
    internal sealed class FakeRemoteShareService : IRemoteShareService
    {
        private static readonly string[] Names = { "Ana", "<b>Bo</b> ‮dcba", "Cy", "Dee", "Eve", "Fay", "Gus" };

        private readonly object _gate = new();
        private readonly IProfileService _profiles;
        private readonly List<RemoteViewer> _viewers = new();
        private CancellationTokenSource _cancel;
        private RemoteShareState _state = RemoteShareState.Off;
        private RemoteShareInfo _info;
        private RemoteShareEndReason _lastEnd = RemoteShareEndReason.None;
        private int _starts;

        public FakeRemoteShareService(IProfileService profiles) => _profiles = profiles;

        public bool IsAvailable => Environment.GetEnvironmentVariable("CAPTURE_MANAGER_FAKE_INVITE_AVAILABLE") != "0";

        public RemoteShareState State { get { lock (_gate) return _state; } }

        public RemoteShareInfo Current { get { lock (_gate) return _state is RemoteShareState.Live or RemoteShareState.Reconnecting ? _info : null; } }

        public RemoteShareEndReason LastEndReason { get { lock (_gate) return _lastEnd; } }

        public IReadOnlyList<RemoteViewer> Viewers { get { lock (_gate) return _viewers.ToList(); } }

        public event Action Changed;

        public event Action<RemoteJoinRequest> JoinRequested;

        public event Action<RemoteViewer> ViewerConnectFailed;

        public async Task<RemoteShareStartResult> StartAsync(CancellationToken cancellationToken = default)
        {
            CancellationToken token;
            lock (_gate)
            {
                if (_state != RemoteShareState.Off) return new RemoteShareStartResult(RemoteShareStartError.AlreadyLive);
                _state = RemoteShareState.Starting;
                _cancel = new CancellationTokenSource();
                token = _cancel.Token;
                _starts++;
            }
            Raise();
            AppLog.Info("Fake invite: StartAsync.");

            try
            {
                await Task.Delay(800, token);
            }
            catch (OperationCanceledException)
            {
                return new RemoteShareStartResult(RemoteShareStartError.None);
            }

            if (Enum.TryParse<RemoteShareStartError>(Environment.GetEnvironmentVariable("CAPTURE_MANAGER_FAKE_INVITE_ERROR"), out var error) && error != RemoteShareStartError.None)
            {
                // Like the real service: a failed start ends in Off with an end reason (ServiceLost / ServiceRefused), no share was live.
                lock (_gate)
                {
                    _state = RemoteShareState.Off;
                    _lastEnd = error == RemoteShareStartError.ServiceRefused ? RemoteShareEndReason.ServiceRefused : RemoteShareEndReason.ServiceLost;
                }
                Raise();
                return new RemoteShareStartResult(error);
            }

            var settings = _profiles.Settings;
            var lifetime = TimeSpan.FromSeconds(LifetimeSeconds(settings.InviteLinkLifetimeMinutes));
            lock (_gate)
            {
                if (_state != RemoteShareState.Starting) return new RemoteShareStartResult(RemoteShareStartError.None);
                var now = DateTimeOffset.UtcNow;
                var link = new Uri($"https://invite.example.invalid/s/{Token(16)}#k={Token(32)}");
                _info = new RemoteShareInfo(link, now, now + lifetime, Math.Clamp(settings.InviteViewerLimit, RemoteShareOptions.MinViewerLimit, RemoteShareOptions.MaxViewerLimit));
                _state = RemoteShareState.Live;
            }
            Raise();
            _ = Task.Run(() => RunScriptAsync(lifetime, token));
            return RemoteShareStartResult.Success;
        }

        private int LifetimeSeconds(int settingsMinutes)
        {
            if (int.TryParse(Environment.GetEnvironmentVariable("CAPTURE_MANAGER_FAKE_INVITE_LIFETIME_SECONDS"), out var forced) && forced > 0) return forced;
            return _starts == 1 ? Math.Min(settingsMinutes * 60, 300) : 15;
        }

        private async Task RunScriptAsync(TimeSpan lifetime, CancellationToken token)
        {
            _ = Task.Run(() => ReconnectLoopAsync(token));
            try
            {
                var seconds = new[] { 5, 8, 11, 14, 17, 18, 19 };
                var elapsed = 0;
                for (var i = 0; i < Names.Length; i++)
                {
                    await Task.Delay(TimeSpan.FromSeconds(seconds[i] - elapsed), token);
                    elapsed = seconds[i];
                    AddJoin(Names[i]);
                }
                await Task.Delay(lifetime - TimeSpan.FromSeconds(elapsed) > TimeSpan.Zero ? lifetime - TimeSpan.FromSeconds(elapsed) : TimeSpan.Zero, token);
                End(RemoteShareEndReason.Expired);
            }
            catch (OperationCanceledException)
            {
                // Stopped.
            }
        }

        // First at 18 s, then every 20 s: the service connection drops for 5 s (Reconnecting), then is back.
        private async Task ReconnectLoopAsync(CancellationToken token)
        {
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(18), token);
                while (true)
                {
                    SetState(RemoteShareState.Reconnecting);
                    await Task.Delay(TimeSpan.FromSeconds(5), token);
                    SetState(RemoteShareState.Live);
                    await Task.Delay(TimeSpan.FromSeconds(15), token);
                }
            }
            catch (OperationCanceledException)
            {
                // Stopped.
            }
        }

        private void SetState(RemoteShareState state)
        {
            lock (_gate)
            {
                if (_state is not (RemoteShareState.Live or RemoteShareState.Reconnecting)) return;
                _state = state;
            }
            Raise();
        }

        private void AddJoin(string name)
        {
            RemoteViewer viewer;
            lock (_gate)
            {
                if (_state is not (RemoteShareState.Live or RemoteShareState.Reconnecting)) return;
                viewer = new RemoteViewer(Token(16), name, RemoteViewerStatus.Waiting, DateTimeOffset.UtcNow);
                _viewers.Add(viewer);
            }
            JoinRequested?.Invoke(new RemoteJoinRequest(viewer.Id, viewer.Name, viewer.Since));
            Raise();
        }

        public Task StopAsync(RemoteShareEndReason reason = RemoteShareEndReason.UserStopped)
        {
            AppLog.Info($"Fake invite: StopAsync({reason}).");
            End(reason);
            return Task.CompletedTask;
        }

        private void End(RemoteShareEndReason reason)
        {
            lock (_gate)
            {
                if (_state == RemoteShareState.Off) return;
                _cancel?.Cancel();
                _viewers.Clear();
                _info = null;
                _state = RemoteShareState.Off;
                _lastEnd = reason;
            }
            Raise();
        }

        public RemoteDecisionResult Allow(string viewerId)
        {
            RemoteViewer viewer;
            CancellationToken token;
            lock (_gate)
            {
                if (_state is not (RemoteShareState.Live or RemoteShareState.Reconnecting)) return RemoteDecisionResult.NotLive;
                token = _cancel.Token;
                viewer = _viewers.FirstOrDefault(v => v.Id == viewerId && v.Status == RemoteViewerStatus.Waiting);
                if (viewer == null) return RemoteDecisionResult.UnknownViewer;
                if (_viewers.Count(v => v.Status != RemoteViewerStatus.Waiting) >= _info.MaxViewers) return RemoteDecisionResult.ShareFull;
                Replace(viewer, viewer with { Status = RemoteViewerStatus.Connecting });
            }
            Raise();
            _ = Task.Run(() => ConnectAsync(viewer, token));
            return RemoteDecisionResult.Done;
        }

        private async Task ConnectAsync(RemoteViewer viewer, CancellationToken token)
        {
            try
            {
                var fails = viewer.Name.StartsWith("Dee", StringComparison.Ordinal);
                await Task.Delay(fails ? 3000 : 1500, token);
                RemoteViewer current;
                lock (_gate)
                {
                    current = _viewers.FirstOrDefault(v => v.Id == viewer.Id && v.Status == RemoteViewerStatus.Connecting);
                    if (current == null) return;
                    if (fails) _viewers.Remove(current);
                    else Replace(current, current with { Status = RemoteViewerStatus.Watching });
                }
                if (fails) ViewerConnectFailed?.Invoke(current);
                Raise();
                if (!fails && (viewer.Name.StartsWith("Eve", StringComparison.Ordinal) || viewer.Name.StartsWith("Fay", StringComparison.Ordinal) || viewer.Name.StartsWith("Gus", StringComparison.Ordinal))) await DropWatcherAsync(viewer.Id, token);
            }
            catch (OperationCanceledException)
            {
                // Stopped.
            }
        }

        // A watcher whose connection drops later: removed, and raised through ViewerConnectFailed with status Watching.
        private async Task DropWatcherAsync(string viewerId, CancellationToken token)
        {
            await Task.Delay(4000, token);
            RemoteViewer dropped;
            lock (_gate)
            {
                dropped = _viewers.FirstOrDefault(v => v.Id == viewerId && v.Status == RemoteViewerStatus.Watching);
                if (dropped == null) return;
                _viewers.Remove(dropped);
            }
            ViewerConnectFailed?.Invoke(dropped);
            Raise();
        }

        public RemoteDecisionResult Deny(string viewerId) => Drop(viewerId, RemoteViewerStatus.Waiting);

        public RemoteDecisionResult Remove(string viewerId)
        {
            var result = Drop(viewerId, RemoteViewerStatus.Connecting);
            return result == RemoteDecisionResult.UnknownViewer ? Drop(viewerId, RemoteViewerStatus.Watching) : result;
        }

        private RemoteDecisionResult Drop(string viewerId, RemoteViewerStatus status)
        {
            lock (_gate)
            {
                if (_state is not (RemoteShareState.Live or RemoteShareState.Reconnecting)) return RemoteDecisionResult.NotLive;
                if (_viewers.RemoveAll(v => v.Id == viewerId && v.Status == status) == 0) return RemoteDecisionResult.UnknownViewer;
            }
            Raise();
            return RemoteDecisionResult.Done;
        }

        private void Replace(RemoteViewer old, RemoteViewer replacement) => _viewers[_viewers.IndexOf(old)] = replacement;

        private void Raise() => Task.Run(() => Changed?.Invoke());

        private static string Token(int bytes)
            => Convert.ToBase64String(RandomNumberGenerator.GetBytes(bytes)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

        public void Dispose()
        {
            lock (_gate) _cancel?.Cancel();
        }
    }
}
#endif
