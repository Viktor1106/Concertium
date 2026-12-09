using Concertium.Data;
using Concertium.Helpers;
using Concertium.Models;
using Concertium.ViewModels.Performances;
using Concertium.ViewModels.Venues;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Concertium.Controllers
{
    public class VenuesController : Controller
    {
        private readonly ApplicationDbContext _context;

        public VenuesController(ApplicationDbContext context)
        {
            _context = context;
        }

        private bool CanModerate() => User.IsInRole("Admin") || User.IsInRole("Moderator");

        // GET: /Venues
        public async Task<IActionResult> Index()
        {
            bool canModerate = CanModerate();

            var query = _context.Venues
                .AsNoTracking()
                .Include(v => v.OriginalVenue)
                .AsQueryable();

            if (!canModerate)
            {
                query = query.Where(v => v.ModerationStatus == ModerationStatus.Approved && v.OriginalVenueId == null);
            }

            var vm = new IndexVenueViewModel
            {
                Venues = await query.OrderBy(v => v.City).ThenBy(v => v.Name).ToListAsync(),
                IsMod = canModerate
            };

            return View(vm);
        }

        // GET: /Venues/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var venue = await _context.Venues
                .AsNoTracking()
                .FirstOrDefaultAsync(v => v.Id == id);

            if (venue == null || venue.OriginalVenueId != null)
            {
                return NotFound();
            }

            bool canModerate = CanModerate();

            if (!canModerate && venue.ModerationStatus != ModerationStatus.Approved)
            {
                return NotFound();
            }

            DateTime utcNow = DateTime.UtcNow;

            var rawPerformances = await _context.Performances
                .AsNoTracking()
                .Where(p =>
                    p.VenueId == venue.Id &&
                    p.ModerationStatus == ModerationStatus.Approved &&
                    p.OriginalPerformanceId == null)
                .Select(p => new
                {
                    p.Id,
                    p.Title,
                    p.Format,
                    p.StartTimeUtc,
                    p.EndTimeUtc,
                    p.StreamUrl,
                    Artists = p.Artists
                        .OrderBy(a => a.Name)
                        .Select(a => new ArtistLinkViewModel { Id = a.Id, Name = a.Name })
                        .ToList()
                })
                .ToListAsync();

            var performances = rawPerformances
                .Select(p => new RelatedPerformanceViewModel
                {
                    Id = p.Id,
                    Title = p.Title,
                    Format = p.Format,
                    StartTimeUtc = p.StartTimeUtc,
                    EndTimeUtc = p.EndTimeUtc,
                    Status = PerformanceStatusHelper.GetStatus(p.StartTimeUtc, p.EndTimeUtc, utcNow),
                    VenueId = venue.Id,
                    VenueName = venue.Name,
                    VenueCity = venue.City,
                    StreamUrl = p.StreamUrl,
                    Artists = p.Artists
                })
                .OrderBy(p => p.Status == PerformanceStatus.Completed)
                .ThenBy(p => p.Status == PerformanceStatus.Completed ? -p.StartTimeUtc.Ticks : p.StartTimeUtc.Ticks)
                .ToList();

            var vm = new DetailsVenueViewModel
            {
                Id = venue.Id,
                Name = venue.Name,
                City = venue.City,
                Address = venue.Address,
                Description = venue.Description,
                Latitude = venue.Latitude,
                Longitude = venue.Longitude,
                ModerationStatus = canModerate ? venue.ModerationStatus : null,
                IsMod = canModerate,
                Performances = performances
            };

            return View(vm);
        }

        // GET: /Venues/Map
        [HttpGet]
        public IActionResult Map()
        {
            return View();
        }

        // GET: /Venues/GetMapData
        [HttpGet]
        public async Task<IActionResult> GetMapData(
            string? searchQuery = null,
            PerformanceFormat? formatFilter = null,
            string? timeFilter = null,
            bool hasRecordings = false)
        {
            DateTime utcNow = DateTime.UtcNow;
            DateTime todayStart = utcNow.Date;
            DateTime monthStart = new DateTime(utcNow.Year, utcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);

            bool hasPerfFilters = formatFilter.HasValue || !string.IsNullOrWhiteSpace(timeFilter) || hasRecordings;
            string? term = string.IsNullOrWhiteSpace(searchQuery) ? null : searchQuery.Trim();

            var rawVenues = await _context.Venues
                .AsNoTracking()
                .Where(v => v.ModerationStatus == ModerationStatus.Approved && v.OriginalVenueId == null)
                .Select(v => new
                {
                    v.Id,
                    v.Name,
                    v.City,
                    v.Address,
                    v.Latitude,
                    v.Longitude,
                    Performances = v.Performances
                        .Where(p => p.ModerationStatus == ModerationStatus.Approved && p.OriginalPerformanceId == null)
                        .Select(p => new
                        {
                            p.Id,
                            p.Title,
                            p.Format,
                            p.StartTimeUtc,
                            p.EndTimeUtc,
                            ArtistNames = p.Artists.Select(a => a.Name).ToList(),
                            HasApprovedRecordings = p.Recordings.Any(r => r.ModerationStatus == ModerationStatus.Approved)
                        })
                        .ToList()
                })
                .ToListAsync();

            var result = rawVenues
                .Select(v =>
                {
                    var perfs = v.Performances.AsEnumerable();

                    if (formatFilter.HasValue)
                    {
                        perfs = perfs.Where(p => p.Format == formatFilter.Value);
                    }

                    if (hasRecordings)
                    {
                        perfs = perfs.Where(p => p.HasApprovedRecordings);
                    }

                    if (!string.IsNullOrWhiteSpace(timeFilter))
                    {
                        perfs = timeFilter.Trim().ToLowerInvariant() switch
                        {
                            "now" => perfs.Where(p => p.StartTimeUtc <= utcNow && (p.EndTimeUtc == null || p.EndTimeUtc >= utcNow)),
                            "today" => perfs.Where(p => p.StartTimeUtc >= todayStart && p.StartTimeUtc < todayStart.AddDays(1)),
                            "month" => perfs.Where(p => p.StartTimeUtc >= monthStart && p.StartTimeUtc < monthStart.AddMonths(1)),
                            _ => perfs
                        };
                    }

                    bool venueMatchesText = term == null ||
                        v.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                        v.City.Contains(term, StringComparison.OrdinalIgnoreCase);

                    if (term != null && !venueMatchesText)
                    {
                        perfs = perfs.Where(p =>
                            p.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                            p.ArtistNames.Any(a => a.Contains(term, StringComparison.OrdinalIgnoreCase)));
                    }

                    var matchingPerformances = perfs
                        .OrderByDescending(p => p.StartTimeUtc)
                        .Take(4)
                        .Select(p => new
                        {
                            id = p.Id,
                            title = p.Title,
                            format = p.Format.ToString(),
                            startDate = p.StartTimeUtc.ToString("yyyy-MM-dd"),
                            status = PerformanceStatusHelper.GetStatus(p.StartTimeUtc, p.EndTimeUtc, utcNow).ToString()
                        })
                        .ToList();

                    bool includeVenue = hasPerfFilters
                        ? matchingPerformances.Count > 0
                        : (venueMatchesText || matchingPerformances.Count > 0);

                    return new
                    {
                        id = v.Id,
                        name = v.Name,
                        city = v.City,
                        address = v.Address,
                        latitude = v.Latitude,
                        longitude = v.Longitude,
                        includeVenue,
                        performances = matchingPerformances
                    };
                })
                .Where(v => v.includeVenue)
                .Select(v => new
                {
                    v.id,
                    v.name,
                    v.city,
                    v.address,
                    v.latitude,
                    v.longitude,
                    v.performances
                });

            return Json(result);
        }

        // GET: /Venues/Create
        [HttpGet]
        [Authorize]
        public IActionResult Create()
        {
            var model = new CreateVenueViewModel
            {
                ModerationStatus = ModerationStatus.Approved
            };

            return View(model);
        }

        // POST: /Venues/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize]
        public async Task<IActionResult> Create(CreateVenueViewModel model)
        {
            bool canModerate = CanModerate();

            if (!canModerate)
            {
                model.ModerationStatus = ModerationStatus.Pending;
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var venue = new Venue
            {
                Name = model.Name,
                City = model.City,
                Address = model.Address,
                Description = model.Description,
                Latitude = model.Latitude,
                Longitude = model.Longitude,
                ModerationStatus = canModerate ? model.ModerationStatus : ModerationStatus.Pending,
                OriginalVenueId = null
            };

            _context.Venues.Add(venue);
            await _context.SaveChangesAsync();

            TempData["StatusMessage"] = canModerate
                ? $"Venue created with status '{venue.ModerationStatus}'."
                : "Your venue suggestion has been submitted and is pending moderation.";

            return RedirectToAction(nameof(Index));
        }

        // GET: /Venues/Edit/5
        [HttpGet]
        [Authorize]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var venue = await _context.Venues
                .IgnoreQueryFilters()
                .Include(v => v.OriginalVenue)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (venue == null)
            {
                return NotFound();
            }

            bool canModerate = CanModerate();

            if (!CanEditVenue(venue, canModerate))
            {
                return NotFound();
            }

            var model = new EditVenueViewModel
            {
                Id = venue.Id,
                Name = venue.Name,
                City = venue.City,
                Address = venue.Address,
                Description = venue.Description,
                Latitude = venue.Latitude,
                Longitude = venue.Longitude,
                ModerationStatus = venue.ModerationStatus ?? ModerationStatus.Pending,
                IsMod = canModerate,
                OriginalVenueId = venue.OriginalVenueId,
                OriginalVenueName = venue.OriginalVenue?.Name
            };

            return View(model);
        }

        // POST: /Venues/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize]
        public async Task<IActionResult> Edit(int id, EditVenueViewModel model)
        {
            if (id != model.Id)
            {
                return NotFound();
            }

            var venue = await _context.Venues
                .IgnoreQueryFilters()
                .Include(v => v.OriginalVenue)
                .FirstOrDefaultAsync(v => v.Id == id);

            if (venue == null)
            {
                return NotFound();
            }

            bool canModerate = CanModerate();

            if (!CanEditVenue(venue, canModerate))
            {
                return NotFound();
            }

            if (venue.OriginalVenueId != null)
            {
                return await SaveEditSuggestionAsync(venue, model);
            }

            if (!ModelState.IsValid)
            {
                model.IsMod = canModerate;
                if (!canModerate)
                {
                    model.ModerationStatus = venue.ModerationStatus ?? ModerationStatus.Pending;
                }
                return View(model);
            }

            if (canModerate)
            {
                ApplyDirectVenueUpdate(venue, model);
                TempData["StatusMessage"] = "Venue updated successfully.";
            }
            else
            {
                CreatePendingEditSuggestion(venue.Id, model);
                TempData["StatusMessage"] = "Your suggested edits have been submitted and are pending moderation.";
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        // POST: /Venues/Approve
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,Moderator")]
        public async Task<IActionResult> Approve(EditVenueViewModel model)
        {
            var suggestion = await _context.Venues
                .IgnoreQueryFilters()
                .Include(v => v.OriginalVenue)
                .FirstOrDefaultAsync(v => v.Id == model.Id);

            if (suggestion == null || suggestion.OriginalVenue == null)
            {
                return NotFound();
            }

            if (!ModelState.IsValid)
            {
                model.IsMod = true;
                model.OriginalVenueId = suggestion.OriginalVenueId;
                model.OriginalVenueName = suggestion.OriginalVenue.Name;
                return View(nameof(Edit), model);
            }

            ApplySuggestedChangesToOriginal(suggestion.OriginalVenue, model);
            _context.Venues.Remove(suggestion);
            await _context.SaveChangesAsync();

            TempData["StatusMessage"] = $"Changes applied to '{suggestion.OriginalVenue.Name}' and suggestion removed.";
            return RedirectToAction(nameof(Index));
        }

        // POST: /Venues/Reject
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,Moderator")]
        public async Task<IActionResult> Reject(int id)
        {
            var suggestion = await _context.Venues
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(v => v.Id == id);

            if (suggestion == null || suggestion.OriginalVenueId == null)
            {
                return NotFound();
            }

            _context.Venues.Remove(suggestion);
            await _context.SaveChangesAsync();

            TempData["StatusMessage"] = "Edit suggestion rejected and deleted.";
            return RedirectToAction(nameof(Index));
        }

        // GET: /Venues/Delete/5
        [HttpGet]
        [Authorize(Roles = "Admin,Moderator")]
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var venue = await _context.Venues
                .AsNoTracking()
                .FirstOrDefaultAsync(v => v.Id == id);

            if (venue == null || venue.OriginalVenueId != null)
            {
                return NotFound();
            }

            return View(venue);
        }

        // POST: /Venues/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,Moderator")]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var venue = await _context.Venues.FindAsync(id);

            if (venue == null || venue.OriginalVenueId != null)
            {
                return NotFound();
            }

            _context.Venues.Remove(venue);
            await _context.SaveChangesAsync();

            TempData["StatusMessage"] = "Venue deleted successfully.";
            return RedirectToAction(nameof(Index));
        }

        private static bool CanEditVenue(Venue venue, bool canModerate)
        {
            return canModerate || (venue.OriginalVenueId == null && venue.ModerationStatus == ModerationStatus.Approved);
        }

        private async Task<IActionResult> SaveEditSuggestionAsync(Venue suggestion, EditVenueViewModel model)
        {
            if (!ModelState.IsValid)
            {
                model.IsMod = true;
                model.OriginalVenueId = suggestion.OriginalVenueId;
                model.OriginalVenueName = suggestion.OriginalVenue?.Name;
                return View(nameof(Edit), model);
            }

            suggestion.Name = model.Name;
            suggestion.City = model.City;
            suggestion.Address = model.Address;
            suggestion.Description = model.Description;
            suggestion.Latitude = model.Latitude;
            suggestion.Longitude = model.Longitude;

            await _context.SaveChangesAsync();
            TempData["StatusMessage"] = "Suggested edit saved.";
            return RedirectToAction(nameof(Index));
        }

        private static void ApplyDirectVenueUpdate(Venue venue, EditVenueViewModel model)
        {
            venue.Name = model.Name;
            venue.City = model.City;
            venue.Address = model.Address;
            venue.Description = model.Description;
            venue.Latitude = model.Latitude;
            venue.Longitude = model.Longitude;
            venue.ModerationStatus = model.ModerationStatus;
        }

        private static void ApplySuggestedChangesToOriginal(Venue originalVenue, EditVenueViewModel model)
        {
            originalVenue.Name = model.Name;
            originalVenue.City = model.City;
            originalVenue.Address = model.Address;
            originalVenue.Description = model.Description;
            originalVenue.Latitude = model.Latitude;
            originalVenue.Longitude = model.Longitude;
        }

        private void CreatePendingEditSuggestion(int originalVenueId, EditVenueViewModel model)
        {
            var proposedEdit = new Venue
            {
                Name = model.Name,
                City = model.City,
                Address = model.Address,
                Description = model.Description,
                Latitude = model.Latitude,
                Longitude = model.Longitude,
                ModerationStatus = ModerationStatus.Pending,
                OriginalVenueId = originalVenueId
            };

            _context.Venues.Add(proposedEdit);
        }
    }
}