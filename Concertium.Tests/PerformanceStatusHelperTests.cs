using Concertium.Helpers;
using Concertium.Models;

namespace Concertium.Tests
{
    public class PerformanceStatusHelperTests
    {
        [Fact]
        public void GetStatus_WhenNowIsBeforeStart_ReturnsUpcoming()
        {
            var now = new DateTime(2026, 12, 10, 18, 0, 0, DateTimeKind.Utc);
            var start = now.AddHours(2);

            var status = PerformanceStatusHelper.GetStatus(start, null, now);

            Assert.Equal(PerformanceStatus.Upcoming, status);
        }

        [Fact]
        public void GetStatus_WhenNowIsBetweenStartAndEnd_ReturnsLive()
        {
            var now = new DateTime(2026, 12, 10, 19, 30, 0, DateTimeKind.Utc);
            var start = now.AddHours(-1);
            var end = now.AddHours(1);

            var status = PerformanceStatusHelper.GetStatus(start, end, now);

            Assert.Equal(PerformanceStatus.Live, status);
        }

        [Fact]
        public void GetStatus_WhenEndIsNullAndWithinDefaultDuration_ReturnsLive()
        {
            var start = new DateTime(2026, 12, 10, 18, 0, 0, DateTimeKind.Utc);
            var now = start.AddHours(PerformanceStatusHelper.DefaultDurationHours - 1);

            var status = PerformanceStatusHelper.GetStatus(start, null, now);

            Assert.Equal(PerformanceStatus.Live, status);
        }

        [Fact]
        public void GetStatus_WhenNowIsAfterEnd_ReturnsCompleted()
        {
            var start = new DateTime(2026, 12, 10, 15, 0, 0, DateTimeKind.Utc);
            var end = new DateTime(2026, 12, 10, 17, 0, 0, DateTimeKind.Utc);
            var now = new DateTime(2026, 12, 10, 17, 1, 0, DateTimeKind.Utc);

            var status = PerformanceStatusHelper.GetStatus(start, end, now);

            Assert.Equal(PerformanceStatus.Completed, status);
        }
    }
}