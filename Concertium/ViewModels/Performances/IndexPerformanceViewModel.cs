using Concertium.Models;

namespace Concertium.ViewModels.Performances
{
    public class PerformanceListItemViewModel
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public PerformanceFormat Format { get; set; }
        public DateTime StartTimeUtc { get; set; }
        public DateTime? EndTimeUtc { get; set; }
        public PerformanceStatus Status { get; set; }

        public int? VenueId { get; set; }
        public string? VenueName { get; set; }
        public string? VenueCity { get; set; }
        public string? StreamUrl { get; set; }

        public List<ArtistLinkViewModel> Artists { get; set; } = new();
        public int RecordingsCount { get; set; }

        public ModerationStatus? ModerationStatus { get; set; }
        public int? OriginalPerformanceId { get; set; }
        public string? OriginalPerformanceTitle { get; set; }
    }

    public class IndexPerformanceViewModel
    {
        public IEnumerable<PerformanceListItemViewModel> Performances { get; set; } = new List<PerformanceListItemViewModel>();
        public PerformanceStatus? StatusFilter { get; set; }
        public PerformanceFormat? FormatFilter { get; set; }
        public string? TimeFilter { get; set; }
        public bool HasRecordings { get; set; }
        public string? SearchQuery { get; set; }
        public bool IsMod { get; set; }
    }
}