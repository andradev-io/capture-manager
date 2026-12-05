using System.Linq;
using CodescoveryCaptureManager.Domain.Remote;
using Xunit;

namespace CodescoveryCaptureManager.Domain.Tests.Remote
{
    public sealed class OfferSdpTests
    {
        private const string Host4 = "1 1 udp 2113937151 192.168.1.10 50000 typ host generation 0";
        private const string HostUla = "2 1 udp 2113937151 fd12:3456:789a::1 50000 typ host generation 0";
        private const string HostLinkLocal = "3 1 udp 2113937151 fe80::1 50000 typ host generation 0";
        private const string HostGlobal6 = "4 1 udp 2113937151 2001:db8::1 50000 typ host generation 0";
        private const string Srflx = "5 1 udp 1677730 203.0.113.7 50000 typ srflx raddr 192.168.1.10 rport 50000 generation 0";

        private static string Sdp(params string[] candidates)
        {
            var lines = new[] { "v=0", "o=- 1 0 IN IP4 127.0.0.1", "s=sipsorcery", "t=0 0", "a=group:BUNDLE 0 1" }
                .Concat(new[] { "m=video 9 UDP/TLS/RTP/SAVP 96", "a=mid:0" }).Concat(candidates.Select(c => "a=candidate:" + c)).Concat(new[] { "a=end-of-candidates", "a=sendonly" })
                .Concat(new[] { "m=application 9 UDP/DTLS/SCTP webrtc-datachannel", "a=mid:1" }).Concat(candidates.Select(c => "a=candidate:" + c)).Concat(new[] { "a=end-of-candidates", "a=sctp-port:5000" });
            return string.Join("\r\n", lines) + "\r\n";
        }

        [Fact]
        public void Complete_LateServerReflexive_IsAddedToEveryMediaSectionBeforeEndOfCandidates()
        {
            var result = OfferSdp.Complete(Sdp(Host4), new[] { Host4, Srflx });

            var lines = result.Split("\r\n");
            Assert.Equal(2, lines.Count(l => l == "a=candidate:" + Srflx));
            Assert.Equal(2, lines.Count(l => l == "a=candidate:" + Host4));
            var firstEnd = System.Array.IndexOf(lines, "a=end-of-candidates");
            Assert.Equal("a=candidate:" + Srflx, lines[firstEnd - 1]);
            Assert.EndsWith("\r\n", result);
        }

        [Fact]
        public void Complete_DropsUniqueLocalAndLinkLocalIpv6_KeepsIpv4AndGlobalIpv6()
        {
            var result = OfferSdp.Complete(Sdp(Host4, HostUla, HostLinkLocal, HostGlobal6), new[] { HostUla });

            Assert.DoesNotContain("fd12:", result);
            Assert.DoesNotContain("fe80::", result);
            Assert.Contains("192.168.1.10", result);
            Assert.Contains("2001:db8::1", result);
        }

        [Fact]
        public void Complete_CandidatePrefixInLateValue_IsNotDoubled()
        {
            var result = OfferSdp.Complete(Sdp(Host4), new[] { "candidate:" + Srflx });

            Assert.Contains("\r\na=candidate:" + Srflx + "\r\n", result);
            Assert.DoesNotContain("candidate:candidate:", result);
        }

        [Fact]
        public void Complete_NothingLate_LeavesTheOfferAlone()
        {
            var sdp = Sdp(Host4, Srflx);

            Assert.Equal(sdp, OfferSdp.Complete(sdp, new string[0]));
        }
    }
}
