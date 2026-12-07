namespace CaptureManager.Domain.Constants
{
    /// <summary>
    /// Names the app leaves on the machine. One id, <see cref="MachineId"/>, also used as the Velopack package id
    /// (<c>PACK_ID</c> in .github/workflows/release.yml), so the install folder and the uninstall entry carry it too.
    /// Changing any of these orphans what existing installs wrote (settings folder, Run entry) and lets an old and a new
    /// build run side by side.
    /// </summary>
    public static class AppIdentity
    {
        public const string MachineId = "andradev-io.capture-manager";

        /// <summary>Folder under %AppData% with settings, profiles and logs.</summary>
        public const string DataFolderName = MachineId;

        /// <summary>Value name under HKCU\Software\Microsoft\Windows\CurrentVersion\Run ("Start with Windows").</summary>
        public const string RunValueName = MachineId;

        /// <summary>Single-instance mutex, one per user session.</summary>
        public const string MutexName = @"Local\" + MachineId;

        /// <summary>Event a second launch sets to ask the running copy to show its window.</summary>
        public const string ShowEventName = MutexName + ".Show";

        /// <summary>Machine policy key under HKEY_LOCAL_MACHINE (read only, written by administrators).</summary>
        public const string PolicyKeyPath = @"SOFTWARE\Policies\andradev-io\capture-manager";
    }
}
