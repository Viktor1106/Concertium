using Concertium.Models;

namespace Concertium.ViewModels.Performances
{
    public class RelatedPerformanceViewModel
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
    }
}