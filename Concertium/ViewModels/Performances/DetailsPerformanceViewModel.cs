using Concertium.Models;
using Concertium.ViewModels.Recordings;
using System.ComponentModel.DataAnnotations;

namespace Concertium.ViewModels.Performances
{
    public class DetailsPerformanceViewModel
    {
        public int Id { get; set; }

        [Display(Name = "Performance Title")]
        public string Title { get; set; } = string.Empty;

        [Display(Name = "Description")]
        public string? Description { get; set; }

        [Display(Name = "Format")]
        public PerformanceFormat Format { get; set; }

        [Display(Name = "Start Time (UTC)")]
        public DateTime StartTimeUtc { get; set; }

        [Display(Name = "End Time (UTC)")]
        public DateTime? EndTimeUtc { get; set; }

        public PerformanceStatus Status { get; set; }

        public int? VenueId { get; set; }

        [Display(Name = "Venue")]
        public string? VenueName { get; set; }

        public string? VenueCity { get; set; }
        public string? VenueAddress { get; set; }

        [Display(Name = "Stream Link")]
        public string? StreamUrl { get; set; }

        [Display(Name = "Lineup")]
        public List<ArtistLinkViewModel> Artists { get; set; } = new();

        [Display(Name = "Moderation Status")]
        public ModerationStatus? ModerationStatus { get; set; }

        public bool IsMod { get; set; }
        public bool CanEditDirectly { get; set; }
        public bool CanUploadRecording { get; set; }
        public List<RecordingItemViewModel> Recordings { get; set; } = new();
    }
}