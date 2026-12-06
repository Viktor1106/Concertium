using Concertium.Data;
using Concertium.Helpers;
using Concertium.Models;
using Concertium.ViewModels.Artists;
using Concertium.ViewModels.Performances;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

public class ArtistsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IAuthorizationService _authorizationService;

    public ArtistsController(ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IAuthorizationService authorizationService)
    {
        _context = context;
        _userManager = userManager;
        _authorizationService = authorizationService;
    }

    private bool CanModerate() => User.IsInRole("Admin") || User.IsInRole("Moderator");

    // GET: ARTISTS
    public async Task<IActionResult> Index()
    {
        bool canModerate = CanModerate();

        var query = _context.Artists
            .Include(a => a.UserProfile)
            .Include(a => a.OriginalArtist)
            .AsQueryable();

        // Public users and listeners only see approved artists
        if (!canModerate)
        {
            query = query.Where(a => a.ModerationStatus == ModerationStatus.Approved);
        }

        var vm = new IndexArtistViewModel
        {
            Artists = await query.ToListAsync(),
            IsMod = canModerate
        };
        return View(vm);
    }

    // GET: ARTISTS/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var artist = await _context.Artists
            .AsNoTracking()
            .Include(a => a.UserProfile)
            .FirstOrDefaultAsync(m => m.Id == id);

        // Do not open Details page for listener edit suggestions
        if (artist == null || artist.OriginalArtistId != null)
        {
            return NotFound();
        }

        bool canModerate = CanModerate();

        // Prevent non-moderators from viewing pending/rejected records via direct URL
        if (!canModerate && artist.ModerationStatus != ModerationStatus.Approved)
        {
            return NotFound();
        }

        DateTime utcNow = DateTime.UtcNow;

        var rawPerformances = await _context.Performances
            .AsNoTracking()
            .Where(p =>
                p.ModerationStatus == ModerationStatus.Approved &&
                p.OriginalPerformanceId == null &&
                p.Artists.Any(a => a.Id == artist.Id))
            .Select(p => new
            {
                p.Id,
                p.Title,
                p.Format,
                p.StartTimeUtc,
                p.EndTimeUtc,
                p.VenueId,
                VenueName = p.Venue != null ? p.Venue.Name : null,
                VenueCity = p.Venue != null ? p.Venue.City : null,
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
                VenueId = p.VenueId,
                VenueName = p.VenueName,
                VenueCity = p.VenueCity,
                StreamUrl = p.StreamUrl,
                Artists = p.Artists
            })
            .OrderBy(p => p.Status == PerformanceStatus.Completed)
            .ThenBy(p => p.Status == PerformanceStatus.Completed ? -p.StartTimeUtc.Ticks : p.StartTimeUtc.Ticks)
            .ToList();

        var vm = new DetailsArtistViewModel
        {
            Id = artist.Id,
            Name = artist.Name,
            Bio = artist.Bio,
            IsArtistOwner = IsArtistOwner(artist),
            IsMod = canModerate,
            ModerationStatus = canModerate ? artist.ModerationStatus : null,
            LinkedUserName = canModerate && artist.UserProfile != null
                ? $"{artist.UserProfile.UserName} ({artist.UserProfile.Email})"
                : null,
            Performances = performances
        };

        return View(vm);
    }

    // GET: /Artists/Create
    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var model = new CreateArtistViewModel
        {
            ModerationStatus = ModerationStatus.Approved
        };

        if (CanModerate())
        {
            await PopulateUsersDropdownAsync(model);
        }

        return View(model);
    }

    // POST: /Artists/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateArtistViewModel model)
    {
        bool canModerate = CanModerate();

        // Prevent regular users from overposting restricted fields
        if (!canModerate)
        {
            model.UserId = null;
            model.ModerationStatus = ModerationStatus.Pending;
        }

        ApplicationUser? linkedUser = null;

        if (canModerate && !string.IsNullOrEmpty(model.UserId))
        {
            linkedUser = await _userManager.FindByIdAsync(model.UserId);
            if (linkedUser == null)
            {
                ModelState.AddModelError(nameof(model.UserId), "The selected user was not found.");
            }
            else
            {
                bool userAlreadyLinked = await _context.Artists
                    .AnyAsync(a => a.UserProfile != null && a.UserProfile.Id == model.UserId);

                if (userAlreadyLinked)
                {
                    ModelState.AddModelError(nameof(model.UserId), "This user is already linked to another artist.");
                }
            }
        }

        if (!ModelState.IsValid)
        {
            if (canModerate)
            {
                await PopulateUsersDropdownAsync(model);
            }
            return View(model);
        }

        var artist = new Artist
        {
            Name = model.Name,
            Bio = model.Bio ?? string.Empty,
            UserProfile = linkedUser,
            ModerationStatus = canModerate ? model.ModerationStatus : ModerationStatus.Pending
        };

        _context.Artists.Add(artist);
        await _context.SaveChangesAsync();

        if (linkedUser != null && !await _userManager.IsInRoleAsync(linkedUser, "Artist"))
        {
            await _userManager.AddToRoleAsync(linkedUser, "Artist");
        }

        TempData["StatusMessage"] = canModerate
            ? $"Artist created with status '{artist.ModerationStatus}'."
            : "Your artist suggestion has been submitted and is pending moderation.";

        return RedirectToAction(nameof(Index));
    }

    // GET: /Artists/Edit/5
    [HttpGet]
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var artist = await _context.Artists
            .IgnoreQueryFilters()
            .Include(a => a.UserProfile)
            .Include(a => a.OriginalArtist)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (artist == null)
        {
            return NotFound();
        }

        bool canModerate = CanModerate();

        // Listeners can only propose edits to approved, live artists
        if (!canModerate && (artist.OriginalArtistId != null || artist.ModerationStatus != ModerationStatus.Approved))
        {
            return NotFound();
        }

        var model = new EditArtistViewModel
        {
            Id = artist.Id,
            Name = artist.Name,
            Bio = artist.Bio,
            UserId = artist.UserProfile?.Id,
            ModerationStatus = artist.ModerationStatus ?? ModerationStatus.Pending,
            IsMod = canModerate,
            OriginalArtistId = artist.OriginalArtistId,
            OriginalArtistName = artist.OriginalArtist?.Name
        };

        if (canModerate && artist.OriginalArtistId == null)
        {
            await PopulateUsersDropdownAsync(model, artist.UserProfile?.Id);
        }

        return View(model);
    }

    // POST: /Artists/Edit/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize]
    public async Task<IActionResult> Edit(int id, EditArtistViewModel model)
    {
        if (id != model.Id)
        {
            return NotFound();
        }

        var artist = await _context.Artists
            .Include(a => a.UserProfile)
            .Include(a => a.OriginalArtist)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (artist == null)
        {
            return NotFound();
        }

        bool canModerate = CanModerate();
        if (!CanEditArtist(artist, canModerate))
        {
            return NotFound();
        }

        if (artist.OriginalArtistId != null)
        {
            return await SaveEditSuggestionAsync(artist, model);
        }

        ApplicationUser? selectedUser = canModerate
            ? await ValidateAndResolveLinkedUserAsync(model.UserId)
            : null;

        if (!ModelState.IsValid)
        {
            await PrepareEditViewModelAsync(model, artist, canModerate);
            return View(model);
        }

        if (canModerate || IsArtistOwner(artist))
        {
            await ApplyDirectArtistUpdateAsync(artist, model, selectedUser, canModerate);
            TempData["StatusMessage"] = "Artist updated successfully.";
        }
        else
        {
            CreatePendingEditSuggestion(artist.Id, model);
            TempData["StatusMessage"] = "Your suggested edits have been submitted and are pending moderation.";
        }

        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private static bool CanEditArtist(Artist artist, bool canModerate)
    {
        return canModerate || (artist.OriginalArtistId == null && artist.ModerationStatus == ModerationStatus.Approved);
    }

    private async Task<IActionResult> SaveEditSuggestionAsync(Artist suggestion, EditArtistViewModel model)
    {
        if (!ModelState.IsValid)
        {
            model.IsMod = true;
            model.OriginalArtistId = suggestion.OriginalArtistId;
            model.OriginalArtistName = suggestion.OriginalArtist?.Name;
            return View(nameof(Edit), model);
        }

        suggestion.Name = model.Name;
        suggestion.Bio = model.Bio ?? string.Empty;

        await _context.SaveChangesAsync();
        TempData["StatusMessage"] = "Suggested edit saved.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<ApplicationUser?> ValidateAndResolveLinkedUserAsync(string? userId)
    {
        if (string.IsNullOrEmpty(userId))
        {
            return null;
        }

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            ModelState.AddModelError(nameof(EditArtistViewModel.UserId), "The selected user was not found.");
        }

        return user;
    }

    private async Task PrepareEditViewModelAsync(EditArtistViewModel model, Artist artist, bool canModerate)
    {
        model.IsMod = canModerate;

        if (canModerate)
        {
            await PopulateUsersDropdownAsync(model);
        }
        else
        {
            model.ModerationStatus = artist.ModerationStatus ?? ModerationStatus.Pending;
        }
    }

    private async Task ApplyDirectArtistUpdateAsync(
        Artist artist,
        EditArtistViewModel model,
        ApplicationUser? selectedUser,
        bool canModerate)
    {
        artist.Name = model.Name;
        artist.Bio = model.Bio ?? string.Empty;

        if (!canModerate)
        {
            return;
        }

        artist.ModerationStatus = model.ModerationStatus;
        artist.UserProfile = selectedUser;

        if (selectedUser != null && !await _userManager.IsInRoleAsync(selectedUser, "Artist"))
        {
            await _userManager.AddToRoleAsync(selectedUser, "Artist");
        }
    }

    private void CreatePendingEditSuggestion(int originalArtistId, EditArtistViewModel model)
    {
        var proposedEdit = new Artist
        {
            Name = model.Name,
            Bio = model.Bio ?? string.Empty,
            ModerationStatus = ModerationStatus.Pending,
            OriginalArtistId = originalArtistId
        };

        _context.Artists.Add(proposedEdit);
    }

    // POST: /Artists/Approve
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Moderator")]
    public async Task<IActionResult> Approve(EditArtistViewModel model)
    {
        var suggestion = await _context.Artists
            .Include(a => a.OriginalArtist)
            .FirstOrDefaultAsync(a => a.Id == model.Id);

        if (suggestion == null || suggestion.OriginalArtist == null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            model.IsMod = true;
            model.OriginalArtistId = suggestion.OriginalArtistId;
            model.OriginalArtistName = suggestion.OriginalArtist.Name;
            return View("Edit", model);
        }

        // Update the original artist and delete the suggestion record
        suggestion.OriginalArtist.Name = model.Name;
        suggestion.OriginalArtist.Bio = model.Bio ?? string.Empty;

        _context.Artists.Remove(suggestion);
        await _context.SaveChangesAsync();

        TempData["StatusMessage"] = $"Changes applied to '{suggestion.OriginalArtist.Name}' and suggestion removed.";
        return RedirectToAction(nameof(Index));
    }

    // POST: /Artists/Reject
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Moderator")]
    public async Task<IActionResult> Reject(int id)
    {
        var suggestion = await _context.Artists
            .FirstOrDefaultAsync(a => a.Id == id);

        if (suggestion == null || suggestion.OriginalArtistId == null)
        {
            return NotFound();
        }

        _context.Artists.Remove(suggestion);
        await _context.SaveChangesAsync();

        TempData["StatusMessage"] = "Edit suggestion rejected and deleted.";
        return RedirectToAction(nameof(Index));
    }

    // GET: ARTISTS/Delete/5
    [Authorize(Roles = "Admin,Moderator")]
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var artist = await _context.Artists
            .FirstOrDefaultAsync(m => m.Id == id);

        // Do not open Delete page for listener edit suggestions
        if (artist == null || artist.OriginalArtistId != null)
        {
            return NotFound();
        }

        return View(artist);
    }

    // POST: ARTISTS/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin,Moderator")]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var artist = await _context.Artists.FindAsync(id);

        if (artist == null || artist.OriginalArtistId != null)
        {
            return NotFound();
        }

        _context.Artists.Remove(artist);
        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private bool ArtistExists(int? id)
    {
        return _context.Artists.Any(e => e.Id == id);
    }

    private async Task PopulateUsersDropdownAsync(CreateArtistViewModel model)
    {
        var linkedUserIds = await _context.Artists
            .IgnoreQueryFilters()
            .Where(a => a.UserProfile != null)
            .Select(a => a.UserProfile!.Id)
            .ToListAsync();

        model.AvailableUsers = await _userManager.Users
            .Where(u => !linkedUserIds.Contains(u.Id))
            .OrderBy(u => u.Email)
            .Select(u => new SelectListItem
            {
                Value = u.Id,
                Text = $"{u.UserName} ({u.Email})"
            })
            .ToListAsync();
    }

    private async Task PopulateUsersDropdownAsync(EditArtistViewModel model, string? currentUserId = null)
    {
        model.AvailableUsers = await _userManager.Users
            .OrderBy(u => u.Email)
            .Select(u => new SelectListItem
            {
                Value = u.Id,
                Text = $"{u.UserName} ({u.Email})"
            })
            .ToListAsync();
    }

    /// <summary>
    /// Check if the current user is the artist that's requested
    /// </summary>
    /// <param name="artist"></param>
    /// <returns></returns>
    private bool IsArtistOwner(Artist artist)
    {
        var currentUserId = _userManager.GetUserId(User);
        return currentUserId != null && artist.UserProfile?.Id == currentUserId;
    }
}