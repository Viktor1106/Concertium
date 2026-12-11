using Concertium.Data;

namespace Concertium.Models
{
    public class Artist
    {
        public int Id { get; set; }
        public string? UserProfileId { get; set; }
        public ApplicationUser? UserProfile { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Bio { get; set; } = string.Empty;
        public ModerationStatus? ModerationStatus { get; set; }

        // Null for original/new artists; set to the target Artist.Id when a listener proposes an edit
        public int? OriginalArtistId { get; set; }
        public Artist? OriginalArtist { get; set; }
        public ICollection<Performance> Performances { get; set; } = new List<Performance>();
    }

    public enum ModerationStatus
    {
        Pending,
        Approved,
        Rejected
    }
}
