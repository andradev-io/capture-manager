using CodescoveryCaptureManager.Domain.Profiles;

namespace CodescoveryCaptureManager.Domain.Updates
{
    /// <summary>
    /// Decides whether the app may contact GitHub to look for (and download) a new version.
    /// Off means no update network call at all; the user turns it off in Settings > General.
    /// </summary>
    public static class UpdateCheckPolicy
    {
        /// <summary>True unless the user turned "Check for updates automatically" off. Missing settings count as on.</summary>
        public static bool ShouldCheck(AppSettings settings) => settings?.CheckForUpdates ?? true;
    }
}
