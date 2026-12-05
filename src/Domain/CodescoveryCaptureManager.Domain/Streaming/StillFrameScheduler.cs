using System;

namespace CodescoveryCaptureManager.Domain.Streaming
{
    /// <summary>
    /// Decides when <see cref="VideoStreamService"/> encodes the held (last captured) frame again as a key frame.
    /// Windows Graphics Capture sends no frame for an unchanged window, so without this a viewer that joins (or asks
    /// for a key frame) while the shared window is still gets no picture until the window changes.
    /// Pure logic, no GPU: times are <see cref="TimeProvider"/> timestamps. Not thread-safe: the caller holds its lock.
    /// </summary>
    internal sealed class StillFrameScheduler
    {
        /// <summary>A key frame asked for and no new frame within this time: repeat the held one.</summary>
        public static readonly TimeSpan RequestGrace = TimeSpan.FromMilliseconds(100);

        /// <summary>Remote viewers only: repeat the held frame this often while nothing new arrives (late / lossy viewers recover).</summary>
        public static readonly TimeSpan Heartbeat = TimeSpan.FromSeconds(2);

        private readonly long _frequency;
        private long? _requestedAt;
        private long? _lastPictureAt;

        public StillFrameScheduler(long timestampFrequency)
        {
            _frequency = timestampFrequency > 0 ? timestampFrequency : TimeSpan.TicksPerSecond;
        }

        public bool HasPendingRequest => _requestedAt.HasValue;

        /// <summary>A new captured frame went to the encoder: it carries the picture, nothing to repeat.</summary>
        public void FrameArrived(long now)
        {
            _requestedAt = null;
            _lastPictureAt = now;
        }

        public void KeyFrameRequested(long now) => _requestedAt ??= now;

        /// <summary>The held frame was encoded again.</summary>
        public void Repeated(long now)
        {
            _requestedAt = null;
            _lastPictureAt = now;
        }

        /// <summary>Capture stopped, paused, device lost or nobody watches: forget everything.</summary>
        public void Reset()
        {
            _requestedAt = null;
            _lastPictureAt = null;
        }

        /// <returns>True when the held frame must be encoded again now.</returns>
        public bool IsDue(long now, bool hasHeldFrame, int viewers, int remoteViewers)
        {
            if (!hasHeldFrame || viewers <= 0)
            {
                _requestedAt = null;
                return false;
            }
            if (_requestedAt.HasValue && Elapsed(_requestedAt.Value, now) >= RequestGrace) return true;
            if (remoteViewers <= 0) return false;
            if (!_lastPictureAt.HasValue)
            {
                // First tick with a remote viewer: start the heartbeat clock instead of firing at once.
                _lastPictureAt = now;
                return false;
            }
            return Elapsed(_lastPictureAt.Value, now) >= Heartbeat;
        }

        private TimeSpan Elapsed(long from, long to) => TimeSpan.FromTicks((long)((to - from) * (double)TimeSpan.TicksPerSecond / _frequency));
    }
}
