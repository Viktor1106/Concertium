using Concertium.Helpers;
using Concertium.Models;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace Concertium.ViewModels.Performances
{
    public class EditPerformanceViewModel : IValidatableObject
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Please enter the performance title.")]
        [StringLength(200, MinimumLength = 2)]
        [Display(Name = "Title")]
        public string Title { get; set; } = string.Empty;

        [StringLength(3000)]
        [Display(Name = "Description")]
        public string? Description { get; set; }

        [Required]
        [Display(Name = "Format")]
        public PerformanceFormat Format { get; set; }

        [Required(ErrorMessage = "Please specify the start date and time in UTC.")]
        [Display(Name = "Start Time (UTC)")]
        public DateTime StartTimeUtc { get; set; }

        [Display(Name = "End Time (UTC, optional)")]
        public DateTime? EndTimeUtc { get; set; }

        [Display(Name = "Venue")]
        public int? VenueId { get; set; }

        [Url(ErrorMessage = "Please enter a valid stream URL (including http:// or https://).")]
        [StringLength(500)]
        [Display(Name = "Stream URL")]
        public string? StreamUrl { get; set; }

        [Required(ErrorMessage = "Please select at least one artist.")]
        [Display(Name = "Performing Artists")]
        public List<int> SelectedArtistIds { get; set; } = new();

        [Display(Name = "Moderation Status")]
        public ModerationStatus ModerationStatus { get; set; }

        public bool IsMod { get; set; }
        public bool CanEditDirectly { get; set; }
        public int? OriginalPerformanceId { get; set; }
        public string? OriginalPerformanceTitle { get; set; }
        public bool IsEditSuggestion => OriginalPerformanceId.HasValue;

        public IEnumerable<SelectListItem> AvailableArtists { get; set; } = new List<SelectListItem>();
        public IEnumerable<SelectListItem> AvailableVenues { get; set; } = new List<SelectListItem>();

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (SelectedArtistIds == null || SelectedArtistIds.Count == 0)
            {
                yield return new ValidationResult(
                    "Please select at least one performing artist.",
                    new[] { nameof(SelectedArtistIds) });
            }

            if ((Format == PerformanceFormat.InPerson || Format == PerformanceFormat.Hybrid) && !VenueId.HasValue)
            {
                yield return new ValidationResult(
                    "A venue is required for in-person and hybrid performances.",
                    new[] { nameof(VenueId) });
            }

            if (EndTimeUtc.HasValue && EndTimeUtc.Value <= StartTimeUtc)
            {
                yield return new ValidationResult(
                    "End time must be later than start time.",
                    new[] { nameof(EndTimeUtc) });
            }

            var status = PerformanceStatusHelper.GetStatus(StartTimeUtc, EndTimeUtc);
            bool requiresStreamUrl =
                (Format == PerformanceFormat.Online || Format == PerformanceFormat.Hybrid) &&
                status != PerformanceStatus.Completed;

            if (requiresStreamUrl && string.IsNullOrWhiteSpace(StreamUrl))
            {
                yield return new ValidationResult(
                    "A stream URL is required for upcoming and live online/hybrid performances.",
                    new[] { nameof(StreamUrl) });
            }
            else if (!string.IsNullOrWhiteSpace(StreamUrl) && !YouTubeUrlHelper.TryExtractVideoId(StreamUrl, out _))
            {
                yield return new ValidationResult(
                    "Please enter a valid YouTube link (e.g., https://www.youtube.com/watch?v=... or https://youtu.be/...).",
                    new[] { nameof(StreamUrl) });
            }
        }
    }
}