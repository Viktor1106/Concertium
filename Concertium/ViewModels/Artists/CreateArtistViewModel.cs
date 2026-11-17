using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace Concertium.ViewModels.Artists
{
    public class CreateArtistViewModel
    {
        [Required(ErrorMessage = "Enter Artist/Band name")]
        [StringLength(100, MinimumLength = 2)]
        [Display(Name = "Artist/Band name")]
        public string Name { get; set; } = string.Empty;

        [StringLength(2000)]
        [Display(Name = "Biography")]
        public string? Bio { get; set; }

        // Nullable: an artist can be added without a linked user account yet
        [Display(Name = "Link it to user (optional)")]
        public string? UserId { get; set; }

        // Populated in the controller for the dropdown list
        public IEnumerable<SelectListItem>? AvailableUsers { get; set; }
    }
}
