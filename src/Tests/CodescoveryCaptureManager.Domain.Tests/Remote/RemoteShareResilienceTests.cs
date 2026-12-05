using System;
using System.Linq;
using System.Threading.Tasks;
using CodescoveryCaptureManager.Domain.Remote;
using SIPSorcery.Net;
using Xunit;

namespace CodescoveryCaptureManager.Domain.Tests.Remote
{
    /// <summary>Fix round 1 (tester findings 2, 4, 5, 6, 8 and the policy suggestion).</summary>
    public sealed class RemoteShareResilienceTests
    {
        // ------------------------------------------------------------------ 2: names that are only invisible characters

        [Theory]
        [InlineData("‮")]
        [InlineData("​")]
        [InlineData("‍⁠﻿")]
        [InlineData(" ‮​ ")]
        public void Sanitize_OnlyBidiOrZeroWidth_IsRefused(string name)
        {
            Assert.Null(ViewerNameSanitizer.Sanitize(name));
        }

        [Fact]
        public async Task Join_NameOnlyBidiOverride_IsRefusedAsInvalidLink()
        {
            // protocol.ts allows no other decision reason (`reason?: 'invalid-link'`); the page now refuses such names first.
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();

            rig.PushJoin(RemoteShareRig.ViewerId(1), "‮");

            await Wait.Until(() => rig.Socket.SentOfType("decision").Count == 1);
            Assert.Equal("invalid-link", rig.Socket.SentOfType("decision").Single().GetProperty("reason").GetString());
            Assert.Empty(rig.Joins);
        }

        // ------------------------------------------------------------------ 4: keep-last with a still picture

        [Fact]
        public void Reduce_BlurredButAppShowsAPicture_Shows()
        {
            Assert.Equal(new RemoteViewState(true, false), ViewStateReducer.Reduce(SharedViewState.Blurred, null, showingPicture: true));
            Assert.Equal(new RemoteViewState(false, true), ViewStateReducer.Reduce(new SharedViewState(false, true), null, showingPicture: true));
            Assert.Equal(new RemoteViewState(false, false), ViewStateReducer.Reduce(SharedViewState.Blurred, TimeSpan.FromSeconds(5), showingPicture: false));
        }

        [Fact]
        public async Task KeepLast_StillPictureWithoutFrames_KeepsShowingUntilCaptureStops()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var (_, peer) = await rig.WatchingViewerAsync(1);
            rig.Video.IsShowingPicture = true;
            rig.Bridge.Set(true, false);
            rig.Video.Encode(true);
            await Wait.Until(() => peer.States.LastOrDefault() == "{\"show\":true,\"paused\":false}");

            // Focus moves to an unpicked window; keep-last keeps the capture, the window is still: no frames.
            rig.Bridge.Set(false, false);
            rig.Time.Advance(TimeSpan.FromSeconds(3));
            await Task.Delay(50);
            Assert.Equal("{\"show\":true,\"paused\":false}", peer.States.LastOrDefault());

            // "Show a message" fallback: capture stopped.
            rig.Video.IsShowingPicture = false;
            rig.Time.Advance(TimeSpan.FromMilliseconds(400));
            await Wait.Until(() => peer.States.LastOrDefault() == "{\"show\":false,\"paused\":false}");
        }

        // ------------------------------------------------------------------ 5: dropped peer

        [Fact]
        public async Task WatchingPeerLost_ReportsFailedNotRemoveAndRaisesWatchingFailure()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var (id, peer) = await rig.WatchingViewerAsync(1);

            peer.RaiseLost();

