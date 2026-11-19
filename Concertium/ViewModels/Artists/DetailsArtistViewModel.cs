using Concertium.Models;

namespace Concertium.ViewModels.Artists
{
    public class DetailsArtistViewModel
    {
        public required Artist Artist { get; set; }
        public bool IsMod { get; set; } = false;
    }
}
