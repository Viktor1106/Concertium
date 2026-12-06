using Concertium.Data;
using Concertium.Helpers;
using Concertium.Models;
using Concertium.ViewModels.Performances;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace Concertium.Controllers
{
    public class PerformancesController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public PerformancesController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        private bool CanModerate() => User.IsInRole("Admin") || User.IsInRole("Moderator");

        // GET: /Performances
        public async Task<IActionResult> Index(
            PerformanceStatus? statusFilter,
            PerformanceFormat? formatFilter,
            string? searchQuery)
        {
            bool canModerate = CanModerate();
            DateTime utcNow = DateTime.UtcNow;

            var query = _context.Performances
                .AsNoTracking()
                .Include(p => p.Venue)
                .Include(p => p.Artists)
                .Include(p => p.OriginalPerformance)
                .AsQueryable();

            if (!canModerate)
            {
                query = query.Where(p =>
                    p.ModerationStatus == ModerationStatus.Approved &&
                    p.OriginalPerformanceId == null);
            }

            if (formatFilter.HasValue)
            {
                query = query.Where(p => p.Format == formatFilter.Value);
            }

            if (!string.IsNullOrWhiteSpace(searchQuery))
            {
                string term = searchQuery.Trim();
                query = query.Where(p =>
                    p.Title.Contains(term) ||
                    p.Artists.Any(a => a.Name.Contains(term)) ||
                    (p.Venue != null && (p.Venue.Name.Contains(term) || p.Venue.City.Contains(term))));
            }

            var rawPerformances = await query.ToListAsync();

            var items = rawPerformances
                .Select(p => new PerformanceListItemViewModel
                {
                    Id = p.Id,
                    Title = p.Title,
                    Format = p.Format,
                    StartTimeUtc = p.StartTimeUtc,
                    EndTimeUtc = p.EndTimeUtc,
                    Status = PerformanceStatusHelper.GetStatus(p.StartTimeUtc, p.EndTimeUtc, utcNow),
                    VenueId = p.VenueId,
                    VenueName = p.Venue?.Name,
                    VenueCity = p.Venue?.City,
                    StreamUrl = p.StreamUrl,
                    Artists = p.Artists
                        .OrderBy(a => a.Name)
                        .Select(a => new ArtistLinkViewModel { Id = a.Id, Name = a.Name })
                        .ToList(),
                    ModerationStatus = p.ModerationStatus,
                    OriginalPerformanceId = p.OriginalPerformanceId,
                    OriginalPerformanceTitle = p.OriginalPerformance?.Title
                })
                .Where(item => !statusFilter.HasValue || item.Status == statusFilter.Value)
                .OrderBy(item => item.Status == PerformanceStatus.Completed)
                .ThenBy(item => item.Status == PerformanceStatus.Completed ? -item.StartTimeUtc.Ticks : item.StartTimeUtc.Ticks)
                .ToList();

            var vm = new IndexPerformanceViewModel
            {
                Performances = items,
                StatusFilter = statusFilter,
                FormatFilter = formatFilter,
                SearchQuery = searchQuery,
                IsMod = canModerate
            };

            return View(vm);
        }

        // GET: /Performances/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var performance = await _context.Performances
                .AsNoTracking()
                .Include(p => p.Venue)
                .Include(p => p.Artists)
                    .ThenInclude(a => a.UserProfile)
                .Include(p => p.Recordings)
                    .ThenInclude(r => r.UploadedByUser)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (performance == null || performance.OriginalPerformanceId != null)
            {
                return NotFound();
            }

            bool canModerate = CanModerate();

            if (!canModerate && performance.ModerationStatus != ModerationStatus.Approved)
            {
                return NotFound();
            }

            // Inside PerformancesController.Details when building DetailsPerformanceViewModel:
            var currentUserId = _userManager.GetUserId(User);
            bool isOwner = IsPerformanceOwner(performance);
            var status = PerformanceStatusHelper.GetStatus(performance.StartTimeUtc, performance.EndTimeUtc);

            var visibleRecordings = performance.Recordings
                .Where(r =>
                    r.ModerationStatus == ModerationStatus.Approved ||
                    canModerate ||
                    isOwner ||
                    (currentUserId != null && r.UploadedByUserId == currentUserId))
                .OrderByDescending(r => r.UploadedAtUtc)
                .Select(r => RecordingsController.MapToItemViewModel(
                    r,
                    canModerate: canModerate,
                    canDelete: canModerate || isOwner || (currentUserId != null && r.UploadedByUserId == currentUserId)))
                .ToList();

            var vm = new DetailsPerformanceViewModel
            {
                Id = performance.Id,
                Title = performance.Title,
                Description = performance.Description,
                Format = performance.Format,
                StartTimeUtc = performance.StartTimeUtc,
                EndTimeUtc = performance.EndTimeUtc,
                Status = status,
                VenueId = performance.VenueId,
                VenueName = performance.Venue?.Name,
                VenueCity = performance.Venue?.City,
                VenueAddress = performance.Venue?.Address,
                StreamUrl = performance.StreamUrl,
                Artists = performance.Artists
                    .OrderBy(a => a.Name)
                    .Select(a => new ArtistLinkViewModel { Id = a.Id, Name = a.Name })
                    .ToList(),
                ModerationStatus = canModerate ? performance.ModerationStatus : null,
                IsMod = canModerate,
                CanEditDirectly = canModerate || isOwner,
                CanUploadRecording = User.Identity?.IsAuthenticated == true &&
                    performance.ModerationStatus == ModerationStatus.Approved &&
                    (canModerate || status != PerformanceStatus.Upcoming),
                Recordings = visibleRecordings
            };

            return View(vm);
        }

        // GET: /Performances/Create
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Create()
        {
            bool canModerate = CanModerate();
            var model = new CreatePerformanceViewModel
            {
                IsMod = canModerate,
                ModerationStatus = ModerationStatus.Approved
            };

            await PopulateDropdownsAsync(model, canModerate);
            return View(model);
        }

        // POST: /Performances/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize]
        public async Task<IActionResult> Create(CreatePerformanceViewModel model)
        {
            bool canModerate = CanModerate();
            NormalizeFormatFields(model.Format, out int? venueId, out string? streamUrl, model.VenueId, model.StreamUrl);

            var selectedArtists = await ResolveAndValidateArtistsAsync(
                model.SelectedArtistIds,
                nameof(CreatePerformanceViewModel.SelectedArtistIds),
                canModerate);

            await ValidateVenueAsync(venueId, nameof(CreatePerformanceViewModel.VenueId), canModerate);

            if (!ModelState.IsValid)
            {
                model.IsMod = canModerate;
                await PopulateDropdownsAsync(model, canModerate);
                return View(model);
            }

            ModerationStatus status = DetermineCreateStatus(canModerate, model.ModerationStatus, selectedArtists);

            var performance = new Performance
            {
                Title = model.Title,
                Description = model.Description,
                Format = model.Format,
                StartTimeUtc = DateTime.SpecifyKind(model.StartTimeUtc, DateTimeKind.Utc),
                EndTimeUtc = model.EndTimeUtc.HasValue
                    ? DateTime.SpecifyKind(model.EndTimeUtc.Value, DateTimeKind.Utc)
                    : null,
                VenueId = venueId,
                StreamUrl = streamUrl,
                ModerationStatus = status,
                OriginalPerformanceId = null,
                Artists = selectedArtists
            };

            _context.Performances.Add(performance);
            await _context.SaveChangesAsync();

            TempData["StatusMessage"] = status == ModerationStatus.Approved
                ? "Performance published successfully."
                : "Your performance submission has been queued for moderation.";

            return RedirectToAction(nameof(Index));
        }

        // GET: /Performances/Edit/5
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var performance = await _context.Performances
                .IgnoreQueryFilters()
                .Include(p => p.Artists)
                    .ThenInclude(a => a.UserProfile)
                .Include(p => p.OriginalPerformance)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (performance == null)
            {
                return NotFound();
            }

            bool canModerate = CanModerate();

            if (!CanEditPerformance(performance, canModerate))
            {
                return NotFound();
            }

            var model = new EditPerformanceViewModel
            {
                Id = performance.Id,
                Title = performance.Title,
                Description = performance.Description,
                Format = performance.Format,
                StartTimeUtc = performance.StartTimeUtc,
                EndTimeUtc = performance.EndTimeUtc,
                VenueId = performance.VenueId,
                StreamUrl = performance.StreamUrl,
                SelectedArtistIds = performance.Artists.Select(a => a.Id).ToList(),
                ModerationStatus = performance.ModerationStatus ?? ModerationStatus.Pending,
                IsMod = canModerate,
                CanEditDirectly = canModerate || IsPerformanceOwner(performance),
                OriginalPerformanceId = performance.OriginalPerformanceId,
                OriginalPerformanceTitle = performance.OriginalPerformance?.Title
            };

            await PopulateDropdownsAsync(model, canModerate);
            return View(model);
        }

        // POST: /Performances/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize]
        public async Task<IActionResult> Edit(int id, EditPerformanceViewModel model)
        {
            if (id != model.Id)
            {
                return NotFound();
            }

            var performance = await _context.Performances
                .IgnoreQueryFilters()
                .Include(p => p.Artists)
                    .ThenInclude(a => a.UserProfile)
                .Include(p => p.OriginalPerformance)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (performance == null)
            {
                return NotFound();
            }

            bool canModerate = CanModerate();

            if (!CanEditPerformance(performance, canModerate))
            {
                return NotFound();
            }

            NormalizeFormatFields(model.Format, out int? venueId, out string? streamUrl, model.VenueId, model.StreamUrl);
            model.VenueId = venueId;
            model.StreamUrl = streamUrl;

            var selectedArtists = await ResolveAndValidateArtistsAsync(
                model.SelectedArtistIds,
                nameof(EditPerformanceViewModel.SelectedArtistIds),
                canModerate);

            await ValidateVenueAsync(venueId, nameof(EditPerformanceViewModel.VenueId), canModerate);

            if (performance.OriginalPerformanceId != null)
            {
                return await SaveEditSuggestionAsync(performance, model, selectedArtists);
            }

            bool canEditDirectly = canModerate || IsPerformanceOwner(performance);

            if (!ModelState.IsValid)
            {
                model.IsMod = canModerate;
                model.CanEditDirectly = canEditDirectly;
                if (!canModerate)
                {
                    model.ModerationStatus = performance.ModerationStatus ?? ModerationStatus.Pending;
                }
                await PopulateDropdownsAsync(model, canModerate);
                return View(model);
            }

            if (canEditDirectly)
            {
                ApplyDirectPerformanceUpdate(performance, model, selectedArtists, canModerate);
                TempData["StatusMessage"] = "Performance updated successfully.";
            }
            else
            {
                CreatePendingEditSuggestion(performance.Id, model, selectedArtists);
                TempData["StatusMessage"] = "Your suggested edits have been submitted and are pending moderation.";
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        // POST: /Performances/Approve
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,Moderator")]
        public async Task<IActionResult> Approve(EditPerformanceViewModel model)
        {
            var suggestion = await _context.Performances
                .IgnoreQueryFilters()
                .Include(p => p.OriginalPerformance)
                    .ThenInclude(op => op!.Artists)
                .Include(p => p.Artists)
                .FirstOrDefaultAsync(p => p.Id == model.Id);

            if (suggestion == null || suggestion.OriginalPerformance == null)
            {
                return NotFound();
            }

            NormalizeFormatFields(model.Format, out int? venueId, out string? streamUrl, model.VenueId, model.StreamUrl);
            model.VenueId = venueId;
            model.StreamUrl = streamUrl;

            var selectedArtists = await ResolveAndValidateArtistsAsync(
                model.SelectedArtistIds,
                nameof(EditPerformanceViewModel.SelectedArtistIds),
                canModerate: true);

            await ValidateVenueAsync(venueId, nameof(EditPerformanceViewModel.VenueId), canModerate: true);

            if (!ModelState.IsValid)
            {
                model.IsMod = true;
                model.CanEditDirectly = true;
                model.OriginalPerformanceId = suggestion.OriginalPerformanceId;
                model.OriginalPerformanceTitle = suggestion.OriginalPerformance.Title;
                await PopulateDropdownsAsync(model, canModerate: true);
                return View(nameof(Edit), model);
            }

            ApplySuggestedChangesToOriginal(suggestion.OriginalPerformance, model, selectedArtists);
            suggestion.Artists.Clear();
            _context.Performances.Remove(suggestion);
            await _context.SaveChangesAsync();

            TempData["StatusMessage"] = $"Changes applied to '{suggestion.OriginalPerformance.Title}' and suggestion removed.";
            return RedirectToAction(nameof(Index));
        }

        // POST: /Performances/Reject
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,Moderator")]
        public async Task<IActionResult> Reject(int id)
        {
            var suggestion = await _context.Performances
                .IgnoreQueryFilters()
                .Include(p => p.Artists)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (suggestion == null || suggestion.OriginalPerformanceId == null)
            {
                return NotFound();
            }

            suggestion.Artists.Clear();
            _context.Performances.Remove(suggestion);
            await _context.SaveChangesAsync();

            TempData["StatusMessage"] = "Edit suggestion rejected and deleted.";
            return RedirectToAction(nameof(Index));
        }

        // GET: /Performances/Delete/5
        [HttpGet]
        [Authorize(Roles = "Admin,Moderator")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var performance = await _context.Performances
                .AsNoTracking()
                .Include(p => p.Venue)
                .Include(p => p.Artists)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (performance == null || performance.OriginalPerformanceId != null)
            {
                return NotFound();
            }

            return View(performance);
        }

        // POST: /Performances/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,Moderator")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var performance = await _context.Performances
                .Include(p => p.Artists)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (performance == null || performance.OriginalPerformanceId != null)
            {
                return NotFound();
            }

            performance.Artists.Clear();
            _context.Performances.Remove(performance);
            await _context.SaveChangesAsync();

            TempData["StatusMessage"] = "Performance deleted successfully.";
            return RedirectToAction(nameof(Index));
        }

        private bool IsPerformanceOwner(Performance performance)
        {
            var currentUserId = _userManager.GetUserId(User);
            return currentUserId != null && performance.Artists.Any(a => a.UserProfile?.Id == currentUserId);
        }

        private ModerationStatus DetermineCreateStatus(
            bool canModerate,
            ModerationStatus requestedStatus,
            List<Artist> selectedArtists)
        {
            if (canModerate)
            {
                return requestedStatus;
            }

            var currentUserId = _userManager.GetUserId(User);
            bool ownsAllSelectedArtists = currentUserId != null &&
                selectedArtists.Count > 0 &&
                selectedArtists.All(a => a.UserProfile?.Id == currentUserId);

            return ownsAllSelectedArtists ? ModerationStatus.Approved : ModerationStatus.Pending;
        }

        private static bool CanEditPerformance(Performance performance, bool canModerate)
        {
            return canModerate ||
                   (performance.OriginalPerformanceId == null && performance.ModerationStatus == ModerationStatus.Approved);
        }

        private static void NormalizeFormatFields(
            PerformanceFormat format,
            out int? normalizedVenueId,
            out string? normalizedStreamUrl,
            int? rawVenueId,
            string? rawStreamUrl)
        {
            normalizedVenueId = format == PerformanceFormat.Online ? null : rawVenueId;
            normalizedStreamUrl = format == PerformanceFormat.InPerson ? null : rawStreamUrl?.Trim();
        }

        private async Task<List<Artist>> ResolveAndValidateArtistsAsync(
            List<int>? selectedArtistIds,
            string fieldName,
            bool canModerate)
        {
            var distinctIds = (selectedArtistIds ?? new List<int>()).Distinct().ToList();
            if (distinctIds.Count == 0)
            {
                return new List<Artist>();
            }

            var query = _context.Artists
                .Include(a => a.UserProfile)
                .Where(a => distinctIds.Contains(a.Id) && a.OriginalArtistId == null);

            if (!canModerate)
            {
                query = query.Where(a => a.ModerationStatus == ModerationStatus.Approved);
            }

            var artists = await query.ToListAsync();

            if (artists.Count != distinctIds.Count)
            {
                ModelState.AddModelError(fieldName, "One or more selected artists are invalid or unapproved.");
            }

            return artists;
        }

        private async Task ValidateVenueAsync(int? venueId, string fieldName, bool canModerate)
        {
            if (!venueId.HasValue)
            {
                return;
            }

            var query = _context.Venues
                .AsNoTracking()
                .Where(v => v.Id == venueId.Value && v.OriginalVenueId == null);

            if (!canModerate)
            {
                query = query.Where(v => v.ModerationStatus == ModerationStatus.Approved);
            }

            if (!await query.AnyAsync())
            {
                ModelState.AddModelError(fieldName, "The selected venue is invalid or unapproved.");
            }
        }

        private async Task<IActionResult> SaveEditSuggestionAsync(
            Performance suggestion,
            EditPerformanceViewModel model,
            List<Artist> selectedArtists)
        {
            if (!ModelState.IsValid)
            {
                model.IsMod = true;
                model.CanEditDirectly = true;
                model.OriginalPerformanceId = suggestion.OriginalPerformanceId;
                model.OriginalPerformanceTitle = suggestion.OriginalPerformance?.Title;
                await PopulateDropdownsAsync(model, canModerate: true);
                return View(nameof(Edit), model);
            }

            suggestion.Title = model.Title;
            suggestion.Description = model.Description;
            suggestion.Format = model.Format;
            suggestion.StartTimeUtc = DateTime.SpecifyKind(model.StartTimeUtc, DateTimeKind.Utc);
            suggestion.EndTimeUtc = model.EndTimeUtc.HasValue
                ? DateTime.SpecifyKind(model.EndTimeUtc.Value, DateTimeKind.Utc)
                : null;
            suggestion.VenueId = model.VenueId;
            suggestion.StreamUrl = model.StreamUrl;

            SyncArtists(suggestion.Artists, selectedArtists);

            await _context.SaveChangesAsync();
            TempData["StatusMessage"] = "Suggested edit saved.";
            return RedirectToAction(nameof(Index));
        }

        private static void ApplyDirectPerformanceUpdate(
            Performance performance,
            EditPerformanceViewModel model,
            List<Artist> selectedArtists,
            bool canModerate)
        {
            performance.Title = model.Title;
            performance.Description = model.Description;
            performance.Format = model.Format;
            performance.StartTimeUtc = DateTime.SpecifyKind(model.StartTimeUtc, DateTimeKind.Utc);
            performance.EndTimeUtc = model.EndTimeUtc.HasValue
                ? DateTime.SpecifyKind(model.EndTimeUtc.Value, DateTimeKind.Utc)
                : null;
            performance.VenueId = model.VenueId;
            performance.StreamUrl = model.StreamUrl;

            if (canModerate)
            {
                performance.ModerationStatus = model.ModerationStatus;
            }

            SyncArtists(performance.Artists, selectedArtists);
        }

        private static void ApplySuggestedChangesToOriginal(
            Performance original,
            EditPerformanceViewModel model,
            List<Artist> selectedArtists)
        {
            original.Title = model.Title;
            original.Description = model.Description;
            original.Format = model.Format;
            original.StartTimeUtc = DateTime.SpecifyKind(model.StartTimeUtc, DateTimeKind.Utc);
            original.EndTimeUtc = model.EndTimeUtc.HasValue
                ? DateTime.SpecifyKind(model.EndTimeUtc.Value, DateTimeKind.Utc)
                : null;
            original.VenueId = model.VenueId;
            original.StreamUrl = model.StreamUrl;

            SyncArtists(original.Artists, selectedArtists);
        }

        private void CreatePendingEditSuggestion(
            int originalPerformanceId,
            EditPerformanceViewModel model,
            List<Artist> selectedArtists)
        {
            var proposedEdit = new Performance
            {
                Title = model.Title,
                Description = model.Description,
                Format = model.Format,
                StartTimeUtc = DateTime.SpecifyKind(model.StartTimeUtc, DateTimeKind.Utc),
                EndTimeUtc = model.EndTimeUtc.HasValue
                    ? DateTime.SpecifyKind(model.EndTimeUtc.Value, DateTimeKind.Utc)
                    : null,
                VenueId = model.VenueId,
                StreamUrl = model.StreamUrl,
                ModerationStatus = ModerationStatus.Pending,
                OriginalPerformanceId = originalPerformanceId,
                Artists = selectedArtists
            };

            _context.Performances.Add(proposedEdit);
        }

        private static void SyncArtists(ICollection<Artist> targetCollection, List<Artist> selectedArtists)
        {
            targetCollection.Clear();
            foreach (var artist in selectedArtists)
            {
                targetCollection.Add(artist);
            }
        }

        private async Task PopulateDropdownsAsync(CreatePerformanceViewModel model, bool canModerate)
        {
            model.AvailableArtists = await GetArtistSelectListAsync(canModerate);
            model.AvailableVenues = await GetVenueSelectListAsync(canModerate);
        }

        private async Task PopulateDropdownsAsync(EditPerformanceViewModel model, bool canModerate)
        {
            model.AvailableArtists = await GetArtistSelectListAsync(canModerate);
            model.AvailableVenues = await GetVenueSelectListAsync(canModerate);
        }

        private async Task<List<SelectListItem>> GetArtistSelectListAsync(bool canModerate)
        {
            var query = _context.Artists
                .AsNoTracking()
                .Where(a => a.OriginalArtistId == null);

            if (!canModerate)
            {
                query = query.Where(a => a.ModerationStatus == ModerationStatus.Approved);
            }

            return await query
                .OrderBy(a => a.Name)
                .Select(a => new SelectListItem
                {
                    Value = a.Id.ToString(),
                    Text = a.ModerationStatus == ModerationStatus.Approved
                        ? a.Name
                        : $"{a.Name} ({a.ModerationStatus})"
                })
                .ToListAsync();
        }

        private async Task<List<SelectListItem>> GetVenueSelectListAsync(bool canModerate)
        {
            var query = _context.Venues
                .AsNoTracking()
                .Where(v => v.OriginalVenueId == null);

            if (!canModerate)
            {
                query = query.Where(v => v.ModerationStatus == ModerationStatus.Approved);
            }

            return await query
                .OrderBy(v => v.City)
                .ThenBy(v => v.Name)
                .Select(v => new SelectListItem
                {
                    Value = v.Id.ToString(),
                    Text = v.ModerationStatus == ModerationStatus.Approved
                        ? $"{v.Name} ({v.City})"
                        : $"{v.Name} ({v.City}) [{v.ModerationStatus}]"
                })
                .ToListAsync();
        }
    }
}