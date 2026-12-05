using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using CodescoveryCaptureManager.Domain.Diagnostics;
using CodescoveryCaptureManager.Domain.Interfaces;
using CodescoveryCaptureManager.Domain.Remote;

namespace CodescoveryCaptureManager.App.Remote
{
    /// <summary>One person in the Invite lists (a snapshot; <see cref="ViewerItem"/> shows it in place). Order = first seen.</summary>
    internal sealed record ViewerRow(string Id, string Name, RemoteViewerStatus Status, bool IsFull, int Order, DateTimeOffset At)
    {
        /// <summary>When the request arrived (local time), so two people with the same name can be told apart.</summary>
        public string TimeText => At.ToLocalTime().ToString("HH:mm:ss");

        public string AskedText => $"Asked at {TimeText}";

        public bool IsWaiting => Status == RemoteViewerStatus.Waiting;

        public bool IsAllowed => !IsWaiting;

        public bool CanAllow => IsWaiting && !IsFull;

        public bool ShowFullReason => IsWaiting && IsFull;

        public string StatusText => Status switch
        {
            RemoteViewerStatus.Waiting => "Waiting",
            RemoteViewerStatus.Connecting => "Connecting",
            _ => "Watching",
        };

        public string AllowName => $"Allow {Name}";

        public string DenyName => $"Deny {Name}";

        public string RemoveName => $"Remove {Name}";

        // What screen readers and UI Automation read for a list row (the default would print every field, id included).
        public override string ToString() => $"{Name}, {StatusText}, asked at {TimeText}";

        public string ReasonText => "Viewer limit reached. Remove a viewer first.";
    }

    /// <summary>
    /// Everything the UI needs from <see cref="IRemoteShareService"/>, on the UI thread. The service raises its events on
    /// background threads: they are marshalled here, so views never see a cross-thread call. Nothing sent to the service
    /// carries a window title, process name or handle: the UI only passes viewer ids it was given.
    /// </summary>
    internal sealed class InviteController : IDisposable
    {
        private const int MaxShownNameLength = 40;
        private static readonly TimeSpan ExitWait = TimeSpan.FromSeconds(2);

        private readonly IRemoteShareService _service;
        private readonly Dispatcher _dispatcher;
        private RemoteShareState _lastState = RemoteShareState.Off;
        private int _stopRequested;
        private bool _disposed;
        private readonly Func<IntPtr> _anchorWindow;
        private static readonly TimeSpan DropGroupWindow = TimeSpan.FromSeconds(10);
        private readonly List<string> _lost = new();
        private readonly List<string> _failed = new();
        private DateTimeOffset _lastDrop = DateTimeOffset.MinValue;
        private bool _wasLive;
        private JoinPromptWindow _prompt;
        private readonly Dictionary<string, (int Order, DateTimeOffset At)> _seen = new();
        private int _nextOrder;

        public InviteController(IRemoteShareService service, Dispatcher dispatcher, Func<IntPtr> anchorWindow = null)
        {
            _anchorWindow = anchorWindow;
            _service = service ?? throw new ArgumentNullException(nameof(service));
            _dispatcher = dispatcher;
            _service.Changed += OnServiceChanged;
            _service.JoinRequested += OnJoinRequested;
            _service.ViewerConnectFailed += OnViewerConnectFailed;
        }

        /// <summary>Raised on the UI thread after state, link, viewers, error or notice changed.</summary>
        public event Action Updated;

        /// <summary>False when no service exists or the machine policy turns Invite off: no Invite UI is shown.</summary>
        public bool IsAvailable => !_disposed && _service.IsAvailable;

        public RemoteShareState State => _service.State;

        public RemoteShareInfo Info => _service.Current;

        /// <summary>Plain-words reason the last start failed; null when it did not.</summary>
        public string StartError { get; private set; }

        /// <summary>One message (share ended, viewer could not connect, ...) shown until dismissed.</summary>
        public string Notice { get; private set; }

        public bool IsRunning => State is RemoteShareState.Starting or RemoteShareState.Live or RemoteShareState.Reconnecting;

        public int WatchingCount => _service.Viewers.Count(viewer => viewer.Status == RemoteViewerStatus.Watching);

        public bool IsFull
        {
            get
            {
                var info = _service.Current;
                return info != null && _service.Viewers.Count(viewer => viewer.Status != RemoteViewerStatus.Waiting) >= info.MaxViewers;
            }
        }

