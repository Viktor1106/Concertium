using System.ComponentModel.DataAnnotations;
using Concertium.Models;

namespace Concertium.ViewModels.Recordings
{
    public class UploadRecordingViewModel
    {
        public int PerformanceId { get; set; }
        public string PerformanceTitle { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter a title for this recording.")]
        [StringLength(200, MinimumLength = 2)]
        [Display(Name = "Recording Title")]
        public string Title { get; set; } = string.Empty;

        [StringLength(1500)]
        [Display(Name = "Notes / Setlist Info (optional)")]
        public string? Description { get; set; }

        [Required(ErrorMessage = "Please select a video or audio file.")]
        [Display(Name = "Media File (MP4, WebM, MOV, MP3, WAV, OGG, M4A, FLAC — max 500 MB)")]
        public IFormFile? MediaFile { get; set; }

        [Display(Name = "Moderation Status")]
        public ModerationStatus ModerationStatus { get; set; } = ModerationStatus.Approved;

        public bool IsMod { get; set; }
        public bool CanPublishDirectly { get; set; }
        public bool IsOfficial { get; set; }
    }
}