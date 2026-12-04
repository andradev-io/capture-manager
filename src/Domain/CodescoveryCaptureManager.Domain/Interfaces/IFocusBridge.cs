using System;
using CodescoveryCaptureManager.Domain.Structs;

namespace CodescoveryCaptureManager.Domain.Interfaces
{
    public interface IFocusBridge : IDisposable
    {
        /// <summary>False when the port was taken: no web viewer for this run.</summary>
        bool IsRunning { get; }

        /// <summary>Address of the web viewer page: the one actually being served, which is not always the usual port.</summary>
        string Url { get; }

        /// <summary>True when the usual port could not be opened and the page is served on another one.</summary>
        bool UsesAlternativePort { get; }

        /// <summary>Browser pages connected right now.</summary>
        int ViewerCount { get; }

        void Start();
        void Publish(CapturableWindow focusedWindow);
        void PublishBlurred();

        /// <summary>The user paused sharing: viewers must blank, even the ones set to keep the last picture.</summary>
        void PublishPaused();
    }
}
