using Concertium.Data;
using Concertium.Models;
using Concertium.ViewModels.Moderation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Concertium.Controllers
{
    [Authorize(Roles = "Admin,Moderator")]
    public class ModerationController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ModerationController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: /Moderation
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var vm = new ModerationHubViewModel
            {
                PendingArtistsCount = await _context.Artists
                    .IgnoreQueryFilters()
                    .CountAsync(a => a.ModerationStatus == ModerationStatus.Pending),
                PendingVenuesCount = await _context.Venues
                    .IgnoreQueryFilters()
                    .CountAsync(v => v.ModerationStatus == ModerationStatus.Pending),
                PendingPerformancesCount = await _context.Performances
                    .IgnoreQueryFilters()
                    .CountAsync(p => p.ModerationStatus == ModerationStatus.Pending),
                PendingRecordingsCount = await _context.PerformanceRecordings
                    .CountAsync(r => r.ModerationStatus == ModerationStatus.Pending),
                TotalClaimsCount = await _context.ArtistClaims.CountAsync(),
                TotalReportsCount = await _context.Reports.CountAsync(),
                IsAdmin = User.IsInRole("Admin")
            };

            return View(vm);
        }
    }
}