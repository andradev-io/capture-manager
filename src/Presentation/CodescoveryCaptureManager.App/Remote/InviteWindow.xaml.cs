using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using CodescoveryCaptureManager.App.Helpers;
using CodescoveryCaptureManager.Domain.Remote;

namespace CodescoveryCaptureManager.App.Remote
{
    /// <summary>The Invite panel: link, copy, time left, viewers, Stop sharing. Non-modal; follows <see cref="InviteController"/>.</summary>
    public partial class InviteWindow : Window
    {
        private static readonly TimeSpan CopiedFeedback = TimeSpan.FromSeconds(1.5);

        private readonly InviteController _controller;
        private readonly DispatcherTimer _clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private IReadOnlyList<ViewerRow> _rows = Array.Empty<ViewerRow>();

        internal InviteWindow(InviteController controller)
        {
            InitializeComponent();
            _controller = controller;
            _clock.Tick += (_, _) => ShowTimeLeft();
            _controller.Updated += Refresh;
            Closed += (_, _) =>
            {
                _clock.Stop();
                _controller.Updated -= Refresh;
            };
            Refresh();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            DarkTitleBar.Apply(this);
        }

        private void Refresh()
        {
            var state = _controller.State;
            var live = state is RemoteShareState.Live or RemoteShareState.Reconnecting or RemoteShareState.Stopping;
            StartingPanel.Visibility = VisibleWhen(state == RemoteShareState.Starting);
            LivePanel.Visibility = VisibleWhen(live);
            ErrorPanel.Visibility = VisibleWhen(state == RemoteShareState.Off);
            ErrorText.Text = _controller.StartError ?? "No link is live. Start one to invite people.";
            RetryButton.Content = _controller.StartError == null ? "Create a link" : "Try again";

            NoticePanel.Visibility = VisibleWhen(_controller.Notice != null);
            NoticeText.Text = _controller.Notice ?? string.Empty;

            var info = _controller.Info;
            if (info != null && LinkBox.Text != info.Link.AbsoluteUri) LinkBox.Text = info.Link.AbsoluteUri;
            ReconnectingText.Visibility = VisibleWhen(state == RemoteShareState.Reconnecting);
            StopButton.IsEnabled = state != RemoteShareState.Stopping;

            var rows = _controller.Rows();
            if (!_rows.SequenceEqual(rows))
            {
                _rows = rows;
                ViewerList.ItemsSource = rows;
            }
            NoViewersText.Visibility = VisibleWhen(rows.Count == 0);
            ViewerCountText.Text = info == null ? string.Empty : $"{_controller.WatchingCount} watching, limit {info.MaxViewers}";

            ShowTimeLeft();
            if (live) _clock.Start();
            else _clock.Stop();
        }

        private void ShowTimeLeft()
        {
            var info = _controller.Info;
            TimeLeftText.Text = info == null ? string.Empty : InviteController.FormatTimeLeft(info.ExpiresAt);
        }

        private static Visibility VisibleWhen(bool condition) => condition ? Visibility.Visible : Visibility.Collapsed;

        private async void Copy_OnClick(object sender, RoutedEventArgs e)
        {
            var link = _controller.Info?.Link.AbsoluteUri;
            if (link == null) return;

            try
            {
                Clipboard.SetText(link);
                CopyButton.Content = "Copied";
            }
            catch (System.Runtime.InteropServices.COMException)
            {
                CopyButton.Content = "Could not copy";
            }
            await Task.Delay(CopiedFeedback);
            CopyButton.Content = "Copy";
        }

        private async void Retry_OnClick(object sender, RoutedEventArgs e) => await _controller.StartAsync();

        private async void Stop_OnClick(object sender, RoutedEventArgs e) => await _controller.StopAsync();

        private void DismissNotice_OnClick(object sender, RoutedEventArgs e) => _controller.DismissNotice();

        private void Allow_OnClick(object sender, RoutedEventArgs e)
        {
            if (((FrameworkElement)sender).DataContext is ViewerRow row) _controller.Allow(row.Id);
        }

        private void Deny_OnClick(object sender, RoutedEventArgs e)
        {
            if (((FrameworkElement)sender).DataContext is ViewerRow row) _controller.Deny(row.Id);
        }

        private void Remove_OnClick(object sender, RoutedEventArgs e)
        {
            if (((FrameworkElement)sender).DataContext is ViewerRow row) _controller.Remove(row.Id);
        }
    }
}
