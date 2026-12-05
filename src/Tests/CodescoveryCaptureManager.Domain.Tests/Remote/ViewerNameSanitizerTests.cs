using CodescoveryCaptureManager.Domain.Remote;
using Xunit;

namespace CodescoveryCaptureManager.Domain.Tests.Remote
{
    public sealed class ViewerNameSanitizerTests
    {
        [Fact]
        public void Sanitize_PlainName_IsKept()
        {
            Assert.Equal("Ana Souza", ViewerNameSanitizer.Sanitize("Ana Souza"));
        }

        [Fact]
        public void Sanitize_LongName_IsCutTo40Chars()
        {
            var result = ViewerNameSanitizer.Sanitize(new string('a', 500));

            Assert.Equal(40, result.Length);
        }

        [Fact]
        public void Sanitize_LongNameWithEmoji_NeverSplitsASurrogatePair()
        {
            var result = ViewerNameSanitizer.Sanitize(new string('a', 39) + "\U0001F600\U0001F600");

            Assert.Equal(new string('a', 39), result);
        }

        [Fact]
        public void Sanitize_ControlCharacters_AreRemoved()
        {
            Assert.Equal("Ana", ViewerNameSanitizer.Sanitize("A\u0000n\u0007a\u001b"));
        }

        [Fact]
        public void Sanitize_NewlinesAndTabs_BecomeOneSpace()
        {
            Assert.Equal("Ana Souza", ViewerNameSanitizer.Sanitize("  Ana\r\n\t Souza \n"));
        }

        [Fact]
        public void Sanitize_RightToLeftOverride_IsRemoved()
        {
            // "Ana" followed by an RLO that would display "gpj.exe" as "exe.jpg".
            var result = ViewerNameSanitizer.Sanitize("Ana‮gpj.exe‬⁦x⁩‏");

            Assert.Equal("Anagpj.exex", result);
        }

        [Fact]
        public void Sanitize_Html_StaysLiteralText()
        {
            Assert.Equal("<script>alert(1)</script>", ViewerNameSanitizer.Sanitize("<script>alert(1)</script>"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("\u0000‮​")]
        public void Sanitize_NothingReadable_ReturnsNull(string name)
        {
            Assert.Null(ViewerNameSanitizer.Sanitize(name));
        }
    }
}
