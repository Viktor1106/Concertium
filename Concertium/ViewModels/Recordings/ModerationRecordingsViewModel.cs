using Concertium.Models;

namespace Concertium.ViewModels.Recordings
{
    public class ModerationRecordingsViewModel
    {
        public IEnumerable<RecordingItemViewModel> Recordings { get; set; } = new List<RecordingItemViewModel>();
        public ModerationStatus? StatusFilter { get; set; }
    }
}