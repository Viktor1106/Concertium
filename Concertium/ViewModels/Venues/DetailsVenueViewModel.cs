using Concertium.Models;
using Concertium.ViewModels.Performances;
using System.ComponentModel.DataAnnotations;

namespace Concertium.ViewModels.Venues
{
    public class DetailsVenueViewModel
    {
        public int Id { get; set; }

        [Display(Name = "Venue Name")]
        public string Name { get; set; } = string.Empty;

        [Display(Name = "City")]
        public string City { get; set; } = string.Empty;

        [Display(Name = "Address")]
        public string Address { get; set; } = string.Empty;

        [Display(Name = "Description")]
        public string? Description { get; set; }

        [Display(Name = "Latitude")]
        public double Latitude { get; set; }

        [Display(Name = "Longitude")]
        public double Longitude { get; set; }

        [Display(Name = "Moderation Status")]
        public ModerationStatus? ModerationStatus { get; set; }

        public bool IsMod { get; set; }
        public List<RelatedPerformanceViewModel> Performances { get; set; } = new();
    }
}