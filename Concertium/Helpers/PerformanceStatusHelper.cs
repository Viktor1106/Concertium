using Concertium.Models;

namespace Concertium.Helpers
{
    public static class PerformanceStatusHelper
    {
        public const int DefaultDurationHours = 3;

        public static PerformanceStatus GetStatus(DateTime startTimeUtc, DateTime? endTimeUtc, DateTime? utcNow = null)
        {
            var now = utcNow ?? DateTime.UtcNow;

            if (now < startTimeUtc)
            {
                return PerformanceStatus.Upcoming;
            }

            var effectiveEnd = endTimeUtc ?? startTimeUtc.AddHours(DefaultDurationHours);
            return now <= effectiveEnd
                ? PerformanceStatus.Live
                : PerformanceStatus.Completed;
        }
    }
}