            await Wait.Until(() => rig.Socket.SentOfType("failed").Count == 1);
            Assert.Equal(id, rig.Socket.SentOfType("failed").Single().GetProperty("viewerId").GetString());
            Assert.Empty(rig.Socket.SentOfType("remove"));
            Assert.Empty(rig.Service.Viewers);
            Assert.True(peer.Disposed);
            Assert.Equal(0, rig.Video.RemoteViewerCount);
            await Wait.Until(() => rig.ConnectFailures.Count == 1);
            rig.ConnectFailures.TryPeek(out var lost);
            Assert.Equal((id, RemoteViewerStatus.Watching), (lost.Id, lost.Status));
        }

        [Fact]
        public async Task PeerDisconnected_IsLostOnlyAfterFiveSeconds()
        {
            var time = new ManualTimeProvider();
            using var connection = new RemoteViewerConnection(Array.Empty<string>(), time);
            var lost = 0;
            connection.Lost += () => lost++;

            connection.OnConnectionStateChange(RTCPeerConnectionState.disconnected);
            time.Advance(TimeSpan.FromSeconds(4));
            await Task.Delay(30);
            Assert.Equal(0, lost);

            time.Advance(TimeSpan.FromSeconds(1));
            await Wait.Until(() => lost == 1);
        }

        [Fact]
        public async Task PeerDisconnectedThenConnectedAgain_IsNotLost()
        {
            var time = new ManualTimeProvider();
            using var connection = new RemoteViewerConnection(Array.Empty<string>(), time);
            var lost = 0;
            connection.Lost += () => lost++;

            connection.OnConnectionStateChange(RTCPeerConnectionState.disconnected);
            time.Advance(TimeSpan.FromSeconds(2));
            connection.OnConnectionStateChange(RTCPeerConnectionState.connected);
            time.Advance(TimeSpan.FromSeconds(10));
            await Task.Delay(50);

            Assert.Equal(0, lost);
        }

        [Fact]
        public void PeerFailed_IsLostAtOnce()
        {
            using var connection = new RemoteViewerConnection(Array.Empty<string>(), new ManualTimeProvider());
            var lost = 0;
            connection.Lost += () => lost++;

            connection.OnConnectionStateChange(RTCPeerConnectionState.failed);
            connection.OnConnectionStateChange(RTCPeerConnectionState.closed);

            Assert.Equal(1, lost);
        }

        // ------------------------------------------------------------------ 6: service restarted (404) on reconnect

        [Fact]
        public async Task Reconnect_404_EndsAtOnceWithServiceLost()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            rig.Transport.ConnectFailure = new InviteServiceException(true, "404", gone: true);

            rig.Socket.Drop();
            await Wait.Until(() => rig.Service.State == RemoteShareState.Reconnecting);
            await rig.AdvanceAsync(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(1));

            await Wait.Until(() => rig.Service.State == RemoteShareState.Off);
            Assert.Equal(RemoteShareEndReason.ServiceLost, rig.Service.LastEndReason);
            Assert.Equal(2, rig.Transport.ConnectCalls);
        }

        [Fact]
        public async Task Reconnect_ErrorNotFoundInsteadOfReady_EndsAtOnce()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            rig.Transport.FirstFrame = new { t = "error", code = "not-found" };

            rig.Socket.Drop();
            await Wait.Until(() => rig.Service.State == RemoteShareState.Reconnecting);
            await rig.AdvanceAsync(TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(1));

            await Wait.Until(() => rig.Service.State == RemoteShareState.Off);
            Assert.Equal(RemoteShareEndReason.ServiceLost, rig.Service.LastEndReason);
            Assert.Equal(2, rig.Transport.ConnectCalls);
        }

        [Fact]
        public async Task Reconnect_ServerErrors_KeepRetryingWithinGrace()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            rig.Transport.ConnectFailure = new InviteServiceException(false, "503");

            rig.Socket.Drop();
            await Wait.Until(() => rig.Service.State == RemoteShareState.Reconnecting);
            await rig.AdvanceAsync(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(1));
            Assert.Equal(RemoteShareState.Reconnecting, rig.Service.State);
            Assert.True(rig.Transport.ConnectCalls >= 4);

            rig.Transport.ConnectFailure = null;
            await rig.AdvanceAsync(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(1));
            await Wait.Until(() => rig.Service.State == RemoteShareState.Live);
        }

        // ------------------------------------------------------------------ 8: viewer that already left

        [Fact]
        public async Task UnknownViewerError_ForViewerThatLeft_IsIgnored()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var (id, _) = await rig.WatchingViewerAsync(1);
            var (other, _) = await rig.WatchingViewerAsync(2);
            rig.Socket.Push(new { t = "left", viewerId = id, reason = "closed" });
            await Wait.Until(() => rig.Service.Viewers.Count == 1);
            var sentBefore = rig.Socket.Sent.Count;

            rig.Socket.Push(new { t = "error", code = "unknown-viewer", viewerId = id });
            await Task.Delay(50);

            Assert.Equal(RemoteShareState.Live, rig.Service.State);
            Assert.Equal(other, rig.Service.Viewers.Single().Id);
            Assert.Equal(sentBefore, rig.Socket.Sent.Count);
        }

        [Fact]
        public async Task LeftViewer_GetsNoMessageAfterwards()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var (id, peer) = await rig.WatchingViewerAsync(1);
            rig.Socket.Push(new { t = "left", viewerId = id, reason = "closed" });
            await Wait.Until(() => rig.Service.Viewers.Count == 0);

            peer.RaiseLost();
            Assert.Equal(RemoteDecisionResult.UnknownViewer, rig.Service.Remove(id));
            await Task.Delay(50);

            Assert.DoesNotContain(rig.Socket.SentMessages(), m => m.TryGetProperty("viewerId", out var v) && v.GetString() == id && m.GetProperty("t").GetString() != "decision" && m.GetProperty("t").GetString() != "offer");
        }

        // ------------------------------------------------------------------ policy turned on while live

        [Fact]
        public async Task PolicyTurnedOnWhileLive_NextJoinEndsTheShare()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            rig.Policy.IsDisabled = true;

            rig.PushJoin(RemoteShareRig.ViewerId(1), "Ana");

            await Wait.Until(() => rig.Service.State == RemoteShareState.Off);
            Assert.Equal(RemoteShareEndReason.DisabledByPolicy, rig.Service.LastEndReason);
            Assert.Empty(rig.Joins);
            Assert.Single(rig.Socket.SentOfType("end"));
        }
    }
}
