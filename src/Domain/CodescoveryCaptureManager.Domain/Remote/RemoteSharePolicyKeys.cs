namespace CodescoveryCaptureManager.Domain.Remote
{
    /// <summary>
    /// Machine policy that removes "Invite" (documented for administrators):
    /// <c>HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Codescovery\CaptureManager</c>, DWORD <c>DisableInvite</c> = 1.
    /// Any other value, a missing key or a read error = feature allowed. Only HKLM counts (a user cannot turn it back on).
    /// </summary>
    public static class RemoteSharePolicyKeys
    {
        public const string KeyPath = @"SOFTWARE\Policies\Codescovery\CaptureManager";

        public const string DisableValueName = "DisableInvite";
    }
}
