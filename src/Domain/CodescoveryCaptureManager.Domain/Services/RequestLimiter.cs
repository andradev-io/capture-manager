using System;
using System.Threading;

namespace CodescoveryCaptureManager.Domain.Services
{
    /// <summary>Lets a request through at most once per interval. Safe to call from several threads.</summary>
    internal sealed class RequestLimiter
    {
        private readonly long _intervalTicks;
        private long _lastTicks;

        public RequestLimiter(TimeSpan interval)
        {
            _intervalTicks = interval.Ticks;
            _lastTicks = -_intervalTicks;
        }

        /// <param name="nowTicks">Time on a clock that never goes back, in <see cref="TimeSpan"/> ticks.</param>
        public bool TryEnter(long nowTicks)
        {
            var last = Interlocked.Read(ref _lastTicks);
            if (nowTicks - last < _intervalTicks) return false;
            return Interlocked.CompareExchange(ref _lastTicks, nowTicks, last) == last;
        }
    }
}
