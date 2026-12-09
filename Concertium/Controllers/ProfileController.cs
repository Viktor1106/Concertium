using Concertium.Data;
using Concertium.Helpers;
using Concertium.Models;
using Concertium.ViewModels.Profile;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Concertium.Controllers
{
    [Authorize]
    public class ProfileController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public ProfileController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: /Profile
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return Challenge();
            }

            DateTime utcNow = DateTime.UtcNow;
            var roles = await _userManager.GetRolesAsync(user);

            var ownedArtists = await _context.Artists
                .AsNoTracking()
                .Where(a => a.OriginalArtistId == null && a.UserProfile != null && a.UserProfile.Id == user.Id)
                .OrderBy(a => a.Name)
                .Select(a => new OwnedArtistSummaryViewModel
                {
                    Id = a.Id,
                    Name = a.Name,
                    ModerationStatus = a.ModerationStatus,
                    PerformanceCount = a.Performances.Count(p => p.OriginalPerformanceId == null)
                })
                .ToListAsync();

            var ownedArtistIds = ownedArtists.Select(a => a.Id).ToList();

            var myClaims = await _context.ArtistClaims
                .AsNoTracking()
                .Include(c => c.Artist)
                .Where(c => c.ClaimantUserId == user.Id)
                .OrderByDescending(c => c.CreatedAtUtc)
                .Select(c => new ArtistClaimItemViewModel
                {
                    Id = c.Id,
                    ArtistId = c.ArtistId,
                    ArtistName = c.Artist != null ? c.Artist.Name : "Unknown Artist",
                    VerificationNote = c.VerificationNote,
                    Status = c.Status,
                    CreatedAtUtc = c.CreatedAtUtc,
                    ReviewerNote = c.ReviewerNote
                })
                .ToListAsync();

            var rawPerformances = ownedArtistIds.Count == 0
                ? new List<Performance>()
                : await _context.Performances
                    .AsNoTracking()
                    .Where(p =>
                        p.OriginalPerformanceId == null &&
                        p.Artists.Any(a => ownedArtistIds.Contains(a.Id)))
                    .OrderByDescending(p => p.StartTimeUtc)
                    .ToListAsync();

            var artistPerformances = rawPerformances
                .Select(p => new UserPerformanceSummaryViewModel
                {
                    Id = p.Id,
                    Title = p.Title,
                    StartTimeUtc = p.StartTimeUtc,
                    Format = p.Format,
                    Status = PerformanceStatusHelper.GetStatus(p.StartTimeUtc, p.EndTimeUtc, utcNow),
                    ModerationStatus = p.ModerationStatus
                })
                .ToList();

            var myRecordings = await _context.PerformanceRecordings
                .AsNoTracking()
                .Include(r => r.Performance)
                .Where(r => r.UploadedByUserId == user.Id)
                .OrderByDescending(r => r.UploadedAtUtc)
                .Select(r => new UserRecordingSummaryViewModel
                {
                    Id = r.Id,
                    PerformanceId = r.PerformanceId,
                    PerformanceTitle = r.Performance != null ? r.Performance.Title : "Performance",
                    Title = r.Title,
                    MediaType = r.MediaType,
                    UploadedAtUtc = r.UploadedAtUtc,
                    ModerationStatus = r.ModerationStatus
                })
                .ToListAsync();

            var myReports = await _context.Reports
                .AsNoTracking()
                .Where(r => r.ReporterUserId == user.Id)
                .OrderByDescending(r => r.CreatedAtUtc)
                .Select(r => new UserReportSummaryViewModel
                {
                    Id = r.Id,
                    TargetType = r.TargetType,
                    TargetTitle = r.TargetSnapshotTitle,
                    Reason = r.Reason,
                    Status = r.Status,
                    CreatedAtUtc = r.CreatedAtUtc,
                    ModeratorNote = r.ModeratorNote
                })
                .ToListAsync();

            var vm = new ProfileDashboardViewModel
            {
                UserName = user.UserName ?? string.Empty,
                Email = user.Email ?? string.Empty,
                Roles = roles,
                OwnedArtists = ownedArtists,
                MyClaims = myClaims,
                ArtistPerformances = artistPerformances,
                MyRecordings = myRecordings,
                MyReports = myReports
            };

            return View(vm);
        }

        // GET: /Profile/ClaimArtist/5
        [HttpGet]
        public async Task<IActionResult> ClaimArtist(int id)
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null)
            {
                return Challenge();
            }

            var artist = await _context.Artists
                .AsNoTracking()
                .Include(a => a.UserProfile)
                .FirstOrDefaultAsync(a =>
                    a.Id == id &&
                    a.OriginalArtistId == null &&
                    a.ModerationStatus == ModerationStatus.Approved);

            if (artist == null)
            {
                return NotFound();
            }

            if (artist.UserProfile != null)
            {
                TempData["StatusMessage"] = "This artist profile is already linked to a user account.";
                return RedirectToAction("Details", "Artists", new { id });
            }

            bool alreadyPending = await _context.ArtistClaims.AnyAsync(c =>
                c.ArtistId == id &&
                c.ClaimantUserId == userId &&
                c.Status == ModerationStatus.Pending);

            if (alreadyPending)
            {
                TempData["StatusMessage"] = "You already have a pending ownership claim for this artist.";
                return RedirectToAction("Details", "Artists", new { id });
            }

            return View(new CreateArtistClaimViewModel
            {
                ArtistId = artist.Id,
                ArtistName = artist.Name
            });
        }

        // POST: /Profile/ClaimArtist
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ClaimArtist(CreateArtistClaimViewModel model)
        {
            var userId = _userManager.GetUserId(User);
            if (userId == null)
            {
                return Challenge();
            }

            var artist = await _context.Artists
                .AsNoTracking()
                .Include(a => a.UserProfile)
                .FirstOrDefaultAsync(a =>
                    a.Id == model.ArtistId &&
                    a.OriginalArtistId == null &&
                    a.ModerationStatus == ModerationStatus.Approved);

            if (artist == null)
            {
                return NotFound();
            }

            if (artist.UserProfile != null)
            {
                TempData["StatusMessage"] = "This artist profile is already linked to a user account.";
                return RedirectToAction("Details", "Artists", new { id = model.ArtistId });
            }

            bool alreadyPending = await _context.ArtistClaims.AnyAsync(c =>
                c.ArtistId == model.ArtistId &&
                c.ClaimantUserId == userId &&
                c.Status == ModerationStatus.Pending);

            if (alreadyPending)
            {
                TempData["StatusMessage"] = "You already have a pending ownership claim for this artist.";
                return RedirectToAction("Details", "Artists", new { id = model.ArtistId });
            }

            if (!ModelState.IsValid)
            {
                model.ArtistName = artist.Name;
                return View(model);
            }

            var claim = new ArtistClaim
            {
                ArtistId = artist.Id,
                ClaimantUserId = userId,
                VerificationNote = model.VerificationNote.Trim(),
                Status = ModerationStatus.Pending,
                CreatedAtUtc = DateTime.UtcNow
            };

            _context.ArtistClaims.Add(claim);
            await _context.SaveChangesAsync();

            TempData["StatusMessage"] = "Your artist ownership claim has been submitted for moderation review.";
            return RedirectToAction("Details", "Artists", new { id = artist.Id });
        }

        // GET: /Profile/ClaimsQueue (Moderators / Admins)
        [HttpGet]
        [Authorize(Roles = "Admin,Moderator")]
        public async Task<IActionResult> ClaimsQueue(ModerationStatus? statusFilter)
        {
            var query = _context.ArtistClaims
                .AsNoTracking()
                .Include(c => c.Artist)
                .Include(c => c.ClaimantUser)
                .AsQueryable();

            if (statusFilter.HasValue)
            {
                query = query.Where(c => c.Status == statusFilter.Value);
            }

            var claims = await query
                .OrderBy(c => c.Status == ModerationStatus.Pending ? 0 : 1)
                .ThenByDescending(c => c.CreatedAtUtc)
                .Select(c => new ArtistClaimItemViewModel
                {
                    Id = c.Id,
                    ArtistId = c.ArtistId,
                    ArtistName = c.Artist != null ? c.Artist.Name : "Unknown Artist",
                    ClaimantUserName = c.ClaimantUser != null ? (c.ClaimantUser.UserName ?? c.ClaimantUser.Email ?? "User") : "User",
                    VerificationNote = c.VerificationNote,
                    Status = c.Status,
                    CreatedAtUtc = c.CreatedAtUtc,
                    ReviewerNote = c.ReviewerNote
                })
                .ToListAsync();

            ViewBag.StatusFilter = statusFilter;
            return View(claims);
        }

        // POST: /Profile/ReviewClaim
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,Moderator")]
        public async Task<IActionResult> ReviewClaim(
            int id,
            ModerationStatus decision,
            string? reviewerNote,
            ModerationStatus? statusFilter)
        {
            var claim = await _context.ArtistClaims
                .Include(c => c.Artist!)
                    .ThenInclude(a => a.UserProfile)
                .Include(c => c.ClaimantUser)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (claim == null || claim.Artist == null)
            {
                return NotFound();
            }

            claim.ReviewerNote = string.IsNullOrWhiteSpace(reviewerNote) ? null : reviewerNote.Trim();
            claim.ReviewedAtUtc = DateTime.UtcNow;

            if (decision == ModerationStatus.Approved)
            {
                claim.Status = ModerationStatus.Approved;
                claim.Artist.UserProfile = claim.ClaimantUser;

                // Automatically reject any competing pending claims for the same artist
                var otherPendingClaims = await _context.ArtistClaims
                    .Where(c => c.ArtistId == claim.ArtistId && c.Id != claim.Id && c.Status == ModerationStatus.Pending)
                    .ToListAsync();

                foreach (var other in otherPendingClaims)
                {
                    other.Status = ModerationStatus.Rejected;
                    other.ReviewerNote = "Another ownership claim for this artist was approved.";
                    other.ReviewedAtUtc = DateTime.UtcNow;
                }

                TempData["StatusMessage"] = $"Artist '{claim.Artist.Name}' is now linked to {claim.ClaimantUser?.UserName}.";
            }
            else
            {
                claim.Status = ModerationStatus.Rejected;
                TempData["StatusMessage"] = $"Claim for '{claim.Artist.Name}' rejected.";
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(ClaimsQueue), new { statusFilter });
        }
    }
}