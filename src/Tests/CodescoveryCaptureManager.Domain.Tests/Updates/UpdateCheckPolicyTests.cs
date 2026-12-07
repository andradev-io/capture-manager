using System;
using System.IO;
using CodescoveryCaptureManager.Domain.Profiles;
using CodescoveryCaptureManager.Domain.Services;
using CodescoveryCaptureManager.Domain.Updates;
using Xunit;

namespace CodescoveryCaptureManager.Domain.Tests.Updates
{
    public sealed class UpdateCheckPolicyTests : IDisposable
    {
        private readonly string _directory = Path.Combine(Path.GetTempPath(), "ccm-tests-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
        }

        [Fact]
        public void Default_CheckForUpdates_IsOn()
        {
            Assert.True(new AppSettings().CheckForUpdates);
            Assert.True(UpdateCheckPolicy.ShouldCheck(new AppSettings()));
        }

        [Fact]
        public void ShouldCheck_NoSettings_IsOn()
        {
            Assert.True(UpdateCheckPolicy.ShouldCheck(null));
        }

        [Fact]
        public void ShouldCheck_TurnedOff_IsOff()
        {
            Assert.False(UpdateCheckPolicy.ShouldCheck(new AppSettings() with { CheckForUpdates = false }));
        }

        [Fact]
        public void LoadSettings_MissingFile_ChecksForUpdates()
        {
            Assert.True(UpdateCheckPolicy.ShouldCheck(new JsonProfileStore(_directory).LoadSettings()));
        }

        // settings.json as written by a version without the field.
        [Fact]
        public void LoadSettings_OldFileWithoutField_ChecksForUpdates()
        {
            Directory.CreateDirectory(_directory);
            File.WriteAllText(Path.Combine(_directory, "settings.json"),
                "{\n  \"lastProfileId\": null,\n  \"fallbackMode\": \"KeepLast\",\n  \"exitOnClose\": true,\n  \"windowTitle\": null,\n  \"pauseHotkey\": \"Ctrl+Alt+P\",\n  \"inviteViewerLimit\": 3,\n  \"inviteLinkLifetimeMinutes\": 30\n}");

            var settings = new JsonProfileStore(_directory).LoadSettings();

            Assert.Equal("KeepLast", settings.FallbackMode);
            Assert.Equal(3, settings.InviteViewerLimit);
            Assert.True(settings.CheckForUpdates);
            Assert.True(UpdateCheckPolicy.ShouldCheck(settings));
        }

        [Fact]
        public void SettingsRoundTrip_TurnedOff_StaysOff()
        {
            var store = new JsonProfileStore(_directory);
            store.SaveSettings(new AppSettings(FallbackMode: "KeepLast", CheckForUpdates: false));

            var json = File.ReadAllText(Path.Combine(_directory, "settings.json"));
            var loaded = new JsonProfileStore(_directory).LoadSettings();

            Assert.Contains("\"checkForUpdates\": false", json);
            Assert.False(loaded.CheckForUpdates);
            Assert.False(UpdateCheckPolicy.ShouldCheck(loaded));
            Assert.Equal("KeepLast", loaded.FallbackMode);
        }

        [Fact]
        public void SettingsRoundTrip_TurnedBackOn_IsOn()
        {
            var store = new JsonProfileStore(_directory);
            store.SaveSettings(new AppSettings(CheckForUpdates: false));
            store.SaveSettings(store.LoadSettings() with { CheckForUpdates = true });

            Assert.True(UpdateCheckPolicy.ShouldCheck(new JsonProfileStore(_directory).LoadSettings()));
        }
    }
}
