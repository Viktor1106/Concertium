namespace Concertium.ViewModels.Users
{
    public class UserArtistBadgeViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    public class UserRoleItemViewModel
    {
        public string Id { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public bool IsAdmin { get; set; }
        public bool IsModerator { get; set; }
        public List<UserArtistBadgeViewModel> VerifiedArtists { get; set; } = new();
        public bool IsVerifiedArtist => VerifiedArtists.Count > 0;
    }

    public class IndexUsersViewModel
    {
        public List<UserRoleItemViewModel> Users { get; set; } = new();
        public string? SearchQuery { get; set; }
        public string? RoleFilter { get; set; }
        public string CurrentUserId { get; set; } = string.Empty;
    }
}