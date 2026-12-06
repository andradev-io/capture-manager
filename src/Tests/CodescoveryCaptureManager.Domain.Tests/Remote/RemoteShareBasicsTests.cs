using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using CodescoveryCaptureManager.Domain.Remote;
using Xunit;

namespace CodescoveryCaptureManager.Domain.Tests.Remote
{
    public sealed class ViewStateReducerTests
    {
        private static readonly SharedViewState Focused = new SharedViewState(true, false);
        private static readonly SharedViewState Paused = new SharedViewState(false, true);

        [Fact]
        public void Reduce_Focused_Shows() => Assert.Equal(new RemoteViewState(true, false), ViewStateReducer.Reduce(Focused, null));

        [Fact]
        public void Reduce_Paused_HidesEvenWithFreshFrames()
            => Assert.Equal(new RemoteViewState(false, true), ViewStateReducer.Reduce(Paused, TimeSpan.Zero));

        [Fact]
        public void Reduce_BlurredWithRecentFrames_Shows()
            => Assert.Equal(new RemoteViewState(true, false), ViewStateReducer.Reduce(SharedViewState.Blurred, TimeSpan.FromMilliseconds(699)));

        [Fact]
        public void Reduce_BlurredWithoutFramesFor700Ms_Hides()
            => Assert.Equal(new RemoteViewState(false, false), ViewStateReducer.Reduce(SharedViewState.Blurred, TimeSpan.FromMilliseconds(700)));

        [Fact]
        public void Reduce_BlurredNoFrameEver_Hides()
            => Assert.Equal(new RemoteViewState(false, false), ViewStateReducer.Reduce(SharedViewState.Blurred, null));

        [Fact]
        public void ToJson_HasExactlyShowAndPaused()
        {
            using var document = JsonDocument.Parse(new RemoteViewState(true, false).ToJson());

            Assert.Equal(new[] { "paused", "show" }, document.RootElement.EnumerateObject().Select(p => p.Name).OrderBy(n => n));
            Assert.Equal("{\"show\":false,\"paused\":true}", new RemoteViewState(false, true).ToJson());
        }
    }

    public sealed class RegistryRemoteSharePolicyTests
    {
        private sealed class Reader : IMachinePolicyReader
        {
            public int? Value { get; set; }
            public List<(string Key, string Name)> Reads { get; } = new List<(string, string)>();

            public int? ReadDword(string keyPath, string valueName)
            {
                Reads.Add((keyPath, valueName));
                return Value;
            }
        }

        [Theory]
        [InlineData(1, true)]
        [InlineData(0, false)]
        [InlineData(2, false)]
        [InlineData(null, false)]
        public void IsDisabled_OnlyWhenDisableInviteIsOne(int? value, bool expected)
        {
            var reader = new Reader { Value = value };

            Assert.Equal(expected, new RegistryRemoteSharePolicy(reader).IsDisabled);
            Assert.Equal((@"SOFTWARE\Policies\Codescovery\CaptureManager", "DisableInvite"), reader.Reads.Single());
        }

        [Fact]
        public void IsDisabled_ReadsAgainEveryTime()
        {
            var reader = new Reader { Value = 0 };
            var policy = new RegistryRemoteSharePolicy(reader);
            Assert.False(policy.IsDisabled);

            reader.Value = 1;

            Assert.True(policy.IsDisabled);
        }
    }

    public sealed class RemoteShareOptionsTests
    {
        private static RemoteShareOptions From(string url = null, string stun = null)
            => RemoteShareOptions.FromEnvironment(name => name == RemoteShareOptions.ServiceUrlVariable ? url : name == RemoteShareOptions.StunServersVariable ? stun : null);

        [Fact]
        public void FromEnvironment_Unset_UsesTheOwnersServiceAndCloudflareStun()
        {
            var options = From();

            Assert.Equal(new Uri("https://cm.wk.andradev.io/"), options.ServiceUrl);
            Assert.True(InviteServiceAddress.IsUsable(options.ServiceUrl));
            Assert.Equal(new[] { RemoteShareOptions.DefaultStunServer }, options.StunServers);
        }

        [Fact]
        public void FromEnvironment_Url_IsUsed()
            => Assert.Equal(new Uri("http://127.0.0.1:8787"), From(" http://127.0.0.1:8787 ").ServiceUrl);

        [Fact]
        public void FromEnvironment_Blank_UsesTheOwnersService()
            => Assert.Equal(new Uri(RemoteShareOptions.DefaultServiceUrl), From("   ").ServiceUrl);

