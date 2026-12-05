using System;
using System.IO;
using System.Security;
using CodescoveryCaptureManager.Domain.Interfaces;
using Microsoft.Win32;

namespace CodescoveryCaptureManager.Domain.Remote
{
    /// <summary>Reads a machine policy DWORD. Seam so tests never touch the real registry.</summary>
    internal interface IMachinePolicyReader
    {
        /// <returns>The DWORD, or null when the key or value is missing, not a DWORD, or unreadable.</returns>
        int? ReadDword(string keyPath, string valueName);
    }

    /// <summary>HKEY_LOCAL_MACHINE only (64-bit view): a user cannot write there, so a user cannot turn the feature back on.</summary>
    internal sealed class LocalMachinePolicyReader : IMachinePolicyReader
    {
        public int? ReadDword(string keyPath, string valueName)
        {
            try
            {
                using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
                using var key = root.OpenSubKey(keyPath, false);
                return key?.GetValue(valueName) is int value ? value : null;
            }
            catch (Exception ex) when (ex is SecurityException || ex is UnauthorizedAccessException || ex is IOException)
            {
                return null;
            }
        }
    }

    /// <summary><see cref="IRemoteSharePolicy"/> over <see cref="RemoteSharePolicyKeys"/>. Read on every check, never cached.</summary>
    public sealed class RegistryRemoteSharePolicy : IRemoteSharePolicy
    {
        private readonly IMachinePolicyReader _reader;

        public RegistryRemoteSharePolicy() : this(new LocalMachinePolicyReader())
        {
        }

        internal RegistryRemoteSharePolicy(IMachinePolicyReader reader)
        {
            _reader = reader ?? throw new ArgumentNullException(nameof(reader));
        }

        public bool IsDisabled => _reader.ReadDword(RemoteSharePolicyKeys.KeyPath, RemoteSharePolicyKeys.DisableValueName) == 1;
    }
}
