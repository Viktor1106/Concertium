using Concertium.Data;
using Concertium.Helpers;
using Concertium.Models;
using Concertium.Services;
using Concertium.ViewModels.Performances;
using Concertium.ViewModels.Recordings;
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
        private readonly IYouTubeBroadcastService _youTubeService;

        public PerformancesController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IYouTubeBroadcastService youTubeService)
        {
            _context = context;
            _userManager = userManager;
            _youTubeService = youTubeService;
        }

        private bool CanModerate() => User.IsInRole("Admin") || User.IsInRole("Moderator");

        // GET: /Performances
        public async Task<IActionResult> Index(
            PerformanceStatus? statusFilter,
            PerformanceFormat? formatFilter,
            string? timeFilter,
            bool hasRecordings,
            string? searchQuery)
        {
            bool canModerate = CanModerate();
            DateTime utcNow = DateTime.UtcNow;

            var query = _context.Performances
                .AsNoTracking()
                .AsSplitQuery()
                .Include(p => p.Venue)
                .Include(p => p.Artists)
                .Include(p => p.Recordings)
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

            if (hasRecordings)
            {
                query = query.Where(p => p.Recordings.Any(r => r.ModerationStatus == ModerationStatus.Approved));
            }

            if (!string.IsNullOrWhiteSpace(timeFilter))
            {
                DateTime todayStart = utcNow.Date;
                DateTime monthStart = new DateTime(utcNow.Year, utcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);

                query = timeFilter.Trim().ToLowerInvariant() switch
                {
                    "now" => query.Where(p =>
                        p.StartTimeUtc <= utcNow &&
                        (p.EndTimeUtc == null || p.EndTimeUtc >= utcNow)),
                    "today" => query.Where(p =>
                        p.StartTimeUtc >= todayStart &&
                        p.StartTimeUtc < todayStart.AddDays(1)),
                    "month" => query.Where(p =>
                        p.StartTimeUtc >= monthStart &&
                        p.StartTimeUtc < monthStart.AddMonths(1)),
                    _ => query
                };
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
                    RecordingsCount = p.Recordings.Count(r => r.ModerationStatus == ModerationStatus.Approved),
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
                TimeFilter = timeFilter,
                HasRecordings = hasRecordings,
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

            // Tracked query so SyncPerformanceWithYouTubeAsync can persist updated broadcast timestamps
            var performance = await _context.Performances
                .AsSplitQuery()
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

            await SyncPerformanceWithYouTubeAsync(performance);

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

            var ytInfo = await ValidateYouTubeStreamAsync(streamUrl, nameof(CreatePerformanceViewModel.StreamUrl));

            if (!ModelState.IsValid)
            {
                model.IsMod = canModerate;
                await PopulateDropdownsAsync(model, canModerate);
                return View(model);
            }

            DateTime startTimeUtc = DateTime.SpecifyKind(model.StartTimeUtc, DateTimeKind.Utc);
            DateTime? endTimeUtc = model.EndTimeUtc.HasValue
                ? DateTime.SpecifyKind(model.EndTimeUtc.Value, DateTimeKind.Utc)
                : null;

            ApplyYouTubeTimingSync(ytInfo, ref startTimeUtc, ref endTimeUtc);

            ModerationStatus status = DetermineCreateStatus(canModerate, model.ModerationStatus, selectedArtists);

            var performance = new Performance
            {
                Title = model.Title,
                Description = model.Description,
                Format = model.Format,
                StartTimeUtc = startTimeUtc,
                EndTimeUtc = endTimeUtc,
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

            var ytInfo = await ValidateYouTubeStreamAsync(streamUrl, nameof(EditPerformanceViewModel.StreamUrl));

            DateTime startTimeUtc = DateTime.SpecifyKind(model.StartTimeUtc, DateTimeKind.Utc);
            DateTime? endTimeUtc = model.EndTimeUtc.HasValue
                ? DateTime.SpecifyKind(model.EndTimeUtc.Value, DateTimeKind.Utc)
                : null;

            ApplyYouTubeTimingSync(ytInfo, ref startTimeUtc, ref endTimeUtc);
            model.StartTimeUtc = startTimeUtc;
            model.EndTimeUtc = endTimeUtc;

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

            var ytInfo = await ValidateYouTubeStreamAsync(streamUrl, nameof(EditPerformanceViewModel.StreamUrl));

            DateTime startTimeUtc = DateTime.SpecifyKind(model.StartTimeUtc, DateTimeKind.Utc);
            DateTime? endTimeUtc = model.EndTimeUtc.HasValue
                ? DateTime.SpecifyKind(model.EndTimeUtc.Value, DateTimeKind.Utc)
                : null;

            ApplyYouTubeTimingSync(ytInfo, ref startTimeUtc, ref endTimeUtc);
            model.StartTimeUtc = startTimeUtc;
            model.EndTimeUtc = endTimeUtc;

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
                .AsSplitQuery()
                .Include(p => p.Artists)
                .Include(p => p.Recordings)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (performance == null || performance.OriginalPerformanceId != null)
            {
                return NotFound();
            }

            var filePathsToDelete = performance.Recordings
                .Select(r => r.FilePath)
                .Where(path => !string.IsNullOrWhiteSpace(path))
                .ToList();

            performance.Artists.Clear();
            _context.Performances.Remove(performance);
            await _context.SaveChangesAsync();

            string webRoot = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            foreach (var relativePath in filePathsToDelete)
            {
                string sanitized = relativePath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
                string fullPath = Path.Combine(webRoot, sanitized);
                if (System.IO.File.Exists(fullPath))
                {
                    System.IO.File.Delete(fullPath);
                }
            }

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

        private async Task<YouTubeBroadcastInfo?> ValidateYouTubeStreamAsync(string? streamUrl, string fieldName)
        {
            if (string.IsNullOrWhiteSpace(streamUrl) || ModelState.ContainsKey(fieldName))
            {
                return null;
            }

            var info = await _youTubeService.GetBroadcastInfoAsync(streamUrl);
            if (info != null && !info.Exists)
            {
                ModelState.AddModelError(fieldName, "The specified YouTube video or livestream was not found.");
            }

            return info;
        }

        private async Task SyncPerformanceWithYouTubeAsync(Performance performance)
        {
            if (string.IsNullOrWhiteSpace(performance.StreamUrl))
            {
                return;
            }

            var currentStatus = PerformanceStatusHelper.GetStatus(performance.StartTimeUtc, performance.EndTimeUtc);
            if (currentStatus == PerformanceStatus.Completed)
            {
                return;
            }

            var info = await _youTubeService.GetBroadcastInfoAsync(performance.StreamUrl);
            if (info is not { Exists: true })
            {
                return;
            }

            DateTime startUtc = performance.StartTimeUtc;
            DateTime? endUtc = performance.EndTimeUtc;

            ApplyYouTubeTimingSync(info, ref startUtc, ref endUtc);

            if (performance.StartTimeUtc != startUtc || performance.EndTimeUtc != endUtc)
            {
                performance.StartTimeUtc = startUtc;
                performance.EndTimeUtc = endUtc;
                await _context.SaveChangesAsync();
            }
        }

        private static void ApplyYouTubeTimingSync(
            YouTubeBroadcastInfo? info,
            ref DateTime startTimeUtc,
            ref DateTime? endTimeUtc)
        {
            if (info is not { Exists: true })
            {
                return;
            }

            DateTime now = DateTime.UtcNow;

            switch (info.Status)
            {
                case PerformanceStatus.Live:
                    if (info.ActualStartUtc.HasValue)
                    {
                        startTimeUtc = info.ActualStartUtc.Value;
                    }
                    else if (startTimeUtc > now)
                    {
                        startTimeUtc = now;
                    }

                    if (endTimeUtc.HasValue && endTimeUtc.Value <= now)
                    {
                        endTimeUtc = null;
                    }
                    break;

                case PerformanceStatus.Completed:
                    if (info.ActualStartUtc.HasValue)
                    {
                        startTimeUtc = info.ActualStartUtc.Value;
                    }

                    if (info.ActualEndUtc.HasValue)
                    {
                        endTimeUtc = info.ActualEndUtc.Value;
                    }
                    else if (PerformanceStatusHelper.GetStatus(startTimeUtc, endTimeUtc, now) != PerformanceStatus.Completed)
                    {
                        if (startTimeUtc >= now)
                        {
                            startTimeUtc = now.AddMinutes(-1);
                        }

                        endTimeUtc = now;
                    }
                    break;

                case PerformanceStatus.Upcoming:
                    if (info.ScheduledStartUtc.HasValue)
                    {
                        startTimeUtc = info.ScheduledStartUtc.Value;
                    }
                    break;
            }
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