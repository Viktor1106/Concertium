using System.ComponentModel.DataAnnotations;
using Concertium.Models;

namespace Concertium.ViewModels.Venues
{
    public class EditVenueViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Please enter the venue name.")]
        [StringLength(150, MinimumLength = 2)]
        [Display(Name = "Venue Name")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter the city.")]
        [StringLength(100, MinimumLength = 2)]
        [Display(Name = "City")]
        public string City { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter the street address.")]
        [StringLength(250, MinimumLength = 3)]
        [Display(Name = "Address")]
        public string Address { get; set; } = string.Empty;

        [StringLength(2000)]
        [Display(Name = "Description")]
        public string? Description { get; set; }

        [Required(ErrorMessage = "Please select or enter a latitude.")]
        [Range(-90.0, 90.0, ErrorMessage = "Latitude must be between -90 and 90.")]
        [Display(Name = "Latitude")]
        public double Latitude { get; set; }

        [Required(ErrorMessage = "Please select or enter a longitude.")]
        [Range(-180.0, 180.0, ErrorMessage = "Longitude must be between -180 and 180.")]
        [Display(Name = "Longitude")]
        public double Longitude { get; set; }

        [Display(Name = "Moderation Status")]
        public ModerationStatus ModerationStatus { get; set; }

        public bool IsMod { get; set; }
        public int? OriginalVenueId { get; set; }
        public string? OriginalVenueName { get; set; }
        public bool IsEditSuggestion => OriginalVenueId.HasValue;
    }
}