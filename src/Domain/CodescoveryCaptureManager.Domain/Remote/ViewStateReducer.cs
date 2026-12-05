using System;

namespace CodescoveryCaptureManager.Domain.Remote
{
    /// <summary>
    /// What remote viewers are told: show the picture while a picked window is focused or frames are still being
    /// encoded (keep-last / fixed-window fallbacks keep sending), never while paused.
    /// </summary>
    internal static class ViewStateReducer
    {
        public static readonly TimeSpan FrameRecency = TimeSpan.FromMilliseconds(700);

        /// <param name="sinceLastFrame">Time since the last encoded frame; null when none was encoded yet.</param>
        public static RemoteViewState Reduce(SharedViewState state, TimeSpan? sinceLastFrame)
        {
            var view = state ?? SharedViewState.Blurred;
            var framesArriving = sinceLastFrame.HasValue && sinceLastFrame.Value < FrameRecency;
            return new RemoteViewState(!view.Paused && (view.Focused || framesArriving), view.Paused);
        }
    }
}
