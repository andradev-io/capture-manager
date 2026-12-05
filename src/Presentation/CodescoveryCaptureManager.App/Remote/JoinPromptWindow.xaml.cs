using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace CodescoveryCaptureManager.App.Remote
{
    /// <summary>
    /// Non-modal "someone wants to watch" prompt, bottom right of the screen. It is a tool window that cannot be
    /// activated, so it never takes focus from the window being presented and never blocks the UI thread.
    /// Several requests are listed one under the other. The keyboard route is the Invite window (same Allow / Deny).
    /// </summary>
    public partial class JoinPromptWindow : Window
    {
        private const int GwlExStyle = -20;
        private const int WsExNoActivate = 0x08000000;
        private const int WsExToolWindow = 0x00000080;
        private const double ScreenMargin = 16;

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int value);

        private readonly InviteController _controller;
        private IReadOnlyList<ViewerRow> _rows = Array.Empty<ViewerRow>();

        internal JoinPromptWindow(InviteController controller)
        {
            InitializeComponent();
            _controller = controller;
            SizeChanged += (_, _) => PlaceBottomRight();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            var handle = new WindowInteropHelper(this).Handle;
            SetWindowLong(handle, GwlExStyle, GetWindowLong(handle, GwlExStyle) | WsExNoActivate | WsExToolWindow);
        }

        internal void Show(IReadOnlyList<ViewerRow> rows)
        {
            if (!_rows.SequenceEqual(rows))
            {
                _rows = rows;
                Requests.ItemsSource = rows;
                Heading.Text = rows.Count == 1 ? "Someone wants to watch" : $"{rows.Count} people want to watch";
            }
            if (!IsVisible) Show();
            PlaceBottomRight();
        }

        private void PlaceBottomRight()
        {
            var area = SystemParameters.WorkArea;
            Left = area.Right - Width - ScreenMargin;
            Top = area.Bottom - ActualHeight - ScreenMargin;
        }

        private void Allow_OnClick(object sender, RoutedEventArgs e)
        {
            if (((FrameworkElement)sender).DataContext is ViewerRow row) _controller.Allow(row.Id);
        }

        private void Deny_OnClick(object sender, RoutedEventArgs e)
        {
            if (((FrameworkElement)sender).DataContext is ViewerRow row) _controller.Deny(row.Id);
        }
    }
}
