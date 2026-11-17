using Concertium.Data;

namespace Concertium.Models
{
    public class Artist
    {
        public int Id { get; set; }
        public ApplicationUser? UserProfile { get; set; }
        public string Name { get; set; }
        public string? Bio { get; set; } = string.Empty;
        public ModerationStatus? ModerationStatus { get; set; }
    }

    public enum ModerationStatus
    {
        Pending,
        Approved,
        Rejected
    }
}
