using System;
using CodescoveryCaptureManager.Domain.Streaming;

namespace CodescoveryCaptureManager.Domain.Interfaces
{
    /// <summary>
    /// Hardware-encodes the frames of the window being shown to H.264. Idle (no GPU work) while nobody watches.
    /// </summary>
    public interface IVideoStream : IFrameTap
    {
        event Action<EncodedFrame> FrameEncoded;

        /// <summary>What is being encoded right now; <see cref="VideoStreamStats.Idle"/> while nobody watches.</summary>
        VideoStreamStats Stats { get; }

        /// <summary>Local (web viewer) pages watching. The encoder runs while local + remote viewers &gt; 0.</summary>
        void SetViewerCount(int viewers);

        /// <summary>Remote ("Invite") viewers connecting or watching. The encoder runs while local + remote viewers &gt; 0.</summary>
        void SetRemoteViewerCount(int viewers);

        /// <summary>
        /// A capture is running and has delivered at least one frame: the app window shows a picture. Stays true while
        /// the captured window is still (Windows Graphics Capture sends no frames for unchanged content).
        /// </summary>
        bool IsShowingPicture { get; }

        void RequestKeyFrame();
    }
}
