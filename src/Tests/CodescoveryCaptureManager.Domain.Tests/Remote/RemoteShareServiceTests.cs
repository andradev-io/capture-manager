using System;
using System.Buffers.Text;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using CodescoveryCaptureManager.Domain.Profiles;
using CodescoveryCaptureManager.Domain.Remote;
using Xunit;

namespace CodescoveryCaptureManager.Domain.Tests.Remote
{
    public sealed class RemoteShareServiceTests
    {
        // ------------------------------------------------------------------ nothing before StartAsync, policy, address

        [Fact]
        public void Construct_MakesNoNetworkCallAndTouchesNothing()
        {
            using var rig = new RemoteShareRig();

            Assert.Equal(0, rig.Transport.CreateCalls);
            Assert.Equal(0, rig.Transport.ConnectCalls);
            Assert.Equal(0, rig.Peers.Count);
            Assert.False(rig.Video.HasSubscribers);
            Assert.Equal(RemoteShareState.Off, rig.Service.State);
            Assert.Null(rig.Service.Current);
            Assert.Empty(rig.Service.Viewers);
            Assert.Equal(RemoteShareEndReason.None, rig.Service.LastEndReason);
        }

        [Fact]
        public void DecisionsBeforeStart_AreNotLive()
        {
            using var rig = new RemoteShareRig();

            Assert.Equal(RemoteDecisionResult.NotLive, rig.Service.Allow("x"));
            Assert.Equal(RemoteDecisionResult.NotLive, rig.Service.Deny("x"));
            Assert.Equal(RemoteDecisionResult.NotLive, rig.Service.Remove("x"));
            Assert.Equal(0, rig.Transport.CreateCalls);
        }

        [Fact]
        public async Task Start_DisabledByPolicy_IsRefusedWithoutNetwork()
        {
            using var rig = new RemoteShareRig();
            rig.Policy.IsDisabled = true;

            var result = await rig.Service.StartAsync();

            Assert.False(rig.Service.IsAvailable);
            Assert.Equal(RemoteShareStartError.DisabledByPolicy, result.Error);
            Assert.Equal(0, rig.Transport.CreateCalls);
            Assert.Equal(RemoteShareState.Off, rig.Service.State);
        }

        [Fact]
        public void IsAvailable_TrueWhenPolicyAllows()
        {
            using var rig = new RemoteShareRig();

            Assert.True(rig.Service.IsAvailable);
        }

        [Theory]
        [InlineData(RemoteShareOptions.PlaceholderServiceUrl)]
        [InlineData("http://invite.example.com")]
        public async Task Start_PlaceholderOrPlainHttp_IsServiceNotConfigured(string url)
        {
            using var rig = new RemoteShareRig();
            rig.Options.ServiceUrl = new Uri(url);

            var result = await rig.Service.StartAsync();

            Assert.Equal(RemoteShareStartError.ServiceNotConfigured, result.Error);
            Assert.Equal(0, rig.Transport.CreateCalls);
        }

        [Fact]
        public async Task Start_ServiceUnreachable_ReportsAndStaysOff()
        {
            using var rig = new RemoteShareRig();
            rig.Transport.CreateFailure = new InviteServiceException(false, "down");

            var result = await rig.Service.StartAsync();

            Assert.Equal(RemoteShareStartError.ServiceUnreachable, result.Error);
            Assert.Equal(RemoteShareState.Off, rig.Service.State);
        }

        [Fact]
        public async Task Start_ServiceRefused_Reports()
        {
            using var rig = new RemoteShareRig();
            rig.Transport.CreateFailure = new InviteServiceException(true, "429");

            var result = await rig.Service.StartAsync();

            Assert.Equal(RemoteShareStartError.ServiceRefused, result.Error);
            Assert.Equal(RemoteShareEndReason.ServiceRefused, rig.Service.LastEndReason);
        }

