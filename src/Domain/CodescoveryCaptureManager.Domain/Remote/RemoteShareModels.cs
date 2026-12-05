using System;

namespace CodescoveryCaptureManager.Domain.Remote
{
    /// <summary>Life of one share. Off -> Starting -> Live (<-> Reconnecting) -> Stopping -> Off.</summary>
    public enum RemoteShareState
    {
        Off,
        Starting,
        Live,
        /// <summary>Connection to the hand-shake service lost; connected viewers keep watching, new joins wait. Ends the share after 30 s.</summary>
        Reconnecting,
        Stopping,
    }

    public enum RemoteShareEndReason
    {
        None,
        UserStopped,
        /// <summary>Link lifetime reached.</summary>
        Expired,
        /// <summary>Hand-shake service unreachable or connection lost for longer than the reconnect grace.</summary>
        ServiceLost,
        /// <summary>The service refused the share (rate limited, bad request, ended it).</summary>
        ServiceRefused,
        AppClosing,
        DisabledByPolicy,
    }

    public enum RemoteShareStartError
    {
        None,
        DisabledByPolicy,
        AlreadyLive,
        /// <summary>The service address is the placeholder or not https (loopback http allowed for tests).</summary>
        ServiceNotConfigured,
        ServiceUnreachable,
        ServiceRefused,
    }

    public enum RemoteViewerStatus
    {
        /// <summary>Asked to join; the presenter has not decided.</summary>
        Waiting,
        /// <summary>Allowed; offer / answer / ICE in progress (at most the connect timeout).</summary>
        Connecting,
        Watching,
    }

    public enum RemoteDecisionResult
    {
        Done,
        /// <summary>No such viewer, or it is not in a state where this action applies (left, already decided).</summary>
        UnknownViewer,
        /// <summary>Allow refused: the viewer limit is reached.</summary>
        ShareFull,
        NotLive,
    }

    /// <param name="Link">Full link to send: <c>{service}/s/{code}#k={secret}</c>. Contains the secret: never log it.</param>
    public sealed record RemoteShareInfo(Uri Link, DateTimeOffset StartedAt, DateTimeOffset ExpiresAt, int MaxViewers);

    /// <param name="Id">Viewer id assigned by the hand-shake service (base64url, 22 chars).</param>
    /// <param name="Name">What the viewer typed (trimmed, 1..40 chars, no control characters). Untrusted: display only.</param>
    public sealed record RemoteViewer(string Id, string Name, RemoteViewerStatus Status, DateTimeOffset Since);

    public sealed record RemoteJoinRequest(string ViewerId, string Name, DateTimeOffset RequestedAt);

    public sealed record RemoteShareStartResult(RemoteShareStartError Error, string Message = null)
    {
        public bool Succeeded => Error == RemoteShareStartError.None;

        public static RemoteShareStartResult Success { get; } = new(RemoteShareStartError.None);
    }

    /// <summary>
    /// What the app shows, reduced to what may leave the machine: no title, no process, no handle.
    /// Published by the focus bridge on the same calls that drive local viewers (Publish / PublishBlurred / PublishPaused).
    /// </summary>
    public sealed record SharedViewState(bool Focused, bool Paused)
    {
        public static SharedViewState Blurred { get; } = new(false, false);
    }
}
