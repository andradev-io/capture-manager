using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CodescoveryCaptureManager.Domain.Remote;
using Xunit;
using Xunit.Abstractions;

namespace CodescoveryCaptureManager.Domain.Tests.Remote
{
    /// <summary>
    /// Tester's live check (2026-12-04): does the non-trickle offer carry a server-reflexive (public) candidate when a STUN
    /// server is reachable? Without one, a viewer on another network cannot reach this computer. Talks to the real default
    /// STUN server, so it only runs with CAPTURE_MANAGER_LIVE_STUN=1 (otherwise it returns at once and passes):
    /// <c>set CAPTURE_MANAGER_LIVE_STUN=1 &amp;&amp; dotnet test ... --filter "FullyQualifiedName~TesterLiveStunTests"</c>.
    /// </summary>
    public sealed class TesterLiveStunTests
    {
        private readonly ITestOutputHelper _output;

        public TesterLiveStunTests(ITestOutputHelper output) => _output = output;

        private static bool Enabled => Environment.GetEnvironmentVariable("CAPTURE_MANAGER_LIVE_STUN") == "1";

        [Theory]
        [InlineData(2500)] // what RemoteShareOptions uses
        [InlineData(8000)] // is it only a matter of time?
        public async Task Offer_CarriesServerReflexiveCandidate_WhenStunIsReachable(int gatheringMilliseconds)
        {
            if (!Enabled) return;

            using var connection = new RemoteViewerConnection(new[] { RemoteShareOptions.DefaultStunServer });
            var watch = Stopwatch.StartNew();
            var sdp = await connection.CreateOfferAsync(TimeSpan.FromMilliseconds(gatheringMilliseconds), CancellationToken.None);
            var types = sdp.Split('\n').Where(line => line.StartsWith("a=candidate", StringComparison.Ordinal))
                .Select(line => line.Split(' ').SkipWhile(part => part != "typ").Skip(1).FirstOrDefault()).ToList();
            _output.WriteLine($"offer after {watch.ElapsedMilliseconds} ms (limit {gatheringMilliseconds}); candidate types: {string.Join(",", types)}");

            Assert.Contains("srflx", types);
        }

        [Fact]
        public async Task ThreeOffersInOneProcess_EachCarriesServerReflexiveCandidate()
        {
            if (!Enabled) return;

            for (var n = 1; n <= 3; n++)
            {
                using var connection = new RemoteViewerConnection(new[] { RemoteShareOptions.DefaultStunServer });
                var watch = Stopwatch.StartNew();
                var sdp = await connection.CreateOfferAsync(new RemoteShareOptions().IceGatheringTimeout, CancellationToken.None);
                var lines = sdp.Split('\n').Where(line => line.StartsWith("a=candidate", StringComparison.Ordinal)).ToList();
                _output.WriteLine($"offer {n} after {watch.ElapsedMilliseconds} ms; {lines.Count} candidate lines, {sdp.Length} chars");

                Assert.Contains(lines, line => line.Contains(" typ srflx"));
            }
        }
    }
}
