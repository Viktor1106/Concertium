using Concertium.Data;
using System.ComponentModel.DataAnnotations;

namespace Concertium.Models
{
    public class Report
    {
        public int Id { get; set; }

        [Required]
        public ReportTargetType TargetType { get; set; }

        [Required]
        [StringLength(250)]
        public string TargetSnapshotTitle { get; set; } = string.Empty;

        public int? PerformanceId { get; set; }
        public Performance? Performance { get; set; }

        public int? ArtistId { get; set; }
        public Artist? Artist { get; set; }

        public int? VenueId { get; set; }
        public Venue? Venue { get; set; }

        public int? RecordingId { get; set; }
        public PerformanceRecording? Recording { get; set; }

        [Required]
        public ReportReason Reason { get; set; }

        [Required]
        [StringLength(1500)]
        public string Description { get; set; } = string.Empty;

        public ReportStatus Status { get; set; } = ReportStatus.Open;

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public string? ReporterUserId { get; set; }
        public ApplicationUser? ReporterUser { get; set; }

        [StringLength(1000)]
        public string? ModeratorNote { get; set; }

        public DateTime? ResolvedAtUtc { get; set; }

        public string? ResolvedByUserId { get; set; }
        public ApplicationUser? ResolvedByUser { get; set; }
    }
}