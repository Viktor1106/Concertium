using System.ComponentModel.DataAnnotations;
using Concertium.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Concertium.ViewModels.Artists
{
    public class EditArtistViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Please enter the artist or band name.")]
        [StringLength(100, MinimumLength = 2)]
        [Display(Name = "Artist / Band Name")]
        public string Name { get; set; } = string.Empty;

        [StringLength(2000)]
        [Display(Name = "Description / Bio")]
        public string? Bio { get; set; }

        [Display(Name = "Linked User")]
        public string? UserId { get; set; }

        public IEnumerable<SelectListItem>? AvailableUsers { get; set; }

        [Display(Name = "Moderation Status")]
        public ModerationStatus ModerationStatus { get; set; }

        public bool IsMod { get; set; }
        public int? OriginalArtistId { get; set; }
        public string? OriginalArtistName { get; set; }
        public bool IsEditSuggestion => OriginalArtistId.HasValue;
    }
}