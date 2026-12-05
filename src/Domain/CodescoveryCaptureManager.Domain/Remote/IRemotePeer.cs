using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CodescoveryCaptureManager.Domain.Remote
{
    /// <summary>One viewer's WebRTC peer connection. Seam so the service is tested without SIPSorcery or network.</summary>
    internal interface IRemotePeer : IDisposable
    {
        /// <summary>The peer connection reached "connected".</summary>
        event Action Connected;

        /// <summary>The peer connection failed, closed or disconnected.</summary>
        event Action Lost;

        /// <summary>The browser asked for a key frame (RTCP PLI or FIR).</summary>
        event Action KeyFrameRequested;

        /// <summary>The <c>state</c> data channel opened: send the current view state.</summary>
        event Action StateChannelOpened;

        /// <summary>Creates the offer (H.264 send-only + data channel <c>state</c>), waits for ICE gathering and returns the full SDP.</summary>
        Task<string> CreateOfferAsync(TimeSpan iceGatheringTimeout, CancellationToken cancellationToken);

        bool TrySetAnswer(string sdp);

        /// <summary>Non-blocking; dropped unless connected.</summary>
        void SendVideo(uint durationRtpUnits, byte[] accessUnit);

        /// <summary>Dropped unless the data channel is open.</summary>
        void SendState(string json);
    }

    internal interface IRemotePeerFactory
    {
        IRemotePeer Create(IReadOnlyList<string> stunServers);
    }
}
