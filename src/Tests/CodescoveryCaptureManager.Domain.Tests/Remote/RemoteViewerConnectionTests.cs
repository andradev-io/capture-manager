using System;
using System.Threading;
using System.Threading.Tasks;
using CodescoveryCaptureManager.Domain.Remote;
using SIPSorcery.Net;
using Xunit;

namespace CodescoveryCaptureManager.Domain.Tests.Remote
{
    /// <summary>Real SIPSorcery peer connection: binds local UDP sockets only (no STUN, no remote peer).</summary>
    public sealed class RemoteViewerConnectionTests
    {
        [Fact]
        public async Task CreateOffer_AdvertisesH264WithFmtpKeyFrameFeedbackAndStateChannel()
        {
            using var connection = new RemoteViewerConnection(Array.Empty<string>());

            var sdp = await connection.CreateOfferAsync(TimeSpan.FromMilliseconds(500), CancellationToken.None);

            Assert.Contains("a=rtpmap:96 H264/90000", sdp);
            Assert.Contains("a=fmtp:96 " + InviteProtocol.H264Fmtp, sdp);
            Assert.Contains("a=rtcp-fb:96 nack pli", sdp);
            Assert.Contains("a=rtcp-fb:96 ccm fir", sdp);
            Assert.Contains("a=sendonly", sdp);
            Assert.Contains("m=application", sdp);
            Assert.Contains("webrtc-datachannel", sdp);
        }

        [Fact]
        public void TrySetAnswer_Garbage_IsFalse()
        {
            using var connection = new RemoteViewerConnection(Array.Empty<string>());

            Assert.False(connection.TrySetAnswer("not sdp"));
            Assert.False(connection.TrySetAnswer(null));
        }

        [Theory]
        [InlineData(PSFBFeedbackTypesEnum.PLI, true)]
        [InlineData(PSFBFeedbackTypesEnum.FIR, true)]
        public void IsKeyFrameRequest_RecognisesPliAndFir(PSFBFeedbackTypesEnum type, bool expected)
            => AssertKeyFrameRequest(new RTCPFeedback(1, 2, type), expected);

        private static void AssertKeyFrameRequest(RTCPFeedback feedback, bool expected)
        {
            var report = new RTCPCompoundPacket(new RTCPReceiverReport(1, null), new RTCPSDesReport(1, "cname")).GetBytes();
            var packet = new RTCPCompoundPacket(report);
            var compound = new RTCPCompoundPacket(Concat(report, feedback.GetBytes()));

            Assert.False(RemoteViewerConnection.IsKeyFrameRequest(packet));
            Assert.Equal(expected, RemoteViewerConnection.IsKeyFrameRequest(compound));
        }

        private static byte[] Concat(byte[] a, byte[] b)
        {
            var result = new byte[a.Length + b.Length];
            a.CopyTo(result, 0);
            b.CopyTo(result, a.Length);
            return result;
        }
    }
}
