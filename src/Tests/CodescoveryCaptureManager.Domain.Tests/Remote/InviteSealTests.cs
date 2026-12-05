using System;
using System.Buffers.Text;
using System.Linq;
using CodescoveryCaptureManager.Domain.Remote;
using Xunit;

namespace CodescoveryCaptureManager.Domain.Tests.Remote
{
    /// <summary>SEAL_TEST_VECTOR from src/Remote/invite-worker/src/protocol.ts: both sides must reproduce it byte for byte.</summary>
    public sealed class InviteSealTests
    {
        private const string Secret = "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8";
        private const string Code = "oKGio6SlpqeoqaqrrK2urw";
        private const string ViewerId = "EBESExQVFhcYGRobHB0eHw";
        private const string Nonce = "wMHCw8TFxsfIycrL";
        private const string KeyHex = "e0c1fb4760b784a25bcf2a2dd6e199bcff70523ef3843dfac3918300503e3e10";
        private const string JoinPlain = "{\"name\":\"Ana\"}";
        private const string JoinSealed = "wMHCw8TFxsfIycrLRHcEjlJWTkYtQ2NtIajKkqIhcgQKP30mu8DG3RJN";
        // protocol.ts lists this plaintext as '{"sdp":"v=0\\r\\n"}' (literal backslashes, 17 chars; its comment says 18),
        // but the listed sealed value is the seal of the 15-char text with a real CR LF. Reported to the architect.
        private const string OfferPlain = "{\"sdp\":\"v=0\r\n\"}";
        private const string OfferSealed = "wMHCw8TFxsfIycrLRHcZi08RVl55Pz0BCfdDQeSXXvvsK0-do4N_WfqWTA";

        private static byte[] SecretBytes => Base64Url.DecodeFromChars(Secret);

        private static InviteSeal Seal() => new InviteSeal(SecretBytes, Code);

        [Fact]
        public void TestVector_IdsDecodeToTheDocumentedBytes()
        {
            Assert.Equal(Enumerable.Range(0x00, 32).Select(b => (byte)b), SecretBytes);
            Assert.Equal(Enumerable.Range(0xa0, 16).Select(b => (byte)b), Base64Url.DecodeFromChars(Code));
            Assert.Equal(Enumerable.Range(0x10, 16).Select(b => (byte)b), Base64Url.DecodeFromChars(ViewerId));
            Assert.Equal(Enumerable.Range(0xc0, 12).Select(b => (byte)b), Base64Url.DecodeFromChars(Nonce));
            Assert.Equal(15, OfferPlain.Length);
        }

        [Fact]
        public void DeriveKey_ReproducesTheTestVectorKey()
        {
            Assert.Equal(KeyHex, Convert.ToHexString(InviteSeal.DeriveKey(SecretBytes, Code)).ToLowerInvariant());
        }

        [Theory]
        [InlineData("join", JoinPlain, JoinSealed)]
        [InlineData("offer", OfferPlain, OfferSealed)]
        public void Seal_WithTheVectorNonce_ReproducesTheVector(string purpose, string plaintext, string expected)
        {
            Assert.Equal(expected, Seal().Seal(purpose, ViewerId, plaintext, Base64Url.DecodeFromChars(Nonce)));
        }

        [Theory]
        [InlineData("join", JoinPlain, JoinSealed)]
        [InlineData("offer", OfferPlain, OfferSealed)]
        public void TryOpen_TheVector_ReturnsThePlaintext(string purpose, string plaintext, string sealedText)
        {
            Assert.True(Seal().TryOpen(purpose, ViewerId, sealedText, 512, out var opened));
            Assert.Equal(plaintext, opened);
        }

        [Fact]
        public void SealThenOpen_RandomNonce_RoundTripsAndDiffersEachTime()
        {
            var seal = Seal();
            var first = seal.Seal("answer", ViewerId, "{\"sdp\":\"x\"}");
            var second = seal.Seal("answer", ViewerId, "{\"sdp\":\"x\"}");

            Assert.NotEqual(first, second);
            Assert.True(seal.TryOpen("answer", ViewerId, first, 512, out var opened));
            Assert.Equal("{\"sdp\":\"x\"}", opened);
        }

        [Fact]
        public void TryOpen_WrongSecret_Fails()
        {
            var other = new InviteSeal(Enumerable.Repeat((byte)7, 32).ToArray(), Code);

            Assert.False(other.TryOpen("join", ViewerId, JoinSealed, 512, out _));
        }

        [Fact]
        public void TryOpen_WrongPurpose_Fails()
        {
            Assert.False(Seal().TryOpen("offer", ViewerId, JoinSealed, 512, out _));
        }

        [Fact]
        public void TryOpen_WrongCode_Fails()
        {
            var otherCode = new InviteSeal(SecretBytes, "AAAAAAAAAAAAAAAAAAAAAA");

            Assert.False(otherCode.TryOpen("join", ViewerId, JoinSealed, 512, out _));
        }

        [Fact]
        public void TryOpen_WrongViewerId_Fails()
        {
            Assert.False(Seal().TryOpen("join", "AAAAAAAAAAAAAAAAAAAAAA", JoinSealed, 512, out _));
        }

        [Theory]
        [InlineData("")]
        [InlineData("not base64 !")]
        [InlineData("wMHCw8TFxsfIycrL")]
        [InlineData("wMHCw8TFxsfIycrLRHcEjlJWTkYtQ2NtIajKkqIhcgQKP30mu8DG3RJN==")]
        public void TryOpen_Malformed_Fails(string sealedText)
        {
            Assert.False(Seal().TryOpen("join", ViewerId, sealedText, 512, out _));
        }

        [Fact]
        public void TryOpen_TamperedByte_Fails()
        {
            var chars = JoinSealed.ToCharArray();
            chars[30] = chars[30] == 'A' ? 'B' : 'A';

            Assert.False(Seal().TryOpen("join", ViewerId, new string(chars), 512, out _));
        }

        [Fact]
        public void TryOpen_LongerThanTheLimit_Fails()
        {
            Assert.False(Seal().TryOpen("join", ViewerId, JoinSealed, JoinSealed.Length - 1, out _));
        }
    }
}
