namespace CodescoveryCaptureManager.Domain.Interfaces
{
    /// <summary>Machine policy for "Invite" (see <see cref="Remote.RemoteSharePolicyKeys"/>). Read once per check, never cached across shares.</summary>
    public interface IRemoteSharePolicy
    {
        /// <summary>True when an administrator turned the feature off for this machine.</summary>
        bool IsDisabled { get; }
    }
}
