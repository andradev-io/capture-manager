using System;
using System.Linq;
using System.Threading.Tasks;
using CodescoveryCaptureManager.Domain.Remote;
using Xunit;

namespace CodescoveryCaptureManager.Domain.Tests.Remote
{
    /// <summary>Fix round 2: N3 (peers told the share ended before they close) and N8 (policy re-checked while live).</summary>
    public sealed class RemoteShareEndingTests
    {
        private const string Ended = "{\"show\":false,\"paused\":false}";

        [Fact]
        public void EndedViewState_IsTheExistingShapeWithNoNewFields()
        {
            Assert.Equal(Ended, RemoteShareService.EndedViewState);
        }

        // ------------------------------------------------------------------ N3

        [Fact]
        public async Task UserStop_EachPeerGetsEndedStateThenCloses()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var (_, first) = await rig.WatchingViewerAsync(1);
            var (_, second) = await rig.WatchingViewerAsync(2);

            await rig.Service.StopAsync();

            foreach (var peer in new[] { first, second })
            {
                var calls = peer.Calls.ToArray();
                Assert.Equal("dispose", calls[^1]);
                Assert.Equal("state:" + Ended, calls[^2]);
            }
        }

        [Fact]
        public async Task ServiceLost_PeersGetEndedStateThenClose()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var (_, peer) = await rig.WatchingViewerAsync(1);
            rig.Transport.ConnectFailure = new InviteServiceException(true, "404", gone: true);

            rig.Socket.Drop();
            await Wait.Until(() => rig.Service.State == RemoteShareState.Reconnecting);
            await rig.AdvanceAsync(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(1));
            await Wait.Until(() => rig.Service.State == RemoteShareState.Off);

            Assert.Equal(RemoteShareEndReason.ServiceLost, rig.Service.LastEndReason);
            var calls = peer.Calls.ToArray();
            Assert.Equal(new[] { "state:" + Ended, "dispose" }, calls[^2..]);
        }

        [Fact]
        public async Task ConnectingPeer_AlsoToldBeforeClose()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var (_, peer) = await rig.AnsweredViewerAsync(1);

            await rig.Service.StopAsync(RemoteShareEndReason.Expired);

            Assert.Equal(new[] { "state:" + Ended, "dispose" }, peer.Calls.ToArray()[^2..]);
        }

        [Fact]
        public async Task FlushDelay_PeersCloseOnlyAfterIt()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var (_, peer) = await rig.WatchingViewerAsync(1);
            rig.Service.EndFlushDelay = TimeSpan.FromMilliseconds(150);

            var stopping = rig.Service.StopAsync();
            await Wait.Until(() => peer.Calls.Contains("state:" + Ended));
            Assert.False(peer.Disposed);

            rig.Time.Advance(TimeSpan.FromMilliseconds(150));
            await stopping;

            Assert.True(peer.Disposed);
            Assert.Equal(RemoteShareState.Off, rig.Service.State);
        }

        [Fact]
        public async Task NoPeers_StopDoesNotWaitForAFlush()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            rig.Service.EndFlushDelay = TimeSpan.FromSeconds(30);

            var stopping = rig.Service.StopAsync();

            await Wait.Until(() => stopping.IsCompleted);
            Assert.Equal(RemoteShareState.Off, rig.Service.State);
        }

        // ------------------------------------------------------------------ N8

        [Fact]
        public async Task PolicyTurnedOnWhileLive_ShareEndsWithinAMinute()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var (_, peer) = await rig.WatchingViewerAsync(1);

            rig.Policy.IsDisabled = true;
            rig.Time.Advance(TimeSpan.FromSeconds(59));
            Assert.Equal(RemoteShareState.Live, rig.Service.State);

            rig.Time.Advance(TimeSpan.FromSeconds(1));
            await Wait.Until(() => rig.Service.State == RemoteShareState.Off);

            Assert.Equal(RemoteShareEndReason.DisabledByPolicy, rig.Service.LastEndReason);
            Assert.Equal(new[] { "state:" + Ended, "dispose" }, peer.Calls.ToArray()[^2..]);
        }

        [Fact]
        public async Task PolicyStillAllowed_ShareStaysLive()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();

            rig.Time.Advance(TimeSpan.FromMinutes(5));

            Assert.Equal(RemoteShareState.Live, rig.Service.State);
        }

        [Fact]
        public async Task AfterStop_PolicyTimerIsGone()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            await rig.Service.StopAsync();

            rig.Policy.IsDisabled = true;
            rig.Time.Advance(TimeSpan.FromMinutes(2));

            Assert.Equal(RemoteShareEndReason.UserStopped, rig.Service.LastEndReason);
            Assert.Equal(0, rig.Time.ActiveTimers);
        }
    }
}
