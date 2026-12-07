using System.ComponentModel.DataAnnotations;

namespace Concertium.Models
{
    public enum ReportTargetType
    {
        Performance = 0,
        Artist = 1,
        Venue = 2,
        Recording = 3
    }

    public enum ReportReason
    {
        [Display(Name = "Inaccurate or outdated information")]
        InaccurateInfo = 0,

        [Display(Name = "Broken or wrong stream link")]
        BrokenStreamLink = 1,

        [Display(Name = "Duplicate entry")]
        DuplicateEntry = 2,

        [Display(Name = "Inappropriate or unauthorized content")]
        InappropriateContent = 3,

        [Display(Name = "Other")]
        Other = 4
    }

    public enum ReportStatus
    {
        Open = 0,
        Resolved = 1,
        Dismissed = 2
    }
}