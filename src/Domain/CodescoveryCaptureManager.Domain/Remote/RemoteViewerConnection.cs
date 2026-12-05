using System;
using System.Collections.Concurrent;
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
        public IRemotePeer Create(IReadOnlyList<string> stunServers) => new RemoteViewerConnection(stunServers, TimeProvider.System);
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

        /// <summary>ICE often recovers from a short blip: "disconnected" counts as lost only when it lasts this long.</summary>
        internal static readonly TimeSpan DisconnectedGrace = TimeSpan.FromSeconds(5);

        private readonly RTCPeerConnection _connection;
        private readonly TimeProvider _time;
        private readonly bool _usesStun;
        private readonly ConcurrentQueue<string> _candidates = new ConcurrentQueue<string>();
        private readonly TaskCompletionSource<bool> _gathered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<bool> _reflexive = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        private RTCDataChannel _stateChannel;
        private int _disposed;
        private int _lost;
        private int _disconnectedGeneration;

        public RemoteViewerConnection(IReadOnlyList<string> stunServers) : this(stunServers, TimeProvider.System)
        {
        }

        internal RemoteViewerConnection(IReadOnlyList<string> stunServers, TimeProvider time)
        {
            _time = time ?? TimeProvider.System;
            var servers = (stunServers ?? Array.Empty<string>()).ToList();
            _usesStun = servers.Count > 0;
            _connection = new RTCPeerConnection(new RTCConfiguration
            {
                iceServers = servers.Select(url => new RTCIceServer { urls = url }).ToList(),
            });
            // Subscribed before the offer exists: candidates can arrive while createOffer runs.
            _connection.onicecandidate += OnIceCandidate;
            _connection.onicegatheringstatechange += state => { if (state == RTCIceGatheringState.complete) _gathered.TrySetResult(true); };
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

            var offer = _connection.createOffer(null);
            await _connection.setLocalDescription(offer).ConfigureAwait(false);

            // Non-trickle: the offer must already carry the public (server-reflexive) address, or a viewer on another
            // network cannot reach this computer. SIPSorcery reports "complete" and the STUN answer after
            // setLocalDescription on every peer but the first, and the local description does not include them:
            // wait for both (up to the limit) and add the candidates that arrived late.
            if (_connection.iceGatheringState == RTCIceGatheringState.complete) _gathered.TrySetResult(true);
            Task ready = _usesStun ? Task.WhenAll(_gathered.Task, _reflexive.Task) : _gathered.Task;
            await Task.WhenAny(ready, Task.Delay(iceGatheringTimeout, _time, cancellationToken)).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();

            var sdp = _connection.localDescription?.sdp?.ToString() ?? offer.sdp;
            return OfferSdp.Complete(sdp, _candidates.ToArray());
        }

        private void OnIceCandidate(RTCIceCandidate candidate)
        {
            if (candidate == null || string.IsNullOrEmpty(candidate.candidate)) return;
            _candidates.Enqueue(candidate.candidate);
            if (candidate.type == RTCIceCandidateType.srflx) _reflexive.TrySetResult(true);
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

        internal void OnConnectionStateChange(RTCPeerConnectionState state)
        {
            switch (state)
            {
                case RTCPeerConnectionState.connected:
                    Connected?.Invoke();
                    break;
                case RTCPeerConnectionState.failed:
                case RTCPeerConnectionState.closed:
                    ReportLost();
                    break;
                case RTCPeerConnectionState.disconnected:
                    _ = ReportLostIfStillDisconnectedAsync(Interlocked.Increment(ref _disconnectedGeneration));
                    break;
            }
            if (state != RTCPeerConnectionState.disconnected) Interlocked.Increment(ref _disconnectedGeneration);
        }

        private async Task ReportLostIfStillDisconnectedAsync(int generation)
        {
            await Task.Delay(DisconnectedGrace, _time).ConfigureAwait(false);
            // Any other state since then (connected again, failed, closed) changed the generation.
            if (Volatile.Read(ref _disconnectedGeneration) == generation) ReportLost();
        }

        private void ReportLost()
        {
            if (Volatile.Read(ref _disposed) != 0) return;
            if (Interlocked.Exchange(ref _lost, 1) == 0) Lost?.Invoke();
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
            _connection.onicecandidate -= OnIceCandidate;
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
