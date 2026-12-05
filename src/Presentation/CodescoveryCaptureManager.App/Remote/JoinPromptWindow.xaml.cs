using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace CodescoveryCaptureManager.App.Remote
{
    /// <summary>
    /// Non-modal "someone wants to watch" prompt in the bottom right corner of a screen. It is a tool window that cannot be
    /// activated, so it never takes focus from the window being presented and never blocks the UI thread.
    /// Several requests are listed one under the other, updated in place. The keyboard route is the Invite window (same Allow / Deny).
    /// With more than one monitor it opens on a monitor other than the one showing the app window (which is being shared).
    /// </summary>
    public partial class JoinPromptWindow : Window
    {
        private const int GwlExStyle = -20;
        private const int WsExNoActivate = 0x08000000;
        private const int WsExToolWindow = 0x00000080;
        private const int ScreenMargin = 16;
        private const uint SwpNoSize = 0x0001;
        private const uint SwpNoActivate = 0x0010;
        private const uint MonitorDefaultToNearest = 2;
        private static readonly IntPtr HwndTopmost = new(-1);

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo { public int Size; public Rect Monitor; public Rect Work; public uint Flags; }

        private delegate bool MonitorEnumProc(IntPtr monitor, IntPtr dc, ref Rect rect, IntPtr data);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        private static extern int GetWindowLong(IntPtr hwnd, int index);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
        private static extern int SetWindowLong(IntPtr hwnd, int index, int value);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

        [DllImport("user32.dll")]
        private static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorEnumProc callback, IntPtr data);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

        private readonly InviteController _controller;
        private readonly Func<IntPtr> _anchorWindow;
        private readonly ObservableCollection<ViewerItem> _items = new();

        internal JoinPromptWindow(InviteController controller, Func<IntPtr> anchorWindow)
        {
            InitializeComponent();
            _controller = controller;
            _anchorWindow = anchorWindow;
            Requests.ItemsSource = _items;
            SizeChanged += (_, _) => Place();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            var handle = new WindowInteropHelper(this).Handle;
            SetWindowLong(handle, GwlExStyle, GetWindowLong(handle, GwlExStyle) | WsExNoActivate | WsExToolWindow);
        }

        internal void Show(IReadOnlyList<ViewerRow> rows)
        {
            ViewerItem.Sync(_items, rows);
            Heading.Text = rows.Count == 1 ? "Someone wants to watch" : $"{rows.Count} people want to watch";
            if (!IsVisible) Show();
            Place();
        }

        // Physical pixels (SetWindowPos), so a monitor with another scale factor than this window's still gets the right corner.
        private void Place()
        {
            var handle = new WindowInteropHelper(this).Handle;
            if (handle == IntPtr.Zero || !GetWindowRect(handle, out var window)) return;

            var work = ChooseWorkArea();
            var x = work.Right - (window.Right - window.Left) - ScreenMargin;
            var y = work.Bottom - (window.Bottom - window.Top) - ScreenMargin;
            SetWindowPos(handle, HwndTopmost, x, y, 0, 0, SwpNoSize | SwpNoActivate);
        }

        private Rect ChooseWorkArea()
        {
            var monitors = new List<(IntPtr Handle, MonitorInfo Info)>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr monitor, IntPtr dc, ref Rect rect, IntPtr data) =>
            {
                var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
                if (GetMonitorInfo(monitor, ref info)) monitors.Add((monitor, info));
                return true;
            }, IntPtr.Zero);

            if (monitors.Count == 0)
            {
                var area = SystemParameters.WorkArea;
                return new Rect { Left = (int)area.Left, Top = (int)area.Top, Right = (int)area.Right, Bottom = (int)area.Bottom };
            }

            var anchor = _anchorWindow?.Invoke() ?? IntPtr.Zero;
            var anchorMonitor = anchor == IntPtr.Zero ? IntPtr.Zero : MonitorFromWindow(anchor, MonitorDefaultToNearest);
            var other = monitors.Where(monitor => monitor.Handle != anchorMonitor).OrderByDescending(monitor => (monitor.Info.Flags & 1) != 0).Cast<(IntPtr Handle, MonitorInfo Info)?>().FirstOrDefault();
            if (other != null) return other.Value.Info.Work;

            return monitors.OrderByDescending(monitor => (monitor.Info.Flags & 1) != 0).First().Info.Work;
        }

        private void Allow_OnClick(object sender, RoutedEventArgs e)
        {
            if (((FrameworkElement)sender).DataContext is ViewerItem row) _controller.Allow(row.Id);
        }

        private void Deny_OnClick(object sender, RoutedEventArgs e)
        {
            if (((FrameworkElement)sender).DataContext is ViewerItem row) _controller.Deny(row.Id);
        }
    }
}
