using System.ComponentModel.DataAnnotations;
using Concertium.Models;

namespace Concertium.ViewModels.Reports
{
    public class CreateReportViewModel
    {
        public ReportTargetType TargetType { get; set; }
        public int TargetId { get; set; }
        public string TargetTitle { get; set; } = string.Empty;
        public string? ReturnUrl { get; set; }

        [Required]
        [Display(Name = "Reason")]
        public ReportReason Reason { get; set; }

        [Required(ErrorMessage = "Please describe what is inaccurate or problematic.")]
        [StringLength(1500, MinimumLength = 10, ErrorMessage = "Please provide at least 10 characters of detail.")]
        [Display(Name = "Details")]
        public string Description { get; set; } = string.Empty;
    }
}