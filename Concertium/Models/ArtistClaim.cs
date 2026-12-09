using Concertium.Data;
using System.ComponentModel.DataAnnotations;

namespace Concertium.Models
{
    public class ArtistClaim
    {
        public int Id { get; set; }

        public int ArtistId { get; set; }
        public Artist? Artist { get; set; }

        [Required]
        public string ClaimantUserId { get; set; } = string.Empty;
        public ApplicationUser? ClaimantUser { get; set; }

        [Required]
        [StringLength(1500)]
        public string VerificationNote { get; set; } = string.Empty;

        public ModerationStatus Status { get; set; } = ModerationStatus.Pending;

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        [StringLength(1000)]
        public string? ReviewerNote { get; set; }

        public DateTime? ReviewedAtUtc { get; set; }
    }
}