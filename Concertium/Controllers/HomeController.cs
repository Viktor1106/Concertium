using Concertium.Data;
using Concertium.Helpers;
using Concertium.Models;
using Concertium.ViewModels.Home;
using Concertium.ViewModels.Performances;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;

namespace Concertium.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;

        public HomeController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            DateTime utcNow = DateTime.UtcNow;

            var approvedPerformances = await _context.Performances
                .AsNoTracking()
                .AsSplitQuery()
                .Include(p => p.Venue)
                .Include(p => p.Artists)
                .Include(p => p.Recordings)
                .Where(p => p.ModerationStatus == ModerationStatus.Approved && p.OriginalPerformanceId == null)
                .ToListAsync();

            var projectedPerformances = approvedPerformances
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
                    RecordingsCount = p.Recordings.Count(r => r.ModerationStatus == ModerationStatus.Approved)
                })
                .ToList();

            var livePerformances = projectedPerformances
                .Where(p => p.Status == PerformanceStatus.Live)
                .OrderBy(p => p.StartTimeUtc)
                .ToList();

            var upcomingPerformances = projectedPerformances
                .Where(p => p.Status == PerformanceStatus.Upcoming)
                .OrderBy(p => p.StartTimeUtc)
                .Take(6)
                .ToList();

            var rawRecordings = await _context.PerformanceRecordings
                .AsNoTracking()
                .Include(r => r.Performance)
                .Include(r => r.UploadedByUser)
                .Where(r =>
                    r.ModerationStatus == ModerationStatus.Approved &&
                    r.Performance != null &&
                    r.Performance.ModerationStatus == ModerationStatus.Approved &&
                    r.Performance.OriginalPerformanceId == null)
                .OrderByDescending(r => r.UploadedAtUtc)
                .Take(4)
                .ToListAsync();

            var vm = new HomeIndexViewModel
            {
                LivePerformances = livePerformances,
                UpcomingPerformances = upcomingPerformances,
                RecentRecordings = rawRecordings
                    .Select(r => RecordingsController.MapToItemViewModel(r, canModerate: false, canDelete: false))
                    .ToList(),
                ApprovedPerformancesCount = projectedPerformances.Count,
                ApprovedArtistsCount = await _context.Artists.CountAsync(a =>
                    a.ModerationStatus == ModerationStatus.Approved && a.OriginalArtistId == null),
                ApprovedVenuesCount = await _context.Venues.CountAsync(v =>
                    v.ModerationStatus == ModerationStatus.Approved && v.OriginalVenueId == null),
                ApprovedRecordingsCount = await _context.PerformanceRecordings.CountAsync(r =>
                    r.ModerationStatus == ModerationStatus.Approved)
            };

            return View(vm);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}