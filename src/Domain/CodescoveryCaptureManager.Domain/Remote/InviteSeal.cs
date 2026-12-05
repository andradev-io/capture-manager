using System;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace CodescoveryCaptureManager.Domain.Remote
{
    /// <summary>
    /// End-to-end sealing between the app and the viewer page (the hand-shake service cannot read it), exactly as
    /// <c>SEAL</c> in protocol.ts: key = HKDF-SHA256(ikm = secret, salt = UTF-8(code), info = UTF-8("ccm-invite v1"), 32 B);
    /// AES-256-GCM, 12-byte random nonce, 16-byte tag, AAD = UTF-8("{purpose}\n{code}\n{viewerId}");
    /// output base64url(nonce || ciphertext || tag), no padding.
    /// </summary>
    internal sealed class InviteSeal
    {
        public const string HkdfInfo = "ccm-invite v1";
        public const int SecretBytes = 32;
        public const int KeyBytes = 32;
        public const int NonceBytes = 12;
        public const int TagBytes = 16;

        private static readonly UTF8Encoding StrictUtf8 = new UTF8Encoding(false, true);

        private readonly byte[] _key;
        private readonly string _code;

        public InviteSeal(ReadOnlySpan<byte> secret, string code)
        {
            if (secret.Length != SecretBytes) throw new ArgumentException("The link secret must be 32 bytes.", nameof(secret));
            _code = code ?? throw new ArgumentNullException(nameof(code));
            _key = DeriveKey(secret, code);
        }

        public static byte[] DeriveKey(ReadOnlySpan<byte> secret, string code)
        {
            var key = new byte[KeyBytes];
            HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, key, Encoding.UTF8.GetBytes(code), Encoding.UTF8.GetBytes(HkdfInfo));
            return key;
        }

        public string Seal(string purpose, string viewerId, string plaintext)
        {
            Span<byte> nonce = stackalloc byte[NonceBytes];
            RandomNumberGenerator.Fill(nonce);
            return Seal(purpose, viewerId, plaintext, nonce);
        }

        /// <summary>Fixed nonce: only for the test vector.</summary>
        internal string Seal(string purpose, string viewerId, string plaintext, ReadOnlySpan<byte> nonce)
        {
            if (nonce.Length != NonceBytes) throw new ArgumentException("The nonce must be 12 bytes.", nameof(nonce));
            var clear = Encoding.UTF8.GetBytes(plaintext);
            var output = new byte[NonceBytes + clear.Length + TagBytes];
            nonce.CopyTo(output);
            using (var aes = new AesGcm(_key, TagBytes))
            {
                aes.Encrypt(nonce, clear, output.AsSpan(NonceBytes, clear.Length), output.AsSpan(NonceBytes + clear.Length, TagBytes), Aad(purpose, viewerId));
            }
            return Base64Url.EncodeToString(output);
        }

        /// <summary>False on anything wrong: malformed, too long, wrong key, purpose, code or viewer id, tampered, not UTF-8.</summary>
        public bool TryOpen(string purpose, string viewerId, string sealedText, int maxChars, out string plaintext)
        {
            plaintext = null;
            if (string.IsNullOrEmpty(sealedText) || sealedText.Length > maxChars) return false;
            if (!IsBase64UrlWithoutPadding(sealedText)) return false;

            byte[] data;
            try
            {
                data = Base64Url.DecodeFromChars(sealedText);
            }
            catch (FormatException)
            {
                return false;
            }
            if (data.Length < NonceBytes + TagBytes) return false;

            var cipherLength = data.Length - NonceBytes - TagBytes;
            var clear = new byte[cipherLength];
            try
            {
                using var aes = new AesGcm(_key, TagBytes);
                aes.Decrypt(data.AsSpan(0, NonceBytes), data.AsSpan(NonceBytes, cipherLength), data.AsSpan(NonceBytes + cipherLength, TagBytes), clear, Aad(purpose, viewerId));
                plaintext = StrictUtf8.GetString(clear);
                return true;
            }
            catch (Exception ex) when (ex is CryptographicException || ex is ArgumentException)
            {
                return false;
            }
        }

        private byte[] Aad(string purpose, string viewerId) => Encoding.UTF8.GetBytes($"{purpose}\n{_code}\n{viewerId}");

        private static bool IsBase64UrlWithoutPadding(string text)
        {
            foreach (var c in text)
            {
                var ok = (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-' || c == '_';
                if (!ok) return false;
            }
            return true;
        }
    }
}
