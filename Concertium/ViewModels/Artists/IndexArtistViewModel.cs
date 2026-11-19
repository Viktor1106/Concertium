namespace Concertium.ViewModels.Artists
{
    public class IndexArtistViewModel
    {
        public required IEnumerable<Concertium.Models.Artist> Artists { get; set; }
        public bool IsMod { get; set; } = false;
    }
}
