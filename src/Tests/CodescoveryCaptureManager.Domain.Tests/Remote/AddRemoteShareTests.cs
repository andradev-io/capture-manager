using System;
using System.Collections.Generic;
using CodescoveryCaptureManager.Domain.Extensions;
using CodescoveryCaptureManager.Domain.Interfaces;
using CodescoveryCaptureManager.Domain.Profiles;
using CodescoveryCaptureManager.Domain.Remote;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CodescoveryCaptureManager.Domain.Tests.Remote
{
    public sealed class AddRemoteShareTests
    {
        private sealed class StubProfiles : IProfileService
        {
            public IReadOnlyList<CaptureProfile> Profiles => Array.Empty<CaptureProfile>();
            public CaptureProfile Active => null;
            public AppSettings Settings => new AppSettings();
            public event Action Changed { add { } remove { } }
            public CaptureProfile Save(CaptureProfile profile, bool makeActive) => profile;
            public void Delete(Guid profileId) { }
            public ProfileApplyResult Apply(Guid profileId) => throw new NotSupportedException();
            public void ClearActive() { }
            public void UpdateSettings(Func<AppSettings, AppSettings> change) { }
        }

        [Fact]
        public void AddRemoteShare_ResolvesOneInertSingleton()
        {
            var video = new FakeVideoStream();
            var services = new ServiceCollection()
                .AddSingleton<IProfileService>(new StubProfiles())
                .AddSingleton<IVideoStream>(video)
                .AddSingleton<IFocusBridge>(new FakeFocusBridge())
                .AddRemoteShare()
                // Tests never read the real registry.
                .AddSingleton<IRemoteSharePolicy>(new FakePolicy());
            using var provider = services.BuildServiceProvider();

            var service = provider.GetRequiredService<IRemoteShareService>();

            Assert.Same(service, provider.GetRequiredService<IRemoteShareService>());
            Assert.Equal(RemoteShareState.Off, service.State);
            Assert.True(service.IsAvailable);
            Assert.False(video.HasSubscribers);
            Assert.NotNull(provider.GetRequiredService<RemoteShareOptions>().ServiceUrl);
        }
    }
}
