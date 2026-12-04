using System.Linq;
using CodescoveryCaptureManager.Domain.Services;
using Xunit;

namespace CodescoveryCaptureManager.Domain.Tests.Services
{
    public sealed class BridgePortsTests
    {
        private const int LargestKnownReservedBlock = 4096;

        [Fact]
        public void Candidates_DefaultPort_TriesThePreferredPortFirst()
        {
            var candidates = BridgePorts.Candidates(BridgePorts.Preferred);

            Assert.Equal(BridgePorts.Preferred, candidates[0]);
            Assert.True(candidates.Count > 1);
        }

        [Fact]
        public void Candidates_AnyTwoPorts_AreFartherApartThanAReservedBlock()
        {
            var candidates = BridgePorts.Candidates(BridgePorts.Preferred).OrderBy(port => port).ToList();

            var smallestGap = candidates.Zip(candidates.Skip(1), (lower, higher) => higher - lower).Min();

            Assert.True(smallestGap > LargestKnownReservedBlock);
        }

        [Fact]
        public void Candidates_PreferredEqualsAnAlternate_ListsItOnce()
        {
            var candidates = BridgePorts.Candidates(37800);

            Assert.Equal(37800, candidates[0]);
            Assert.Equal(candidates.Count, candidates.Distinct().Count());
        }

        [Fact]
        public void Candidates_EveryPort_IsARegisteredUserPort()
        {
            Assert.All(BridgePorts.Candidates(BridgePorts.Preferred), port => Assert.InRange(port, 1024, 65535));
        }
    }
}
