using System.ComponentModel.DataAnnotations;

namespace Concertium.ViewModels.Profile
{
    public class CreateArtistClaimViewModel
    {
        public int ArtistId { get; set; }
        public string ArtistName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please provide links or details proving you represent this artist.")]
        [StringLength(1500, MinimumLength = 10, ErrorMessage = "Please provide at least 10 characters of verification details.")]
        [Display(Name = "Verification Details (Official website, Bandcamp, social links, or contact info)")]
        public string VerificationNote { get; set; } = string.Empty;
    }
}