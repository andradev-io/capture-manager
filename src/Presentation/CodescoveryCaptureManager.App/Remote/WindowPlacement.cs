using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace CodescoveryCaptureManager.App.Remote
{
    /// <summary>
    /// Keeps a window inside the work area of the monitor it is on (physical pixels, so every monitor's own scale factor is
    /// respected). A window opened near the bottom of the screen is moved up; its height is limited to the work area so a
    /// growing list scrolls instead of pushing the buttons off screen.
    /// </summary>
    internal static class WindowPlacement
    {
        private const uint MonitorDefaultToNearest = 2;
        private const uint SwpNoSize = 0x0001;
        private const uint SwpNoZOrder = 0x0004;
        private const uint SwpNoActivate = 0x0010;
        private const double HeightMarginDips = 8;

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MonitorInfo { public int Size; public Rect Monitor; public Rect Work; public uint Flags; }

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        [DllImport("user32.dll")]
        private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

        /// <summary>Limits the height to the work area, then moves the window inside it. Call after the window has a handle.</summary>
        public static void Clamp(Window window)
        {
            var handle = new WindowInteropHelper(window).Handle;
            if (handle == IntPtr.Zero) return;

            var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };
            if (!GetMonitorInfo(MonitorFromWindow(handle, MonitorDefaultToNearest), ref info)) return;

            var work = info.Work;
            var scale = VisualTreeHelper.GetDpi(window).DpiScaleY;
            var maxHeight = (work.Bottom - work.Top) / scale - HeightMarginDips;
            if (Math.Abs(window.MaxHeight - maxHeight) > 0.5) window.MaxHeight = maxHeight;

            if (!GetWindowRect(handle, out var rect)) return;
            var width = rect.Right - rect.Left;
            var height = rect.Bottom - rect.Top;
            var x = Math.Max(work.Left, Math.Min(rect.Left, work.Right - width));
            var y = Math.Max(work.Top, Math.Min(rect.Top, work.Bottom - height));
            if (x != rect.Left || y != rect.Top)
                SetWindowPos(handle, IntPtr.Zero, x, y, 0, 0, SwpNoSize | SwpNoZOrder | SwpNoActivate);
        }
    }
}
