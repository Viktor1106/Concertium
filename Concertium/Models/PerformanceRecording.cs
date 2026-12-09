using Concertium.Data;
using System.ComponentModel.DataAnnotations;

namespace Concertium.Models
{
    public class PerformanceRecording
    {
        public int Id { get; set; }

        [Required]
        [StringLength(200)]
        public string Title { get; set; } = string.Empty;

        [StringLength(1500)]
        public string? Description { get; set; }

        [Required]
        public RecordingMediaType MediaType { get; set; }

        [Required]
        [StringLength(500)]
        public string FilePath { get; set; } = string.Empty;

        [Required]
        [StringLength(255)]
        public string OriginalFileName { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string ContentType { get; set; } = string.Empty;

        public long FileSizeBytes { get; set; }

        public DateTime UploadedAtUtc { get; set; } = DateTime.UtcNow;

        public int PerformanceId { get; set; }
        public Performance? Performance { get; set; }

        public string? UploadedByUserId { get; set; }
        public ApplicationUser? UploadedByUser { get; set; }

        public ModerationStatus ModerationStatus { get; set; } = ModerationStatus.Pending;
        public bool IsOfficial { get; set; }
    }
}