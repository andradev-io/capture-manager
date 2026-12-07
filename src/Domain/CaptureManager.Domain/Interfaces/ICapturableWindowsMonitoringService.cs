using System;
using System.Threading.Tasks;
using CaptureManager.Domain.Structs;

namespace CaptureManager.Domain.Interfaces
{
    public interface ICapturableWindowsMonitoringService:IDisposable
    {
        Task<bool> StartMonitoring();
        bool IsMonitoring();
        void StopMonitoring();
        void AddMonitoringWindow(CapturableWindow capturableWindow);
        void RemoveMonitoringWindow(IntPtr processInteropHandle);
        /// <summary>Stops monitoring a window and raises <see cref="MonitoredWindowClosed"/> so it stops being shown.</summary>
        void ReleaseMonitoringWindow(IntPtr processInteropHandle);
        bool IsMonitored(IntPtr processInteropHandle);
        bool HasMonitoredWindows();
        System.Collections.Generic.IReadOnlyList<CapturableWindow> GetMonitoredWindows();
        /// <summary>True while a window of another app, not monitored, has focus.</summary>
        bool IsBlurred { get; }
        /// <summary>Raises <see cref="MonitoredWindowFocused"/> only if a monitored window is the foreground window.</summary>
        void SyncWithForegroundWindow();
        CapturableWindow GetCapturableWindow(IntPtr processInteropHandle);
        
        delegate void MonitoredWindowFocus(CapturableWindow activeCapturableWindow);
        event MonitoredWindowFocus MonitoredWindowFocused;

        delegate void MonitoredWindowsBlur();
        /// <summary>Raised once when focus moves to a window outside the app that is not monitored.</summary>
        event MonitoredWindowsBlur MonitoredWindowsBlurred;

        /// <summary>
        /// Raised with a window of another app that is (or just became) the foreground window, before deciding whether
        /// it is monitored. Handlers may add or release monitored windows.
        /// </summary>
        event Action<IntPtr> ForegroundWindowChanging;

        delegate void MonitoredWindowClosure(CapturableWindow closedCapturableWindow);
        event MonitoredWindowClosure MonitoredWindowClosed;
    }
}