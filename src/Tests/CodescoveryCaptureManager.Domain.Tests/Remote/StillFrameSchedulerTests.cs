using System;
using CodescoveryCaptureManager.Domain.Streaming;
using Xunit;

namespace CodescoveryCaptureManager.Domain.Tests.Remote
{
    public class StillFrameSchedulerTests
    {
        private const long Frequency = TimeSpan.TicksPerSecond;
        private static long At(double milliseconds) => TimeSpan.FromMilliseconds(milliseconds).Ticks;

        [Fact]
        public void KeyFrameRequest_NoNewFrame_RepeatsAfterGrace()
        {
            var scheduler = new StillFrameScheduler(Frequency);
            scheduler.KeyFrameRequested(At(0));

            Assert.False(scheduler.IsDue(At(50), hasHeldFrame: true, viewers: 1, remoteViewers: 0));
            Assert.True(scheduler.IsDue(At(100), hasHeldFrame: true, viewers: 1, remoteViewers: 0));
        }

        [Fact]
        public void KeyFrameRequest_NewFrameArrives_NoRepeat()
        {
            var scheduler = new StillFrameScheduler(Frequency);
            scheduler.KeyFrameRequested(At(0));
            scheduler.FrameArrived(At(40));

            Assert.False(scheduler.IsDue(At(150), hasHeldFrame: true, viewers: 1, remoteViewers: 0));
        }

        [Fact]
        public void Repeat_ClearsTheRequest()
        {
            var scheduler = new StillFrameScheduler(Frequency);
            scheduler.KeyFrameRequested(At(0));
            Assert.True(scheduler.IsDue(At(120), true, 1, 0));
            scheduler.Repeated(At(120));

            Assert.False(scheduler.IsDue(At(500), true, 1, 0));
            Assert.False(scheduler.HasPendingRequest);
        }

        [Fact]
        public void RepeatedRequests_KeepTheFirstTime()
        {
            var scheduler = new StillFrameScheduler(Frequency);
            scheduler.KeyFrameRequested(At(0));
            scheduler.KeyFrameRequested(At(90));

            Assert.True(scheduler.IsDue(At(100), true, 1, 0));
        }

        [Fact]
        public void NoHeldFrame_NeverDue_AndRequestDropped()
        {
            var scheduler = new StillFrameScheduler(Frequency);
            scheduler.KeyFrameRequested(At(0));

            Assert.False(scheduler.IsDue(At(5000), hasHeldFrame: false, viewers: 1, remoteViewers: 1));
            Assert.False(scheduler.HasPendingRequest);
        }

        [Fact]
        public void NoViewers_NeverDue()
        {
            var scheduler = new StillFrameScheduler(Frequency);
            scheduler.KeyFrameRequested(At(0));

            Assert.False(scheduler.IsDue(At(5000), true, viewers: 0, remoteViewers: 0));
        }

        [Fact]
        public void LocalViewersOnly_NoHeartbeat()
        {
            var scheduler = new StillFrameScheduler(Frequency);
            scheduler.FrameArrived(At(0));

            Assert.False(scheduler.IsDue(At(10_000), true, viewers: 2, remoteViewers: 0));
        }

        [Fact]
        public void RemoteViewer_StillWindow_HeartbeatEveryTwoSeconds()
        {
            var scheduler = new StillFrameScheduler(Frequency);
            scheduler.FrameArrived(At(0));

            Assert.False(scheduler.IsDue(At(1999), true, 1, 1));
            Assert.True(scheduler.IsDue(At(2000), true, 1, 1));
            scheduler.Repeated(At(2000));
            Assert.False(scheduler.IsDue(At(3999), true, 1, 1));
            Assert.True(scheduler.IsDue(At(4000), true, 1, 1));
        }

        [Fact]
        public void RemoteViewer_MovingWindow_NoHeartbeat()
        {
            var scheduler = new StillFrameScheduler(Frequency);
            for (var ms = 0; ms <= 6000; ms += 16)
            {
                scheduler.FrameArrived(At(ms));
                Assert.False(scheduler.IsDue(At(ms + 8), true, 1, 1));
            }
        }

        [Fact]
        public void RemoteViewer_NoFrameSeenYet_StartsTheClockInsteadOfFiring()
        {
            var scheduler = new StillFrameScheduler(Frequency);

            Assert.False(scheduler.IsDue(At(0), true, 1, 1));
            Assert.False(scheduler.IsDue(At(1500), true, 1, 1));
            Assert.True(scheduler.IsDue(At(2000), true, 1, 1));
        }

        [Fact]
        public void Reset_ForgetsRequestAndClock()
        {
            var scheduler = new StillFrameScheduler(Frequency);
            scheduler.FrameArrived(At(0));
            scheduler.KeyFrameRequested(At(10));
            scheduler.Reset();

            Assert.False(scheduler.HasPendingRequest);
            Assert.False(scheduler.IsDue(At(3000), true, 1, 1));
        }

        [Fact]
        public void OtherTimestampFrequency_IsHonoured()
        {
            var scheduler = new StillFrameScheduler(1000); // milliseconds
            scheduler.KeyFrameRequested(0);

            Assert.False(scheduler.IsDue(99, true, 1, 0));
            Assert.True(scheduler.IsDue(100, true, 1, 0));
        }

        [Fact]
        public void VideoStream_TimerRunsOnlyWhileSomeoneWatches()
        {
            var time = new ManualTimeProvider();
            using var stream = new VideoStreamService(time);

            Assert.Equal(0, time.ActiveTimers);
            stream.SetRemoteViewerCount(1);
            Assert.Equal(1, time.ActiveTimers);
            stream.SetViewerCount(1);
            Assert.Equal(1, time.ActiveTimers);
            stream.SetRemoteViewerCount(0);
            Assert.Equal(1, time.ActiveTimers);
            stream.SetViewerCount(0);
            Assert.Equal(0, time.ActiveTimers);
        }

        [Fact]
        public void VideoStream_NoCapture_KeyFrameRequestAndTicksDoNothing()
        {
            var time = new ManualTimeProvider();
            using var stream = new VideoStreamService(time);
            var encoded = 0;
            stream.FrameEncoded += _ => encoded++;

            stream.SetRemoteViewerCount(1);
            stream.RequestKeyFrame();
            time.Advance(TimeSpan.FromSeconds(5));

            Assert.Equal(0, encoded);
            Assert.False(stream.IsShowingPicture);
        }

        [Fact]
        public void VideoStream_Dispose_StopsTheTimer()
        {
            var time = new ManualTimeProvider();
            var stream = new VideoStreamService(time);
            stream.SetRemoteViewerCount(2);

            stream.Dispose();

            Assert.Equal(0, time.ActiveTimers);
        }
    }
}
