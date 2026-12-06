using Concertium.Models;
using Concertium.ViewModels.Performances;
using System.ComponentModel.DataAnnotations;

namespace Concertium.ViewModels.Artists
{
    public class DetailsArtistViewModel
    {
        public int Id { get; set; }

        [Display(Name = "Artist / Band Name")]
        public string Name { get; set; } = string.Empty;

        [Display(Name = "Description / Bio")]
        public string? Bio { get; set; }
        public bool IsArtistOwner { get; set; }

        [Display(Name = "Linked User")]
        public string? LinkedUserName { get; set; }

        [Display(Name = "Moderation Status")]
        public ModerationStatus? ModerationStatus { get; set; }

        public bool IsMod { get; set; }
        public List<RelatedPerformanceViewModel> Performances { get; set; } = new();
    }
}

