using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CodescoveryCaptureManager.Domain.Remote;

namespace CodescoveryCaptureManager.Domain.Interfaces
{
    /// <summary>
    /// "Invite": share the window the app is showing with people who open a link, peer to peer (WebRTC).
    /// Each viewer is approved by hand; the hand-shake service only relays the hand-shake, never video.
    /// Contract: .claude/plans/remote-invite-design.md. Nothing listens and nothing calls out until
    /// <see cref="StartAsync"/> is called.
    /// </summary>
    /// <remarks>
    /// Threading: methods may be called from any thread. Events are raised on a background thread: the UI must
    /// marshal to its dispatcher. Properties return immutable snapshots.
    /// </remarks>
    public interface IRemoteShareService : IDisposable
    {
        /// <summary>False when the machine policy turns the feature off (<see cref="RemoteSharePolicyKeys"/>): the UI shows no Invite control.</summary>
        bool IsAvailable { get; }

        RemoteShareState State { get; }

        /// <summary>Link, expiry and limit of the live share; null unless <see cref="State"/> is Live or Reconnecting.</summary>
        RemoteShareInfo Current { get; }

        /// <summary>Why the last share ended (or failed to start); <see cref="RemoteShareEndReason.None"/> before the first one.</summary>
        RemoteShareEndReason LastEndReason { get; }

        /// <summary>Viewers of the live share: waiting for approval, connecting and watching. Empty when off.</summary>
        IReadOnlyList<RemoteViewer> Viewers { get; }

        /// <summary>State, share info or the viewer list changed. Read the properties again.</summary>
        event Action Changed;

        /// <summary>Someone with the link asks to join (name already checked by the link's secret). Show Allow / Deny.</summary>
        event Action<RemoteJoinRequest> JoinRequested;

        /// <summary>
        /// A viewer's direct connection failed: Status is Connecting when it never connected within the timeout,
        /// Watching when an established connection was lost. Its slot is free again.
        /// </summary>
        event Action<RemoteViewer> ViewerConnectFailed;

        /// <summary>Creates a share at the hand-shake service and keeps one outgoing connection to it.</summary>
        Task<RemoteShareStartResult> StartAsync(CancellationToken cancellationToken = default);

        /// <summary>Ends every viewer, tells the hand-shake service the link is dead, closes the connection. Idempotent.</summary>
        Task StopAsync(RemoteShareEndReason reason = RemoteShareEndReason.UserStopped);

        /// <summary>Approves a waiting viewer; only then is a connection offer sent to it.</summary>
        RemoteDecisionResult Allow(string viewerId);

        RemoteDecisionResult Deny(string viewerId);

        /// <summary>Disconnects an allowed viewer (connecting or watching).</summary>
        RemoteDecisionResult Remove(string viewerId);
    }
}
