using Concertium.ViewModels.Performances;
using Concertium.ViewModels.Recordings;

namespace Concertium.ViewModels.Home
{
    public class HomeIndexViewModel
    {
        public List<PerformanceListItemViewModel> LivePerformances { get; set; } = new();
        public List<PerformanceListItemViewModel> UpcomingPerformances { get; set; } = new();
        public List<RecordingItemViewModel> RecentRecordings { get; set; } = new();

        public int ApprovedPerformancesCount { get; set; }
        public int ApprovedArtistsCount { get; set; }
        public int ApprovedVenuesCount { get; set; }
        public int ApprovedRecordingsCount { get; set; }
    }
}