        [Fact]
        public async Task Start_NoReadyFromService_TimesOutAsRefused()
        {
            using var rig = new RemoteShareRig();
            rig.Transport.SendReady = false;

            var start = rig.Service.StartAsync();
            await Wait.Until(() => rig.Transport.ConnectCalls == 1);
            await rig.AdvanceAsync(TimeSpan.FromSeconds(11), TimeSpan.FromSeconds(1));

            Assert.Equal(RemoteShareStartError.ServiceRefused, (await start).Error);
            Assert.True(rig.Socket.Disposed);
        }

        // ------------------------------------------------------------------ live share

        [Fact]
        public async Task Start_GoesLiveWithLinkOfTheProtocolShape()
        {
            using var rig = new RemoteShareRig();
            rig.Settings = new AppSettings(InviteViewerLimit: 3, InviteLinkLifetimeMinutes: 30);

            var info = await rig.StartLiveAsync();

            Assert.Equal(RemoteShareState.Live, rig.Service.State);
            Assert.Equal(new CreateShareRequest(1, 3, 1800), rig.Transport.LastRequest);
            Assert.Equal(3, info.MaxViewers);
            Assert.Equal(rig.Time.GetUtcNow().AddMinutes(30), info.ExpiresAt);
            Assert.Matches("^http://127\\.0\\.0\\.1:8787/s/oKGio6SlpqeoqaqrrK2urw#k=[A-Za-z0-9_-]{43}$", info.Link.ToString());
            Assert.Equal(32, Base64Url.DecodeFromChars(info.Link.Fragment.Substring(3)).Length);
            Assert.True(rig.Video.HasSubscribers);
        }

        [Fact]
        public async Task Start_TwiceWhileLive_IsAlreadyLive()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();

            Assert.Equal(RemoteShareStartError.AlreadyLive, (await rig.Service.StartAsync()).Error);
            Assert.Equal(1, rig.Transport.CreateCalls);
        }

        [Theory]
        [InlineData(0, 2, 1, 300)]
        [InlineData(99, 9999, 10, 28800)]
        public async Task Start_SettingsOutOfRange_AreClamped(int limit, int minutes, int expectedLimit, int expectedSeconds)
        {
            using var rig = new RemoteShareRig();
            rig.Settings = new AppSettings(InviteViewerLimit: limit, InviteLinkLifetimeMinutes: minutes);

            await rig.StartLiveAsync();

            Assert.Equal(new CreateShareRequest(1, expectedLimit, expectedSeconds), rig.Transport.LastRequest);
        }

        [Fact]
        public async Task Secret_IsNewForEveryShare()
        {
            using var rig = new RemoteShareRig();
            var first = (await rig.StartLiveAsync()).Link.Fragment;
            await rig.Service.StopAsync();

            var second = (await rig.StartLiveAsync()).Link.Fragment;

            Assert.NotEqual(first, second);
        }

        [Fact]
        public async Task Stop_SendsEndClosesSocketAndClearsEverything()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var (_, peer) = await rig.WatchingViewerAsync(1);

            await rig.Service.StopAsync();

