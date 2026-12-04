using System;
using CodescoveryCaptureManager.Domain.Services;
using Xunit;

namespace CodescoveryCaptureManager.Domain.Tests.Services
{
    public sealed class RequestLimiterTests
    {
        private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

        [Fact]
        public void TryEnter_FirstRequest_PassesEvenAtTimeZero()
        {
            var limiter = new RequestLimiter(Interval);

            Assert.True(limiter.TryEnter(0));
        }

        [Fact]
        public void TryEnter_SecondRequestInsideTheInterval_IsRefused()
        {
            var limiter = new RequestLimiter(Interval);
            limiter.TryEnter(0);

            Assert.False(limiter.TryEnter(Interval.Ticks - 1));
        }

        [Fact]
        public void TryEnter_RequestAfterTheInterval_PassesAndStartsANewInterval()
        {
            var limiter = new RequestLimiter(Interval);
            limiter.TryEnter(0);

            Assert.True(limiter.TryEnter(Interval.Ticks));
            Assert.False(limiter.TryEnter(Interval.Ticks + 1));
        }
    }
}