        [Fact]
        public void FromEnvironment_NotAUrl_IsThePlaceholder()
            => Assert.Equal(new Uri(RemoteShareOptions.PlaceholderServiceUrl), From("not a url").ServiceUrl);

        [Fact]
        public void FromEnvironment_Stun_KeepsOnlyStunUrls()
            => Assert.Equal(new[] { "stun:a.example:3478", "stun:b.example" }, From(stun: "stun:a.example:3478, turn:x.example ,http://y, stun:b.example").StunServers);

        [Fact]
        public void FromEnvironment_StunWithoutValidEntries_UsesDefault()
            => Assert.Equal(new[] { RemoteShareOptions.DefaultStunServer }, From(stun: "turn:x, ,").StunServers);

        [Theory]
        [InlineData("https://invite.example.com", true)]
        [InlineData("https://invite.example.com/base/", true)]
        [InlineData("http://127.0.0.1:8787", true)]
        [InlineData("http://localhost:8787", true)]
        [InlineData("http://[::1]:8787", true)]
        [InlineData("http://invite.example.com", false)]
        [InlineData("ftp://invite.example.com", false)]
        [InlineData(RemoteShareOptions.PlaceholderServiceUrl, false)]
        [InlineData("https://other.invalid/", false)]
        [InlineData("https://invite.example.com/?x=1", false)]
        [InlineData("https://user:pw@invite.example.com/", false)]
        public void IsUsable_HttpsOrLoopbackOnly(string url, bool expected)
            => Assert.Equal(expected, InviteServiceAddress.IsUsable(new Uri(url)));

        [Fact]
        public void Addresses_HaveTheProtocolShape()
        {
            var service = new Uri("https://invite.example.com/base");

            Assert.Equal("https://invite.example.com/base/api/shares", InviteServiceAddress.CreateShare(service).ToString());
            Assert.Equal("wss://invite.example.com/base/api/shares/CODE/presenter", InviteServiceAddress.PresenterSocket(service, "CODE").ToString());
            Assert.Equal("ws://127.0.0.1:8787/api/shares/CODE/presenter", InviteServiceAddress.PresenterSocket(new Uri("http://127.0.0.1:8787"), "CODE").ToString());
            Assert.Equal("https://invite.example.com/base/s/CODE#k=SECRET", InviteServiceAddress.Link(service, "CODE", "SECRET").ToString());
        }
    }

    public sealed class InviteProtocolTests
    {
        [Fact]
        public void Decision_SerializesProtocolNames()
        {
            Assert.Equal("{\"viewerId\":\"v\",\"allow\":false,\"reason\":\"invalid-link\",\"t\":\"decision\"}", InviteProtocol.Serialize(new DecisionMessage("v", false, "invalid-link")));
            Assert.Equal("{\"viewerId\":\"v\",\"allow\":true,\"t\":\"decision\"}", InviteProtocol.Serialize(new DecisionMessage("v", true)));
            Assert.Equal("{\"viewerId\":\"v\",\"sealed\":\"s\",\"t\":\"offer\"}", InviteProtocol.Serialize(new OfferMessage("v", "s")));
            Assert.Equal("{\"t\":\"end\"}", InviteProtocol.Serialize(new BareMessage("end")));
            Assert.Equal("{\"v\":1,\"maxViewers\":5,\"lifetimeSeconds\":7200}", InviteProtocol.Serialize(new CreateShareRequest(1, 5, 7200)));
        }

        [Fact]
        public void WorkerMessage_ParsesAndRejectsGarbage()
        {
            var join = WorkerMessage.TryParse("{\"t\":\"join\",\"viewerId\":\"v\",\"sealed\":\"s\",\"extra\":1}");
            Assert.Equal(("join", "v", "s"), (join.T, join.ViewerId, join.Sealed));
            Assert.Null(WorkerMessage.TryParse("not json"));
            Assert.Null(WorkerMessage.TryParse("{}"));
            Assert.Null(WorkerMessage.TryParse(null));
        }

        [Fact]
        public void RtpDuration_Is90kHzClamped()
        {
            Assert.Equal(1800u, RemoteShareService.RtpDuration(TimeSpan.FromMilliseconds(20).Ticks, TimeSpan.TicksPerSecond));
            Assert.Equal(1u, RemoteShareService.RtpDuration(0, TimeSpan.TicksPerSecond));
            Assert.Equal(90_000u, RemoteShareService.RtpDuration(TimeSpan.FromSeconds(5).Ticks, TimeSpan.TicksPerSecond));
        }
    }
}
