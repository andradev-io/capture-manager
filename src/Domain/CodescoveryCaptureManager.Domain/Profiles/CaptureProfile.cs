using System;
using System.Collections.Generic;

namespace CodescoveryCaptureManager.Domain.Profiles
{
    public sealed record CaptureProfile(Guid Id, string Name, IReadOnlyList<WindowRule> Rules)
    {
        public static CaptureProfile Create(string name, IReadOnlyList<WindowRule> rules)
            => new(Guid.NewGuid(), name, rules);
    }

    /// <summary>Outcome of applying a profile: how many windows were bound and which rules found none yet.</summary>
    public sealed record ProfileApplyResult(int BoundWindows, IReadOnlyList<WindowRule> WaitingRules);

    /// <summary>
    /// <c>PauseHotkey</c>: text form of a <see cref="Hotkeys.Hotkey"/>; empty = no hotkey.
    /// <c>InviteViewerLimit</c> / <c>InviteLinkLifetimeMinutes</c>: "Invite" settings, read when a share starts and
    /// clamped to the ranges in <see cref="Remote.RemoteShareOptions"/>.
    /// <c>CheckForUpdates</c>: look for a new version on GitHub after start (see <see cref="Updates.UpdateCheckPolicy"/>).
    /// Defaults to true, so a settings file written before this field existed keeps checking.
    /// </summary>
    public sealed record AppSettings(Guid? LastProfileId = null, string FallbackMode = "Message", bool ExitOnClose = false, string WindowTitle = null, string PauseHotkey = AppSettings.DefaultPauseHotkey,
        int InviteViewerLimit = Remote.RemoteShareOptions.DefaultViewerLimit, int InviteLinkLifetimeMinutes = Remote.RemoteShareOptions.DefaultLinkLifetimeMinutes, bool CheckForUpdates = true)
    {
        public const string DefaultPauseHotkey = "Ctrl+Alt+P";
    }
}
