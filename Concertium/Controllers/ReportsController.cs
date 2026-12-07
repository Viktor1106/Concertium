using Concertium.Data;
using Concertium.Models;
using Concertium.ViewModels.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Concertium.Controllers
{
    [Authorize]
    public class ReportsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public ReportsController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        private bool CanModerate() => User.IsInRole("Admin") || User.IsInRole("Moderator");

        // GET: /Reports (Moderation Queue)
        [HttpGet]
        [Authorize(Roles = "Admin,Moderator")]
        public async Task<IActionResult> Index(ReportStatus? statusFilter, ReportTargetType? targetTypeFilter)
        {
            var query = _context.Reports
                .AsNoTracking()
                .Include(r => r.Performance)
                .Include(r => r.Artist)
                .Include(r => r.Venue)
                .Include(r => r.Recording)
                .Include(r => r.ReporterUser)
                .Include(r => r.ResolvedByUser)
                .AsQueryable();

            if (statusFilter.HasValue)
            {
                query = query.Where(r => r.Status == statusFilter.Value);
            }

            if (targetTypeFilter.HasValue)
            {
                query = query.Where(r => r.TargetType == targetTypeFilter.Value);
            }

            var rawReports = await query
                .OrderBy(r => r.Status == ReportStatus.Open ? 0 : 1)
                .ThenByDescending(r => r.CreatedAtUtc)
                .ToListAsync();

            var items = rawReports.Select(r =>
            {
                var (exists, controller, action, routeId) = ResolveTargetNavigation(r);
                return new ReportListItemViewModel
                {
                    Id = r.Id,
                    TargetType = r.TargetType,
                    TargetTitle = r.TargetSnapshotTitle,
                    TargetStillExists = exists,
                    TargetController = controller,
                    TargetAction = action,
                    TargetRouteId = routeId,
                    Reason = r.Reason,
                    Description = r.Description,
                    Status = r.Status,
                    CreatedAtUtc = r.CreatedAtUtc,
                    ReporterUserName = r.ReporterUser?.UserName ?? "Community Member",
                    ModeratorNote = r.ModeratorNote,
                    ResolvedAtUtc = r.ResolvedAtUtc,
                    ResolvedByUserName = r.ResolvedByUser?.UserName
                };
            }).ToList();

            return View(new IndexReportsViewModel
            {
                Reports = items,
                StatusFilter = statusFilter,
                TargetTypeFilter = targetTypeFilter
            });
        }

        // GET: /Reports/Create?targetType=Performance&targetId=5
        [HttpGet]
        public async Task<IActionResult> Create(ReportTargetType targetType, int targetId, string? returnUrl)
        {
            string? targetTitle = await ResolveTargetTitleAsync(targetType, targetId, CanModerate());
            if (targetTitle == null)
            {
                return NotFound();
            }

            var currentUserId = _userManager.GetUserId(User);
            if (currentUserId != null && await HasOpenDuplicateReportAsync(currentUserId, targetType, targetId))
            {
                TempData["StatusMessage"] = "You already have an open report for this item.";
                return RedirectToTargetOrReturnUrl(returnUrl, targetType, targetId);
            }

            var vm = new CreateReportViewModel
            {
                TargetType = targetType,
                TargetId = targetId,
                TargetTitle = targetTitle,
                ReturnUrl = returnUrl
            };

            return View(vm);
        }

        // POST: /Reports/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(CreateReportViewModel model)
        {
            string? targetTitle = await ResolveTargetTitleAsync(model.TargetType, model.TargetId, CanModerate());
            if (targetTitle == null)
            {
                return NotFound();
            }

            var currentUserId = _userManager.GetUserId(User);
            if (currentUserId != null && await HasOpenDuplicateReportAsync(currentUserId, model.TargetType, model.TargetId))
            {
                TempData["StatusMessage"] = "You already have an open report for this item.";
                return RedirectToTargetOrReturnUrl(model.ReturnUrl, model.TargetType, model.TargetId);
            }

            if (!ModelState.IsValid)
            {
                model.TargetTitle = targetTitle;
                return View(model);
            }

            var report = new Report
            {
                TargetType = model.TargetType,
                TargetSnapshotTitle = targetTitle,
                PerformanceId = model.TargetType == ReportTargetType.Performance ? model.TargetId : null,
                ArtistId = model.TargetType == ReportTargetType.Artist ? model.TargetId : null,
                VenueId = model.TargetType == ReportTargetType.Venue ? model.TargetId : null,
                RecordingId = model.TargetType == ReportTargetType.Recording ? model.TargetId : null,
                Reason = model.Reason,
                Description = model.Description.Trim(),
                Status = ReportStatus.Open,
                CreatedAtUtc = DateTime.UtcNow,
                ReporterUserId = currentUserId
            };

            _context.Reports.Add(report);
            await _context.SaveChangesAsync();

            TempData["StatusMessage"] = "Thank you. Your report has been submitted for moderation review.";
            return RedirectToTargetOrReturnUrl(model.ReturnUrl, model.TargetType, model.TargetId);
        }

        // POST: /Reports/UpdateStatus
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,Moderator")]
        public async Task<IActionResult> UpdateStatus(
            int id,
            ReportStatus newStatus,
            string? moderatorNote,
            ReportStatus? statusFilter,
            ReportTargetType? targetTypeFilter)
        {
            var report = await _context.Reports.FindAsync(id);
            if (report == null)
            {
                return NotFound();
            }

            report.Status = newStatus;
            report.ModeratorNote = string.IsNullOrWhiteSpace(moderatorNote) ? null : moderatorNote.Trim();
            report.ResolvedAtUtc = newStatus == ReportStatus.Open ? null : DateTime.UtcNow;
            report.ResolvedByUserId = newStatus == ReportStatus.Open ? null : _userManager.GetUserId(User);

            await _context.SaveChangesAsync();

            TempData["StatusMessage"] = $"Report #{report.Id} marked as {newStatus}.";
            return RedirectToAction(nameof(Index), new { statusFilter, targetTypeFilter });
        }

        private async Task<string?> ResolveTargetTitleAsync(ReportTargetType targetType, int targetId, bool canModerate)
        {
            switch (targetType)
            {
                case ReportTargetType.Performance:
                    var perf = await _context.Performances
                        .AsNoTracking()
                        .FirstOrDefaultAsync(p => p.Id == targetId && p.OriginalPerformanceId == null);
                    if (perf == null || (!canModerate && perf.ModerationStatus != ModerationStatus.Approved))
                        return null;
                    return perf.Title;

                case ReportTargetType.Artist:
                    var artist = await _context.Artists
                        .AsNoTracking()
                        .FirstOrDefaultAsync(a => a.Id == targetId && a.OriginalArtistId == null);
                    if (artist == null || (!canModerate && artist.ModerationStatus != ModerationStatus.Approved))
                        return null;
                    return artist.Name;

                case ReportTargetType.Venue:
                    var venue = await _context.Venues
                        .AsNoTracking()
                        .FirstOrDefaultAsync(v => v.Id == targetId && v.OriginalVenueId == null);
                    if (venue == null || (!canModerate && venue.ModerationStatus != ModerationStatus.Approved))
                        return null;
                    return $"{venue.Name} ({venue.City})";

                case ReportTargetType.Recording:
                    var rec = await _context.PerformanceRecordings
                        .AsNoTracking()
                        .Include(r => r.Performance)
                        .FirstOrDefaultAsync(r => r.Id == targetId);
                    if (rec == null || (!canModerate && rec.ModerationStatus != ModerationStatus.Approved))
                        return null;
                    return rec.Performance != null ? $"{rec.Title} [{rec.Performance.Title}]" : rec.Title;

                default:
                    return null;
            }
        }

        private async Task<bool> HasOpenDuplicateReportAsync(string userId, ReportTargetType targetType, int targetId)
        {
            return await _context.Reports.AnyAsync(r =>
                r.ReporterUserId == userId &&
                r.Status == ReportStatus.Open &&
                r.TargetType == targetType &&
                ((targetType == ReportTargetType.Performance && r.PerformanceId == targetId) ||
                 (targetType == ReportTargetType.Artist && r.ArtistId == targetId) ||
                 (targetType == ReportTargetType.Venue && r.VenueId == targetId) ||
                 (targetType == ReportTargetType.Recording && r.RecordingId == targetId)));
        }

        private static (bool Exists, string? Controller, string? Action, int? RouteId) ResolveTargetNavigation(Report r)
        {
            return r.TargetType switch
            {
                ReportTargetType.Performance when r.Performance != null =>
                    (true, "Performances", "Details", r.Performance.Id),
                ReportTargetType.Artist when r.Artist != null =>
                    (true, "Artists", "Details", r.Artist.Id),
                ReportTargetType.Venue when r.Venue != null =>
                    (true, "Venues", "Details", r.Venue.Id),
                ReportTargetType.Recording when r.Recording != null =>
                    (true, "Performances", "Details", r.Recording.PerformanceId),
                _ => (false, null, null, null)
            };
        }

        private IActionResult RedirectToTargetOrReturnUrl(string? returnUrl, ReportTargetType targetType, int targetId)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return targetType switch
            {
                ReportTargetType.Performance => RedirectToAction("Details", "Performances", new { id = targetId }),
                ReportTargetType.Artist => RedirectToAction("Details", "Artists", new { id = targetId }),
                ReportTargetType.Venue => RedirectToAction("Details", "Venues", new { id = targetId }),
                _ => RedirectToAction("Index", "Performances")
            };
        }
    }
}