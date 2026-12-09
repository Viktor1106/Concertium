using Concertium.Data;
using Concertium.ViewModels.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Concertium.Controllers
{
    [Authorize(Roles = "Admin")]
    public class UsersController : Controller
    {
        private static readonly HashSet<string> ManageableRoles = new(StringComparer.Ordinal)
        {
            "Admin",
            "Moderator"
        };

        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;

        public UsersController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager)
        {
            _context = context;
            _userManager = userManager;
            _roleManager = roleManager;
        }

        // GET: /Users
        [HttpGet]
        public async Task<IActionResult> Index(string? searchQuery, string? roleFilter)
        {
            var query = _userManager.Users.AsNoTracking().AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchQuery))
            {
                string term = searchQuery.Trim();
                query = query.Where(u =>
                    (u.UserName != null && u.UserName.Contains(term)) ||
                    (u.Email != null && u.Email.Contains(term)));
            }

            var users = await query
                .OrderBy(u => u.UserName)
                .ToListAsync();

            var adminIds = (await _userManager.GetUsersInRoleAsync("Admin"))
                .Select(u => u.Id)
                .ToHashSet();

            var moderatorIds = (await _userManager.GetUsersInRoleAsync("Moderator"))
                .Select(u => u.Id)
                .ToHashSet();

            var verifiedArtists = await _context.Artists
                .AsNoTracking()
                .Where(a => a.OriginalArtistId == null && a.UserProfile != null)
                .OrderBy(a => a.Name)
                .Select(a => new { UserId = a.UserProfile!.Id, a.Id, a.Name })
                .ToListAsync();

            var verifiedArtistsByUserId = verifiedArtists.ToLookup(
                a => a.UserId,
                a => new UserArtistBadgeViewModel { Id = a.Id, Name = a.Name });

            var items = users
                .Select(u => new UserRoleItemViewModel
                {
                    Id = u.Id,
                    UserName = u.UserName ?? "(no username)",
                    Email = u.Email ?? string.Empty,
                    IsAdmin = adminIds.Contains(u.Id),
                    IsModerator = moderatorIds.Contains(u.Id),
                    VerifiedArtists = verifiedArtistsByUserId[u.Id].ToList()
                })
                .Where(item => roleFilter switch
                {
                    "Admin" => item.IsAdmin,
                    "Moderator" => item.IsModerator,
                    "Artist" => item.IsVerifiedArtist,
                    "User" => !item.IsAdmin && !item.IsModerator && !item.IsVerifiedArtist,
                    _ => true
                })
                .OrderByDescending(u => u.IsAdmin)
                .ThenByDescending(u => u.IsModerator)
                .ThenBy(u => u.UserName)
                .ToList();

            var vm = new IndexUsersViewModel
            {
                Users = items,
                SearchQuery = searchQuery,
                RoleFilter = roleFilter,
                CurrentUserId = _userManager.GetUserId(User) ?? string.Empty
            };

            return View(vm);
        }

        // POST: /Users/ToggleRole
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleRole(string userId, string roleName)
        {
            if (string.IsNullOrWhiteSpace(userId) || !ManageableRoles.Contains(roleName))
            {
                return BadRequest();
            }

            var targetUser = await _userManager.FindByIdAsync(userId);
            if (targetUser == null)
            {
                return NotFound();
            }

            if (!await _roleManager.RoleExistsAsync(roleName))
            {
                await _roleManager.CreateAsync(new IdentityRole(roleName));
            }

            bool currentlyInRole = await _userManager.IsInRoleAsync(targetUser, roleName);

            if (currentlyInRole)
            {
                if (roleName == "Admin")
                {
                    var currentUserId = _userManager.GetUserId(User);
                    if (targetUser.Id == currentUserId)
                    {
                        TempData["StatusMessage"] = "You cannot revoke your own Admin role.";
                        return RedirectToAction(nameof(Index));
                    }

                    var admins = await _userManager.GetUsersInRoleAsync("Admin");
                    if (admins.Count <= 1)
                    {
                        TempData["StatusMessage"] = "At least one Admin account must remain in the system.";
                        return RedirectToAction(nameof(Index));
                    }
                }

                await _userManager.RemoveFromRoleAsync(targetUser, roleName);
                TempData["StatusMessage"] = $"Removed '{roleName}' role from {targetUser.UserName}.";
            }
            else
            {
                await _userManager.AddToRoleAsync(targetUser, roleName);
                TempData["StatusMessage"] = $"Granted '{roleName}' role to {targetUser.UserName}.";
            }

            return RedirectToAction(nameof(Index));
        }
    }
}