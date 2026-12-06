using System.ComponentModel.DataAnnotations;

namespace Concertium.Models
{
    public class Performance
    {
        public int Id { get; set; }

        [Required]
        [StringLength(200)]
        public string Title { get; set; } = string.Empty;

        [StringLength(3000)]
        public string? Description { get; set; }

        [Required]
        public PerformanceFormat Format { get; set; } = PerformanceFormat.InPerson;

        [Required]
        public DateTime StartTimeUtc { get; set; }

        public DateTime? EndTimeUtc { get; set; }

        public int? VenueId { get; set; }
        public Venue? Venue { get; set; }

        [Url]
        [StringLength(500)]
        public string? StreamUrl { get; set; }

        public ModerationStatus? ModerationStatus { get; set; } = Models.ModerationStatus.Pending;

        public int? OriginalPerformanceId { get; set; }
        public Performance? OriginalPerformance { get; set; }

        public ICollection<Performance> SuggestedEdits { get; set; } = new List<Performance>();

        public ICollection<Artist> Artists { get; set; } = new List<Artist>();
        public ICollection<PerformanceRecording> Recordings { get; set; } = new List<PerformanceRecording>();
    }
}