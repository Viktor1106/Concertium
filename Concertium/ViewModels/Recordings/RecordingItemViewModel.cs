using Concertium.Models;

namespace Concertium.ViewModels.Recordings
{
    public class RecordingItemViewModel
    {
        public int Id { get; set; }
        public int PerformanceId { get; set; }
        public string PerformanceTitle { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public RecordingMediaType MediaType { get; set; }
        public string FilePath { get; set; } = string.Empty;
        public string OriginalFileName { get; set; } = string.Empty;
        public string ContentType { get; set; } = string.Empty;
        public string FileSizeFormatted { get; set; } = string.Empty;
        public DateTime UploadedAtUtc { get; set; }
        public string UploadedByUserName { get; set; } = "Unknown";
        public ModerationStatus ModerationStatus { get; set; }
        public bool CanModerate { get; set; }
        public bool CanDelete { get; set; }
        public bool IsOfficial { get; set; }
    }
}