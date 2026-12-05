using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SIPSorcery.Net;
using SIPSorceryMedia.Abstractions;

namespace CodescoveryCaptureManager.Domain.Remote
{
    internal sealed class RemoteViewerConnectionFactory : IRemotePeerFactory
    {
        public IRemotePeer Create(IReadOnlyList<string> stunServers) => new RemoteViewerConnection(stunServers);
    }

    /// <summary>
    /// One SIPSorcery peer connection to one viewer: H.264 send-only track (payload 96, constrained baseline; browsers
    /// refuse the offer without the fmtp line), data channel <c>state</c>, PLI / FIR from the browser surfaced as
    /// <see cref="KeyFrameRequested"/>. Non-trickle: the offer is sent once, after ICE gathering.
    /// </summary>
    internal sealed class RemoteViewerConnection : IRemotePeer
    {
        private const int H264PayloadType = 96;
        private const int VideoClockRate = 90_000;

        private readonly RTCPeerConnection _connection;
        private RTCDataChannel _stateChannel;
        private int _disposed;
        private int _lost;

        public RemoteViewerConnection(IReadOnlyList<string> stunServers)
        {
            _connection = new RTCPeerConnection(new RTCConfiguration
            {
                iceServers = (stunServers ?? Array.Empty<string>()).Select(url => new RTCIceServer { urls = url }).ToList(),
            });
            _connection.addTrack(new MediaStreamTrack(
                new VideoFormat(VideoCodecsEnum.H264, H264PayloadType, VideoClockRate, InviteProtocol.H264Fmtp),
                MediaStreamStatusEnum.SendOnly));
            _connection.onconnectionstatechange += OnConnectionStateChange;
            _connection.OnReceiveReport += OnReceiveReport;
        }

        public event Action Connected;
        public event Action Lost;
        public event Action KeyFrameRequested;
        public event Action StateChannelOpened;

        public async Task<string> CreateOfferAsync(TimeSpan iceGatheringTimeout, CancellationToken cancellationToken)
        {
            _stateChannel = await _connection.createDataChannel(InviteProtocol.StateChannel).ConfigureAwait(false);
            _stateChannel.onopen += () => StateChannelOpened?.Invoke();

            var gathered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _connection.onicegatheringstatechange += state => { if (state == RTCIceGatheringState.complete) gathered.TrySetResult(true); };

            var offer = _connection.createOffer(null);
            await _connection.setLocalDescription(offer).ConfigureAwait(false);

            // Non-trickle: give address discovery (STUN) a moment so the offer already carries the public address.
            if (_connection.iceGatheringState != RTCIceGatheringState.complete)
                await Task.WhenAny(gathered.Task, Task.Delay(iceGatheringTimeout, cancellationToken)).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            return _connection.localDescription?.sdp?.ToString() ?? offer.sdp;
        }

        public bool TrySetAnswer(string sdp)
        {
            if (string.IsNullOrEmpty(sdp)) return false;
            try
            {
                return _connection.setRemoteDescription(new RTCSessionDescriptionInit { type = RTCSdpType.answer, sdp = sdp }) == SetDescriptionResultEnum.OK;
            }
            catch (Exception)
            {
                // A malformed answer from the page: SIPSorcery throws several exception types while parsing.
                return false;
            }
        }

        public void SendVideo(uint durationRtpUnits, byte[] accessUnit)
        {
            if (Volatile.Read(ref _disposed) != 0 || _connection.connectionState != RTCPeerConnectionState.connected) return;
            try
            {
                _connection.SendVideo(durationRtpUnits, accessUnit);
            }
            catch (Exception)
            {
                // A closing transport: the state change reports it.
            }
        }

        public void SendState(string json)
        {
            var channel = _stateChannel;
            if (channel == null || channel.readyState != RTCDataChannelState.open) return;
            try
            {
                channel.send(json);
            }
            catch (Exception)
            {
                // Channel closing: the state change reports it.
            }
        }

        private void OnConnectionStateChange(RTCPeerConnectionState state)
        {
            switch (state)
            {
                case RTCPeerConnectionState.connected:
                    Connected?.Invoke();
                    break;
                case RTCPeerConnectionState.failed:
                case RTCPeerConnectionState.closed:
                case RTCPeerConnectionState.disconnected:
                    if (Interlocked.Exchange(ref _lost, 1) == 0) Lost?.Invoke();
                    break;
            }
        }

        private void OnReceiveReport(System.Net.IPEndPoint remote, SDPMediaTypesEnum media, RTCPCompoundPacket packet)
        {
            if (media != SDPMediaTypesEnum.video || packet == null) return;
            if (IsKeyFrameRequest(packet)) KeyFrameRequested?.Invoke();
        }

        internal static bool IsKeyFrameRequest(RTCPCompoundPacket packet)
        {
            var messages = packet.FeedbackMessages;
            if (messages != null && messages.Any(IsKeyFrameRequest)) return true;
            return packet.Feedback != null && IsKeyFrameRequest(packet.Feedback);
        }

        private static bool IsKeyFrameRequest(RTCPFeedback feedback)
            => feedback?.Header != null
               && feedback.Header.PacketType == RTCPReportTypesEnum.PSFB
               && (feedback.Header.PayloadFeedbackMessageType == PSFBFeedbackTypesEnum.PLI || feedback.Header.PayloadFeedbackMessageType == PSFBFeedbackTypesEnum.FIR);

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
            _connection.OnReceiveReport -= OnReceiveReport;
            _connection.onconnectionstatechange -= OnConnectionStateChange;
            try
            {
                _connection.close();
            }
            catch (Exception)
            {
            }
            _connection.Dispose();
        }
    }
}
