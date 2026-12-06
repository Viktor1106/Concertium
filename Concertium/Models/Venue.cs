using System.ComponentModel.DataAnnotations;

namespace Concertium.Models
{
    public class Venue
    {
        public int Id { get; set; }

        [Required]
        [StringLength(150)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string City { get; set; } = string.Empty;

        [Required]
        [StringLength(250)]
        public string Address { get; set; } = string.Empty;

        [StringLength(2000)]
        public string? Description { get; set; }

        [Range(-90.0, 90.0)]
        public double Latitude { get; set; }

        [Range(-180.0, 180.0)]
        public double Longitude { get; set; }

        public ModerationStatus? ModerationStatus { get; set; } = Models.ModerationStatus.Pending;

        public int? OriginalVenueId { get; set; }
        public Venue? OriginalVenue { get; set; }

        public ICollection<Venue> SuggestedEdits { get; set; } = new List<Venue>();
        public ICollection<Performance> Performances { get; set; } = new List<Performance>();
    }
}