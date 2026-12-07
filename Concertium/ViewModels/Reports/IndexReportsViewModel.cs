using Concertium.Models;

namespace Concertium.ViewModels.Reports
{
    public class ReportListItemViewModel
    {
        public int Id { get; set; }
        public ReportTargetType TargetType { get; set; }
        public string TargetTitle { get; set; } = string.Empty;
        public bool TargetStillExists { get; set; }
        public string? TargetController { get; set; }
        public string? TargetAction { get; set; }
        public int? TargetRouteId { get; set; }

        public ReportReason Reason { get; set; }
        public string Description { get; set; } = string.Empty;
        public ReportStatus Status { get; set; }
        public DateTime CreatedAtUtc { get; set; }
        public string ReporterUserName { get; set; } = "Community Member";

        public string? ModeratorNote { get; set; }
        public DateTime? ResolvedAtUtc { get; set; }
        public string? ResolvedByUserName { get; set; }
    }

    public class IndexReportsViewModel
    {
        public IEnumerable<ReportListItemViewModel> Reports { get; set; } = new List<ReportListItemViewModel>();
        public ReportStatus? StatusFilter { get; set; }
        public ReportTargetType? TargetTypeFilter { get; set; }
    }
}