        public IReadOnlyList<ViewerRow> Rows()
        {
            var full = IsFull;
            var viewers = _service.Viewers;
            foreach (var viewer in viewers.Where(viewer => !_seen.ContainsKey(viewer.Id)))
                _seen[viewer.Id] = (_nextOrder++, viewer.Since);
            return viewers
                .Select(viewer => new ViewerRow(viewer.Id, Clean(viewer.Name), viewer.Status, full, _seen[viewer.Id].Order, _seen[viewer.Id].At))
                .OrderBy(row => row.Order)
                .ToList();
        }

        public IReadOnlyList<ViewerRow> WaitingRows() => Rows().Where(row => row.IsWaiting).ToList();

        /// <summary>"Shared by link: N watching", with the reconnecting state when it applies.</summary>
        public string StatusLine()
        {
            var watching = WatchingCount;
            return State switch
            {
                RemoteShareState.Starting => "Starting link...",
                RemoteShareState.Reconnecting => $"Shared by link: {watching} watching (reconnecting)",
                RemoteShareState.Stopping => "Stopping link...",
                RemoteShareState.Live => $"Shared by link: {watching} watching",
                _ => "Invite",
            };
        }

        public async Task StartAsync()
        {
            if (!IsAvailable || State != RemoteShareState.Off) return;

            Interlocked.Exchange(ref _stopRequested, 0);
            StartError = null;
            Notice = null;
            Raise();
            try
            {
                var result = await _service.StartAsync();
                if (result.Succeeded) _wasLive = true;
                else StartError = DescribeStartError(result.Error);
            }
            catch (OperationCanceledException)
            {
                // Stopped while starting: nothing to say.
            }
            catch (Exception ex)
            {
                AppLog.Error("Invite could not start.", ex);
                StartError = "Something went wrong while creating the link. Try again.";
            }
            Raise();
        }

        /// <summary>The one Stop sharing action: ends the link and every viewer. Calls the service once per share.</summary>
        public async Task StopAsync(RemoteShareEndReason reason = RemoteShareEndReason.UserStopped)
        {
            if (State == RemoteShareState.Off || Interlocked.Exchange(ref _stopRequested, 1) == 1) return;

            try
            {
                await _service.StopAsync(reason);
            }
            catch (Exception ex)
            {
                AppLog.Error("Invite could not stop cleanly.", ex);
            }
            Raise();
        }

        /// <summary>App exit: stop the share (at most two seconds) so viewers are told and the link dies.</summary>
        public void StopForExit()
        {
            if (_disposed) return;

            if (State != RemoteShareState.Off && Interlocked.Exchange(ref _stopRequested, 1) == 0)
            {
                try
                {
                    // Off the UI thread: the service raises events that wait for this thread's dispatcher.
                    Task.Run(() => _service.StopAsync(RemoteShareEndReason.AppClosing)).Wait(ExitWait);
                }
                catch (Exception ex)
                {
                    AppLog.Error("Invite could not stop at exit.", ex);
                }
            }
            Dispose();
        }

        public void Allow(string viewerId) => Decide(() => _service.Allow(viewerId));

        public void Deny(string viewerId) => Decide(() => _service.Deny(viewerId));

        public void Remove(string viewerId) => Decide(() => _service.Remove(viewerId));

        public void DismissNotice()
        {
            Notice = null;
            _lost.Clear();
            _failed.Clear();
            Raise();
        }

        private void Decide(Func<RemoteDecisionResult> action)
        {
            var result = action();
            if (result == RemoteDecisionResult.ShareFull)
                Notice = "The viewer limit is reached. Remove someone, or raise the limit in Settings, then allow again.";
            Raise();
        }

        private void OnServiceChanged() => Marshal(() =>
        {
            var state = _service.State;
            if (state is RemoteShareState.Live or RemoteShareState.Reconnecting) _wasLive = true;
            if (_lastState != RemoteShareState.Off && state == RemoteShareState.Off)
            {
                Interlocked.Exchange(ref _stopRequested, 0);
                // A failed start also ends in Off with an end reason: only a share that was live gets an "ended" notice.
                // Viewer notices belong to the share that ended: the end reason (if any) replaces them.
                Notice = _wasLive ? DescribeEnd(_service.LastEndReason) : null;
                _lost.Clear();
                _failed.Clear();
                _wasLive = false;
                _seen.Clear();
                _nextOrder = 0;
            }
            _lastState = state;
            Raise();
        });

        private void OnJoinRequested(RemoteJoinRequest request) => Marshal(() =>
        {
            if (!_seen.ContainsKey(request.ViewerId)) _seen[request.ViewerId] = (_nextOrder++, request.RequestedAt);
            Raise();
        });

