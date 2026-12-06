using Concertium.Models;

namespace Concertium.ViewModels.Venues
{
    public class IndexVenueViewModel
    {
        public IEnumerable<Venue> Venues { get; set; } = new List<Venue>();
        public bool IsMod { get; set; }
    }
}