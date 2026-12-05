using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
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
        private readonly ObservableCollection<ViewerItem> _items = new();

        internal InviteWindow(InviteController controller)
        {
            InitializeComponent();
            _controller = controller;
            ViewerList.ItemsSource = _items;
            _clock.Tick += (_, _) => ShowTimeLeft();
            // Stay inside the work area of the monitor, also when the list grows or the window moves to another scale factor.
            ContentRendered += (_, _) => ClampLater();
            SizeChanged += (_, _) => ClampLater();
            DpiChanged += (_, _) => ClampLater();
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

        // After layout: the native window has its new size only once WPF finished resizing it.
        private void ClampLater() => Dispatcher.BeginInvoke(() => WindowPlacement.Clamp(this), DispatcherPriority.Background);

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
            var focusedId = FocusedRowId();
            ViewerItem.Sync(_items, rows);
            RestoreFocus(focusedId);
            NoViewersText.Visibility = VisibleWhen(rows.Count == 0);
            ViewerCountText.Text = info == null ? string.Empty : $"{_controller.WatchingCount} watching, limit {info.MaxViewers}";

            ShowTimeLeft();
            if (live) _clock.Start();
            else _clock.Stop();
        }

        // Rows are updated in place. If keyboard focus was on a row's button, keep it on that row's first usable button
        // (a status change swaps Allow / Deny for Remove); when the row is gone, focus moves to the list itself.
        private string FocusedRowId()
        {
            if (!ViewerList.IsKeyboardFocusWithin) return null;
            return (Keyboard.FocusedElement as FrameworkElement)?.DataContext is ViewerItem item ? item.Id : null;
        }

        private void RestoreFocus(string rowId)
        {
            if (rowId == null) return;
            Dispatcher.BeginInvoke(() =>
            {
                var item = _items.FirstOrDefault(candidate => candidate.Id == rowId);
                var container = item == null ? null : ViewerList.ItemContainerGenerator.ContainerFromItem(item) as DependencyObject;
                var button = container == null ? null : FindButtons(container).FirstOrDefault(candidate => candidate.IsVisible && candidate.IsEnabled);
                if (button != null) button.Focus();
                else ViewerList.Focus();
            }, DispatcherPriority.Loaded);
        }

        private static IEnumerable<Button> FindButtons(DependencyObject parent)
        {
            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is Button button) yield return button;
                foreach (var nested in FindButtons(child)) yield return nested;
            }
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
            if (((FrameworkElement)sender).DataContext is ViewerItem row) _controller.Allow(row.Id);
        }

        private void Deny_OnClick(object sender, RoutedEventArgs e)
        {
            if (((FrameworkElement)sender).DataContext is ViewerItem row) _controller.Deny(row.Id);
        }

        private void Remove_OnClick(object sender, RoutedEventArgs e)
        {
            if (((FrameworkElement)sender).DataContext is ViewerItem row) _controller.Remove(row.Id);
        }
    }
}
