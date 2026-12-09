using Concertium.Models;

namespace Concertium.ViewModels.Profile
{
    public class OwnedArtistSummaryViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public ModerationStatus? ModerationStatus { get; set; }
        public int PerformanceCount { get; set; }
    }

    public class ArtistClaimItemViewModel
    {
        public int Id { get; set; }
        public int ArtistId { get; set; }
        public string ArtistName { get; set; } = string.Empty;
        public string ClaimantUserName { get; set; } = string.Empty;
        public string VerificationNote { get; set; } = string.Empty;
        public ModerationStatus Status { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public string? ReviewerNote { get; set; }
    }

    public class UserPerformanceSummaryViewModel
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public DateTime StartTimeUtc { get; set; }
        public PerformanceFormat Format { get; set; }
        public PerformanceStatus Status { get; set; }
        public ModerationStatus? ModerationStatus { get; set; }
    }

    public class UserRecordingSummaryViewModel
    {
        public int Id { get; set; }
        public int PerformanceId { get; set; }
        public string PerformanceTitle { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public RecordingMediaType MediaType { get; set; }
        public DateTime UploadedAtUtc { get; set; }
        public ModerationStatus ModerationStatus { get; set; }
    }

    public class UserReportSummaryViewModel
    {
        public int Id { get; set; }
        public ReportTargetType TargetType { get; set; }
        public string TargetTitle { get; set; } = string.Empty;
        public ReportReason Reason { get; set; }
        public ReportStatus Status { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public string? ModeratorNote { get; set; }
    }

    public class ProfileDashboardViewModel
    {
        public string UserName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public IList<string> Roles { get; set; } = new List<string>();

        public List<OwnedArtistSummaryViewModel> OwnedArtists { get; set; } = new();
        public List<ArtistClaimItemViewModel> MyClaims { get; set; } = new();
        public List<UserPerformanceSummaryViewModel> ArtistPerformances { get; set; } = new();
        public List<UserRecordingSummaryViewModel> MyRecordings { get; set; } = new();
        public List<UserReportSummaryViewModel> MyReports { get; set; } = new();
    }
}