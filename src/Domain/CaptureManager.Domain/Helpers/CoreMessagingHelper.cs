using System.Runtime.InteropServices;
using Windows.System;
using CaptureManager.Domain.Enums;
using CaptureManager.Domain.Interop;
using CaptureManager.Domain.Structs;

namespace CaptureManager.Domain.Helpers
{
    public static class CoreMessagingHelper
    {
        public static DispatcherQueueController CreateDispatcherQueueControllerForCurrentThread()
        {
            var options = new DispatcherQueueOptions
            {
                DwSize = Marshal.SizeOf<DispatcherQueueOptions>(),
                ThreadType = DispatcherqueueThreadType.DqtypeThreadCurrent,
                ApartmentType = DispatcherqueueThreadApartmentType.DqtatComNone
            };

            var hr = NativeMethods.CreateDispatcherQueueController(options, out var controllerPointer);
            if (hr != 0) return null;

            return WinRtInteropHelper.FromPointer<DispatcherQueueController>(controllerPointer);
        }
    }
}
