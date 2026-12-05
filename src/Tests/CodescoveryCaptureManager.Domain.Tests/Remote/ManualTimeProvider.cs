using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;

namespace CodescoveryCaptureManager.Domain.Tests.Remote
{
    /// <summary>Time that moves only when the test calls <see cref="Advance"/>. Timers fire in due order, on the caller's thread.</summary>
    internal sealed class ManualTimeProvider : TimeProvider
    {
        private readonly object _gate = new object();
        private readonly List<ManualTimer> _timers = new List<ManualTimer>();
        private readonly DateTimeOffset _start = new DateTimeOffset(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);
        private TimeSpan _elapsed = TimeSpan.FromHours(1);

        public override DateTimeOffset GetUtcNow()
        {
            lock (_gate) return _start + _elapsed;
        }

        public override long GetTimestamp()
        {
            lock (_gate) return _elapsed.Ticks;
        }

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override ITimer CreateTimer(TimerCallback callback, object state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new ManualTimer(this, callback, state);
            timer.Change(dueTime, period);
            return timer;
        }

        public int ActiveTimers
        {
            get { lock (_gate) return _timers.Count(t => t.DueAt.HasValue); }
        }

        public void Advance(TimeSpan by)
        {
            TimeSpan target;
            lock (_gate) target = _elapsed + by;
            while (true)
            {
                ManualTimer next;
                lock (_gate)
                {
                    next = _timers.Where(t => t.DueAt.HasValue && t.DueAt.Value <= target).OrderBy(t => t.DueAt.Value).FirstOrDefault();
                    if (next == null)
                    {
                        _elapsed = target;
                        return;
                    }
                    _elapsed = next.DueAt.Value;
                    next.DueAt = next.Period > TimeSpan.Zero ? _elapsed + next.Period : null;
                }
                next.Fire();
            }
        }

        private void Schedule(ManualTimer timer, TimeSpan dueTime, TimeSpan period)
        {
            lock (_gate)
            {
                if (!_timers.Contains(timer)) _timers.Add(timer);
                timer.Period = period == Timeout.InfiniteTimeSpan ? TimeSpan.Zero : period;
                timer.DueAt = dueTime == Timeout.InfiniteTimeSpan ? null : _elapsed + (dueTime < TimeSpan.Zero ? TimeSpan.Zero : dueTime);
            }
        }

        private void Remove(ManualTimer timer)
        {
            lock (_gate) _timers.Remove(timer);
        }

        private sealed class ManualTimer : ITimer
        {
            private readonly ManualTimeProvider _owner;
            private readonly TimerCallback _callback;
            private readonly object _state;

            public ManualTimer(ManualTimeProvider owner, TimerCallback callback, object state)
            {
                _owner = owner;
                _callback = callback;
                _state = state;
            }

            public TimeSpan? DueAt { get; set; }
            public TimeSpan Period { get; set; }

            public void Fire() => _callback(_state);

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                _owner.Schedule(this, dueTime, period);
                return true;
            }

            public void Dispose() => _owner.Remove(this);

            public System.Threading.Tasks.ValueTask DisposeAsync()
            {
                Dispose();
                return default;
            }
        }
    }
}