        private void OnViewerConnectFailed(RemoteViewer viewer)
        {
            var name = Clean(viewer.Name);
            var wasWatching = viewer.Status == RemoteViewerStatus.Watching;
            Marshal(() =>
            {
                // Drops that arrive close together are one notice, so the second does not hide the first.
                var now = DateTimeOffset.UtcNow;
                if (now - _lastDrop > DropGroupWindow || Notice == null)
                {
                    _lost.Clear();
                    _failed.Clear();
                }
                _lastDrop = now;
                (wasWatching ? _lost : _failed).Add(name);
                Notice = DescribeDrops(_lost, _failed);
                Raise();
            });
        }

        /// <summary>"Fay", "Fay and Gus", "Fay, Gus and 1 more" (three or more).</summary>
        public static string JoinNames(IReadOnlyList<string> names) => names.Count switch
        {
            0 => string.Empty,
            1 => names[0],
            2 => $"{names[0]} and {names[1]}",
            _ => $"{names[0]}, {names[1]} and {names.Count - 2} more",
        };

        public static string DescribeDrops(IReadOnlyList<string> lost, IReadOnlyList<string> failed)
        {
            var parts = new List<string>();
            if (lost.Count > 0) parts.Add($"{JoinNames(lost)} lost the connection. They can ask to join again.");
            if (failed.Count > 0) parts.Add($"{JoinNames(failed)} could not connect directly. Share this app's window in your meeting tool instead.");
            return string.Join(" ", parts);
        }

        private void Marshal(Action action)
        {
            if (_disposed) return;
            _dispatcher.BeginInvoke(() =>
            {
                if (!_disposed) action();
            });
        }

        private void Raise()
        {
            UpdatePrompt();
            Updated?.Invoke();
        }

        // The join prompt is a non-activating window: it never takes focus from the window being presented.
        private void UpdatePrompt()
        {
            var waiting = IsAvailable && State is RemoteShareState.Live or RemoteShareState.Reconnecting ? WaitingRows() : Array.Empty<ViewerRow>();
            if (waiting.Count == 0)
            {
                _prompt?.Hide();
                return;
            }
            _prompt ??= new JoinPromptWindow(this, _anchorWindow);
            _prompt.Show(waiting);
        }

        public static string DescribeStartError(RemoteShareStartError error) => error switch
        {
            RemoteShareStartError.DisabledByPolicy => "Invite is turned off by your administrator.",
            RemoteShareStartError.AlreadyLive => "A link is already live.",
            RemoteShareStartError.ServiceNotConfigured => "The hand-shake service is not set up, so a link cannot be created yet.",
            RemoteShareStartError.ServiceUnreachable => "Could not reach the hand-shake service. Check your internet connection and try again.",
            RemoteShareStartError.ServiceRefused => "The hand-shake service refused to create a link. Try again in a few minutes.",
            _ => "The link could not be created. Try again.",
        };

        /// <summary>Why a share ended, for the reasons the user did not cause. Null when no message is needed.</summary>
        public static string DescribeEnd(RemoteShareEndReason reason) => reason switch
        {
            RemoteShareEndReason.Expired => "The link expired. Sharing by link stopped.",
            RemoteShareEndReason.ServiceLost => "The hand-shake service restarted or went away. Sharing by link stopped. Start a new link.",
            RemoteShareEndReason.ServiceRefused => "The hand-shake service ended the link. Sharing by link stopped.",
            RemoteShareEndReason.DisabledByPolicy => "Invite was turned off by your administrator. Sharing by link stopped.",
            _ => null,
        };

        /// <summary>Time left as mm:ss (minutes may pass 99). Never negative.</summary>
        public static string FormatTimeLeft(DateTimeOffset expiresAt)
        {
            var left = expiresAt - DateTimeOffset.UtcNow;
            if (left < TimeSpan.Zero) left = TimeSpan.Zero;
            return $"{(int)left.TotalMinutes:00}:{left.Seconds:00}";
        }

        /// <summary>
        /// Viewer names are untrusted text. They only ever go into <c>TextBlock.Text</c> (never markup); here control and
        /// direction-override characters are dropped and the length is capped so a name cannot reorder or flood the UI.
        /// </summary>
        public static string Clean(string name)
        {
            var builder = new StringBuilder();
            foreach (var character in name ?? string.Empty)
            {
                if (char.IsControl(character)) continue;
                if (character is >= '‪' and <= '‮' or >= '⁦' and <= '⁩' or '‎' or '‏' or '؜') continue;
                builder.Append(character);
            }
            var text = builder.ToString().Trim();
            if (text.Length > MaxShownNameLength) text = text[..MaxShownNameLength] + "...";
            return text.Length == 0 ? "Someone" : text;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _service.Changed -= OnServiceChanged;
            _service.JoinRequested -= OnJoinRequested;
            _service.ViewerConnectFailed -= OnViewerConnectFailed;
            _prompt?.Close();
            _prompt = null;
        }
    }
}