            Assert.Single(rig.Socket.SentOfType("end"));
            Assert.True(rig.Socket.Closed);
            Assert.True(peer.Disposed);
            Assert.Equal(RemoteShareState.Off, rig.Service.State);
            Assert.Null(rig.Service.Current);
            Assert.Empty(rig.Service.Viewers);
            Assert.Equal(RemoteShareEndReason.UserStopped, rig.Service.LastEndReason);
            Assert.Equal(0, rig.Video.RemoteViewerCount);
            Assert.False(rig.Video.HasSubscribers);
            await rig.Service.StopAsync(); // idempotent
        }

        [Fact]
        public async Task Expiry_EndsTheShareAsExpired()
        {
            using var rig = new RemoteShareRig();
            rig.Settings = new AppSettings(InviteLinkLifetimeMinutes: 5);
            await rig.StartLiveAsync();

            rig.Time.Advance(TimeSpan.FromMinutes(5));

            await Wait.Until(() => rig.Service.State == RemoteShareState.Off);
            Assert.Equal(RemoteShareEndReason.Expired, rig.Service.LastEndReason);
            Assert.Single(rig.Socket.SentOfType("end"));
        }

        [Fact]
        public async Task ServiceEndedExpired_EndsTheShareAsExpired()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();

            rig.Socket.Push(new { t = "ended", reason = "expired" });

            await Wait.Until(() => rig.Service.State == RemoteShareState.Off);
            Assert.Equal(RemoteShareEndReason.Expired, rig.Service.LastEndReason);
        }

        [Fact]
        public async Task Ping_IsSentEveryInterval()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();

            rig.Time.Advance(TimeSpan.FromSeconds(25));
            rig.Time.Advance(TimeSpan.FromSeconds(25));

            await Wait.Until(() => rig.Socket.SentOfType("ping").Count == 2);
        }

        // ------------------------------------------------------------------ joining

        [Fact]
        public async Task Join_ValidSeal_RaisesJoinRequestedWithTheName()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();

            var id = await rig.JoinAsync(1, "Ana");

            await Wait.Until(() => rig.Joins.Count == 1);
            Assert.True(rig.Joins.TryPeek(out var join));
            Assert.Equal((id, "Ana"), (join.ViewerId, join.Name));
            var viewer = Assert.Single(rig.Service.Viewers);
            Assert.Equal(RemoteViewerStatus.Waiting, viewer.Status);
        }

        [Fact]
        public async Task Join_HostileName_IsSanitised()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();

            await rig.JoinAsync(1, "‮evil\u0000<b>" + new string('x', 100));

            await Wait.Until(() => rig.Joins.Count == 1);
            rig.Joins.TryPeek(out var join);
            Assert.Equal(40, join.Name.Length);
            Assert.StartsWith("evil<b>", join.Name);
            Assert.DoesNotContain('‮', join.Name);
        }

        [Theory]
        [InlineData("wrong-secret")]
        [InlineData("wrong-viewer")]
        [InlineData("wrong-purpose")]
        [InlineData("garbage")]
        [InlineData("empty-name")]
        public async Task Join_BadSeal_DecidesInvalidLinkSilently(string variant)
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var id = RemoteShareRig.ViewerId(1);
            var seal = rig.SealFromLink();
            var name = JsonSerializer.Serialize(new { name = "Ana" });
            var sealedJoin = variant switch
            {
                "wrong-secret" => new InviteSeal(new byte[32], FakeTransport.Code).Seal("join", id, name),
                "wrong-viewer" => seal.Seal("join", RemoteShareRig.ViewerId(2), name),
                "wrong-purpose" => seal.Seal("answer", id, name),
                "empty-name" => seal.Seal("join", id, "{\"name\":\" \\u202e \"}"),
                _ => "garbage",
            };

            rig.Socket.Push(new { t = "join", viewerId = id, @sealed = sealedJoin });

            await Wait.Until(() => rig.Socket.SentOfType("decision").Count == 1);
            var decision = rig.Socket.SentOfType("decision").Single();
            Assert.False(decision.GetProperty("allow").GetBoolean());
            Assert.Equal("invalid-link", decision.GetProperty("reason").GetString());
            await Task.Delay(50);
            Assert.Empty(rig.Joins);
            Assert.Empty(rig.Service.Viewers);
        }

        // ------------------------------------------------------------------ approval

        [Fact]
        public async Task NoOfferAndNoPeer_BeforeAllow()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            await rig.JoinAsync(1);
            await Task.Delay(50);

            Assert.Equal(0, rig.Peers.Count);
            Assert.Empty(rig.Socket.SentOfType("offer"));
            Assert.Empty(rig.Socket.SentOfType("decision"));
        }

        [Fact]
        public async Task Allow_SendsDecisionThenSealedOffer()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var id = await rig.JoinAsync(1);

            Assert.Equal(RemoteDecisionResult.Done, rig.Service.Allow(id));

            await Wait.Until(() => rig.Socket.SentOfType("offer").Count == 1);
            var types = rig.Socket.SentMessages().Select(m => m.GetProperty("t").GetString()).Where(t => t != "ping").ToArray();
            Assert.Equal(new[] { "decision", "offer" }, types);
            Assert.True(rig.Socket.SentOfType("decision").Single().GetProperty("allow").GetBoolean());
            var offer = rig.Socket.SentOfType("offer").Single();
            Assert.True(rig.SealFromLink().TryOpen("offer", id, offer.GetProperty("sealed").GetString(), 49152, out var plain));
            Assert.StartsWith("v=0", JsonDocument.Parse(plain).RootElement.GetProperty("sdp").GetString());
            Assert.Equal(RemoteViewerStatus.Connecting, rig.Service.Viewers.Single().Status);
            Assert.Equal(1, rig.Video.RemoteViewerCount);
        }

        [Fact]
        public async Task Allow_WhenFull_ReturnsShareFull()
        {
            using var rig = new RemoteShareRig();
            rig.Settings = new AppSettings(InviteViewerLimit: 1);
            await rig.StartLiveAsync();
            var first = await rig.JoinAsync(1);
            var second = await rig.JoinAsync(2);

            Assert.Equal(RemoteDecisionResult.Done, rig.Service.Allow(first));
            Assert.Equal(RemoteDecisionResult.ShareFull, rig.Service.Allow(second));

            await Task.Delay(50);
            Assert.Equal(1, rig.Peers.Count);
            Assert.Equal(RemoteViewerStatus.Waiting, rig.Service.Viewers.Single(v => v.Id == second).Status);
        }

        [Fact]
        public async Task Allow_UnknownOrTwice_IsUnknownViewer()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var id = await rig.JoinAsync(1);

            Assert.Equal(RemoteDecisionResult.UnknownViewer, rig.Service.Allow("nobody"));
            Assert.Equal(RemoteDecisionResult.UnknownViewer, rig.Service.Allow(null));
            Assert.Equal(RemoteDecisionResult.Done, rig.Service.Allow(id));
            Assert.Equal(RemoteDecisionResult.UnknownViewer, rig.Service.Allow(id));
            Assert.Equal(RemoteDecisionResult.UnknownViewer, rig.Service.Deny(id));
        }

        [Fact]
        public async Task Deny_SendsDecisionFalseAndForgetsTheViewer()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var id = await rig.JoinAsync(1);

            Assert.Equal(RemoteDecisionResult.Done, rig.Service.Deny(id));

            await Wait.Until(() => rig.Socket.SentOfType("decision").Count == 1);
            var decision = rig.Socket.SentOfType("decision").Single();
            Assert.False(decision.GetProperty("allow").GetBoolean());
            Assert.False(decision.TryGetProperty("reason", out _));
            Assert.Empty(rig.Service.Viewers);
            Assert.Equal(0, rig.Peers.Count);
        }

        [Fact]
        public async Task Remove_WatchingViewer_ClosesPeerAndTellsTheService()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var (id, peer) = await rig.WatchingViewerAsync(1);

            Assert.Equal(RemoteDecisionResult.Done, rig.Service.Remove(id));

            await Wait.Until(() => rig.Socket.SentOfType("remove").Count == 1);
            Assert.True(peer.Disposed);
            Assert.Empty(rig.Service.Viewers);
            Assert.Equal(0, rig.Video.RemoteViewerCount);
        }

        [Fact]
        public async Task Left_FromService_DropsTheViewer()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var (id, peer) = await rig.WatchingViewerAsync(1);

            rig.Socket.Push(new { t = "left", viewerId = id, reason = "closed" });

            await Wait.Until(() => rig.Service.Viewers.Count == 0);
            Assert.True(peer.Disposed);
        }

        // ------------------------------------------------------------------ connecting

        [Fact]
        public async Task Connected_BecomesWatchingWithKeyFrameAndState()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var keyFramesBefore = rig.Video.KeyFrameRequests;

            var (_, peer) = await rig.WatchingViewerAsync(1);

            Assert.True(rig.Video.KeyFrameRequests > keyFramesBefore);
            await Wait.Until(() => !peer.States.IsEmpty);
            Assert.Equal(1, rig.Video.RemoteViewerCount);
        }

        [Fact]
        public async Task ConnectTimeout_RaisesViewerConnectFailedAndFreesTheSlot()
        {
            using var rig = new RemoteShareRig();
            rig.Settings = new AppSettings(InviteViewerLimit: 1);
            await rig.StartLiveAsync();
            var (id, peer) = await rig.AnsweredViewerAsync(1);

            rig.Time.Advance(TimeSpan.FromSeconds(10));

            await Wait.Until(() => rig.ConnectFailures.Count == 1);
            rig.ConnectFailures.TryPeek(out var failed);
            Assert.Equal(id, failed.Id);
            Assert.Equal(RemoteViewerStatus.Connecting, failed.Status);
            Assert.True(peer.Disposed);
            Assert.Single(rig.Socket.SentOfType("failed"));
            Assert.Empty(rig.Service.Viewers);
            Assert.Equal(0, rig.Video.RemoteViewerCount);

            var next = await rig.JoinAsync(2);
            Assert.Equal(RemoteDecisionResult.Done, rig.Service.Allow(next));
        }

        [Fact]
        public async Task HandshakeTimeout_NoAnswer_FailsTheViewer()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var id = await rig.JoinAsync(1);
            rig.Service.Allow(id);
            await Wait.Until(() => rig.Socket.SentOfType("offer").Count == 1);

            rig.Time.Advance(TimeSpan.FromSeconds(30));

            await Wait.Until(() => rig.ConnectFailures.Count == 1);
            Assert.Empty(rig.Service.Viewers);
        }

        [Fact]
        public async Task BadAnswer_FailsTheViewer()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var id = await rig.JoinAsync(1);
            rig.Service.Allow(id);
            await Wait.Until(() => rig.Socket.SentOfType("offer").Count == 1);

            rig.Socket.Push(new { t = "answer", viewerId = id, @sealed = rig.SealFromLink().Seal("offer", id, "{\"sdp\":\"x\"}") });

            await Wait.Until(() => rig.ConnectFailures.Count == 1);
            Assert.Null(rig.Peers.Last.AppliedAnswer);
        }

        [Fact]
        public async Task KeyFrameRequests_FromBrowser_AreLimitedToOnePerInterval()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var (_, peer) = await rig.WatchingViewerAsync(1);
            var before = rig.Video.KeyFrameRequests;

            peer.RaiseKeyFrameRequested();
            peer.RaiseKeyFrameRequested();
            peer.RaiseKeyFrameRequested();
            Assert.Equal(before + 1, rig.Video.KeyFrameRequests);

            rig.Time.Advance(TimeSpan.FromSeconds(1));
            peer.RaiseKeyFrameRequested();
            Assert.Equal(before + 2, rig.Video.KeyFrameRequests);
        }

        // ------------------------------------------------------------------ frames

        [Fact]
        public async Task Frames_ReachWatchingViewersWithElapsedRtpDuration()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var (_, peer) = await rig.WatchingViewerAsync(1);

            rig.Video.Encode(true);
            await Wait.Until(() => peer.Video.Count == 1);
            rig.Time.Advance(TimeSpan.FromMilliseconds(100));
            rig.Video.Encode();
            await Wait.Until(() => peer.Video.Count == 2);

            Assert.Equal(9000u, peer.Video.ToArray()[1].Duration);
        }

        [Fact]
        public async Task Frames_WithoutWatchers_AreNotSent()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var (_, peer) = await rig.AnsweredViewerAsync(1);

            rig.Video.Encode(true);
            await Task.Delay(50);

            Assert.Empty(peer.Video);
        }

        // ------------------------------------------------------------------ view state (only show / paused)

        [Fact]
        public async Task ViewState_Paused_SendsShowFalsePausedTrue()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var (_, peer) = await rig.WatchingViewerAsync(1);
            rig.Bridge.Set(true, false);
            await Wait.Until(() => peer.States.Contains("{\"show\":true,\"paused\":false}"));

            rig.Bridge.Set(false, true);

            await Wait.Until(() => peer.States.LastOrDefault() == "{\"show\":false,\"paused\":true}");
        }

        [Fact]
        public async Task ViewState_BlurredWithRecentFrames_ShowsUntil700MsWithoutFrames()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var (_, peer) = await rig.WatchingViewerAsync(1);
            rig.Bridge.Set(true, false);
            await Wait.Until(() => peer.States.LastOrDefault() == "{\"show\":true,\"paused\":false}");

            rig.Video.Encode();
            rig.Bridge.Set(false, false);
            await Task.Delay(50);
            Assert.Equal("{\"show\":true,\"paused\":false}", peer.States.LastOrDefault());

            rig.Time.Advance(TimeSpan.FromMilliseconds(800));

            await Wait.Until(() => peer.States.LastOrDefault() == "{\"show\":false,\"paused\":false}");
        }

        [Fact]
        public async Task Transport_NeverCarriesTitleProcessOrHandle()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var (id, peer) = await rig.WatchingViewerAsync(1);
            rig.Bridge.Set(true, false);
            rig.Video.Encode(true);
            rig.Bridge.Set(false, true);
            await Wait.Until(() => peer.States.Count >= 2);
            await rig.Service.StopAsync();

            foreach (var state in peer.States)
            {
                using var document = JsonDocument.Parse(state);
                Assert.Equal(new[] { "paused", "show" }, document.RootElement.EnumerateObject().Select(p => p.Name).OrderBy(n => n));
            }
            var everything = string.Join("\n", rig.Socket.Sent.Concat(peer.States));
            foreach (var word in new[] { "title", "process", "handle", "focused" })
                Assert.DoesNotContain(word, everything, StringComparison.OrdinalIgnoreCase);
        }

        // ------------------------------------------------------------------ reconnect

        [Fact]
        public async Task SocketDrop_Reconnecting_ThenLiveAgainWithinGrace()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            var (_, peer) = await rig.WatchingViewerAsync(1);
            rig.Transport.ConnectFails = true;

            rig.Socket.Drop();
            await Wait.Until(() => rig.Service.State == RemoteShareState.Reconnecting);
            Assert.NotNull(rig.Service.Current);
            Assert.Equal(RemoteDecisionResult.NotLive, rig.Service.Allow("x"));

            await rig.AdvanceAsync(TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(1));
            rig.Transport.ConnectFails = false;
            await rig.AdvanceAsync(TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(1));

            await Wait.Until(() => rig.Service.State == RemoteShareState.Live);
            Assert.False(peer.Disposed);
            Assert.Single(rig.Service.Viewers);
            Assert.Equal(2, rig.Transport.Sockets.Count);
        }

        [Fact]
        public async Task SocketDrop_NotBackWithinGrace_EndsWithServiceLost()
        {
            using var rig = new RemoteShareRig();
            await rig.StartLiveAsync();
            rig.Transport.ConnectFails = true;

            rig.Socket.Drop();
            await Wait.Until(() => rig.Service.State == RemoteShareState.Reconnecting);
            await rig.AdvanceAsync(TimeSpan.FromSeconds(31), TimeSpan.FromSeconds(1));

            await Wait.Until(() => rig.Service.State == RemoteShareState.Off);
            Assert.Equal(RemoteShareEndReason.ServiceLost, rig.Service.LastEndReason);
            Assert.True(rig.Transport.ConnectCalls > 2);
        }

        // ------------------------------------------------------------------ events

        [Fact]
        public async Task Changed_IsRaisedOnABackgroundThread()
        {
            using var rig = new RemoteShareRig();
            var raised = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            rig.Service.Changed += () => raised.TrySetResult(System.Threading.Thread.CurrentThread.IsThreadPoolThread);

            await rig.StartLiveAsync();

            Assert.True(await raised.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        }
    }
}
