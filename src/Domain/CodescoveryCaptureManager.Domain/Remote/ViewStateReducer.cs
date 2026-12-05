using System;

namespace CodescoveryCaptureManager.Domain.Remote
{
    /// <summary>
    /// What remote viewers are told: show the picture while a picked window is focused, while the app window still
    /// shows a captured picture (keep-last / fixed-window fallbacks) or frames are still being encoded; never while paused.
    /// </summary>
    internal static class ViewStateReducer
    {
        public static readonly TimeSpan FrameRecency = TimeSpan.FromMilliseconds(700);

        /// <param name="sinceLastFrame">Time since the last encoded frame; null when none was encoded yet.</param>
        /// <param name="showingPicture">
        /// The app window shows a captured picture (capture running, e.g. "keep the last window" or "always show one
        /// window" while nothing picked is focused). A still window produces no new frames: that must not blank viewers.
        /// </param>
        public static RemoteViewState Reduce(SharedViewState state, TimeSpan? sinceLastFrame, bool showingPicture = false)
        {
            var view = state ?? SharedViewState.Blurred;
            var framesArriving = sinceLastFrame.HasValue && sinceLastFrame.Value < FrameRecency;
            return new RemoteViewState(!view.Paused && (view.Focused || framesArriving || showingPicture), view.Paused);
        }
    }
}
