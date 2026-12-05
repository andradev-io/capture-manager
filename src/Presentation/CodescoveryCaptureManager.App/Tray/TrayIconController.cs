using System;
using System.Drawing;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using CodescoveryCaptureManager.App.Helpers;
using CodescoveryCaptureManager.App.Windows;
using CodescoveryCaptureManager.Domain.Interfaces;
using H.NotifyIcon;

namespace CodescoveryCaptureManager.App.Tray
{
    /// <summary>Notification-area icon: keeps the app (capture + stream) running without its window.</summary>
    internal sealed class TrayIconController : IDisposable
    {
        private readonly CapturedWindows _window;
        private readonly IProfileService _profiles;
        private readonly IFocusBridge _focusBridge;
        private readonly Action _exit;
        private readonly TaskbarIcon _icon;
        private readonly MenuItem _profilesMenu = new MenuItem { Header = "Profiles" };
        private readonly MenuItem _pauseItem = new MenuItem();
        private readonly MenuItem _inviteItem = new MenuItem { Header = "Invite people..." };
        private readonly MenuItem _sharedItem = new MenuItem { IsEnabled = false };
        private readonly MenuItem _stopSharingItem = new MenuItem { Header = "Stop sharing" };
        private readonly Separator _inviteSeparator = new Separator();

        public TrayIconController(CapturedWindows window, IProfileService profiles, IFocusBridge focusBridge, Action exit)
        {
            _window = window;
            _profiles = profiles;
            _focusBridge = focusBridge;
            _exit = exit;
            _icon = new TaskbarIcon
            {
                Icon = LoadIcon(),
                ToolTipText = AppInfo.Name,
                NoLeftClickDelay = true,
                ContextMenu = BuildMenu(),
            };
            _icon.TrayMouseDoubleClick += (_, _) => _window.ShowFromTray();
            _pauseItem.Click += (_, _) => _window.TogglePause();
            _window.PauseChanged += ShowPauseState;
            if (_window.Invite != null)
            {
                _inviteItem.Click += async (_, _) => await _window.OpenInviteAsync();
                _stopSharingItem.Click += async (_, _) => await _window.Invite.StopAsync();
                _window.Invite.Updated += ShowInviteState;
            }
            ShowInviteState();
            ShowPauseState();
            _icon.ForceCreate();
        }

        private static Icon LoadIcon()
        {
            var resource = Application.GetResourceStream(new Uri("pack://application:,,,/Assets/icon.ico"));
            using var stream = resource.Stream;
            return new Icon(stream);
        }

        private ContextMenu BuildMenu()
        {
            var menu = new ContextMenu();
            menu.Items.Add(Item("Open Capture Manager", () => _window.ShowFromTray(), bold: true));
            menu.Items.Add(Item("Open web viewer", () => AppInfo.OpenInBrowser(_focusBridge.Url)));
            // Invite entries exist only when the service exists; they are shown only while it is available.
            AutomationProperties.SetAutomationId(_inviteItem, "TrayInvite");
            AutomationProperties.SetAutomationId(_sharedItem, "TrayShared");
            AutomationProperties.SetAutomationId(_stopSharingItem, "TrayStopSharing");
            menu.Items.Add(_inviteItem);
            menu.Items.Add(_sharedItem);
            menu.Items.Add(_stopSharingItem);
            menu.Items.Add(_inviteSeparator);
            menu.Items.Add(new Separator());
            menu.Items.Add(_pauseItem);
            menu.Items.Add(_profilesMenu);
            menu.Items.Add(new Separator());
            menu.Items.Add(Item("About", () => _window.ShowAbout()));
            menu.Items.Add(Item("Exit", _exit));
            menu.Opened += (_, _) => RebuildProfiles();
            return menu;
        }

        private void ShowPauseState()
        {
            _pauseItem.Header = _window.IsPaused ? "Resume sharing" : "Pause sharing";
            ShowTooltip();
        }

        private void ShowInviteState()
        {
            var invite = _window.Invite;
            var available = invite?.IsAvailable == true;
            var running = available && invite.IsRunning;
            _inviteItem.Visibility = available ? Visibility.Visible : Visibility.Collapsed;
            _inviteSeparator.Visibility = available ? Visibility.Visible : Visibility.Collapsed;
            _sharedItem.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
            _stopSharingItem.Visibility = running ? Visibility.Visible : Visibility.Collapsed;
            if (running) _sharedItem.Header = invite.StatusLine();
            ShowTooltip();
        }

        private void ShowTooltip()
        {
            var invite = _window.Invite;
            var text = _window.IsPaused ? $"{AppInfo.Name} (paused)" : AppInfo.Name;
            if (invite?.IsAvailable == true && invite.IsRunning) text += $"{Environment.NewLine}{invite.StatusLine()}";
            _icon.ToolTipText = text;
        }

        private void RebuildProfiles()
        {
            _profilesMenu.Items.Clear();
            var profiles = _profiles.Profiles;
            _profilesMenu.IsEnabled = profiles.Count > 0;
            foreach (var profile in profiles)
            {
                var item = Item(profile.Name, () => _window.ApplyProfile(profile.Id));
                item.IsCheckable = true;
                item.IsChecked = _profiles.Active?.Id == profile.Id;
                _profilesMenu.Items.Add(item);
            }
        }

        private static MenuItem Item(string header, Action onClick, bool bold = false)
        {
            var item = new MenuItem { Header = header, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal };
            item.Click += (_, _) => onClick();
            return item;
        }

        public void Dispose()
        {
            if (_window.Invite != null) _window.Invite.Updated -= ShowInviteState;
            _icon.Dispose();
        }
    }
}
