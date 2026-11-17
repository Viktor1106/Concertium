using Concertium.Data;
using Concertium.Models;
using Concertium.ViewModels.Artists;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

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

    // GET: ARTISTS
    public async Task<IActionResult> Index()    
    {
        return View(await _context.Artists.Include(a => a.UserProfile).ToListAsync());
    }

    // GET: ARTISTS/Details/5
    public async Task<IActionResult> Details(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var artist = await _context.Artists
            .FirstOrDefaultAsync(m => m.Id == id);
        if (artist == null)
        {
            return NotFound();
        }

        return View(artist);
    }

    // GET: ARTISTS/Create
    [Authorize]
    public async Task<IActionResult> Create()
    {
        var model = new CreateArtistViewModel();
        await PopulateUsersDropdownAsync(model);
        return View(model);
    }

    // POST: ARTISTS/Create
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize]
    public async Task<IActionResult> Create(CreateArtistViewModel model)
    {
        ApplicationUser? linkedUser = null;

        if (!string.IsNullOrEmpty(model.UserId))
        {
            linkedUser = await _userManager.FindByIdAsync(model.UserId);
            if (linkedUser == null)
            {
                ModelState.AddModelError(nameof(model.UserId), "Обраного користувача не знайдено.");
            }
            else
            {
                bool userAlreadyLinked = await _context.Artists
                    .IgnoreQueryFilters()
                    .AnyAsync(a => a.UserProfile != null && a.UserProfile.Id == model.UserId);

                if (userAlreadyLinked)
                {
                    ModelState.AddModelError(nameof(model.UserId), "Цей користувач вже прив'язаний до іншого виконавця.");
                }
            }
        }

        if (!ModelState.IsValid)
        {
            await PopulateUsersDropdownAsync(model);
            return View(model);
        }

        var artist = new Artist
        {
            Name = model.Name,
            Bio = model.Bio ?? string.Empty,
            UserProfile = linkedUser,
            ModerationStatus = ModerationStatus.Pending //
        };

        _context.Artists.Add(artist);
        await _context.SaveChangesAsync();

        if (linkedUser != null)
        {
            var existingClaims = await _userManager.GetClaimsAsync(linkedUser);
            if (!existingClaims.Any(c => c.Type == "ArtistStatus" && c.Value == "Verified"))
            {
                await _userManager.AddClaimAsync(linkedUser, new Claim("ArtistStatus", "Verified"));
            }
        }


        return RedirectToAction(nameof(Index));
    }

    // GET: ARTISTS/Edit/5
    public async Task<IActionResult> Edit(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var artist = await _context.Artists.FindAsync(id);
        if (artist == null)
        {
            return NotFound();
        }
        return View(artist);
    }

    // POST: ARTISTS/Edit/5
    // To protect from overposting attacks, enable the specific properties you want to bind to.
    // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int? id, [Bind("Id,UserProfile,Name,Bio,ModerationStatus")] Artist artist)
    {
        if (id != artist.Id)
        {
            return NotFound();
        }

        if (ModelState.IsValid)
        {
            try
            {
                _context.Update(artist);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!ArtistExists(artist.Id))
                {
                    return NotFound();
                }
                else
                {
                    throw;
                }
            }
            return RedirectToAction(nameof(Index));
        }
        return View(artist);
    }

    // GET: ARTISTS/Delete/5
    public async Task<IActionResult> Delete(int? id)
    {
        if (id == null)
        {
            return NotFound();
        }

        var artist = await _context.Artists
            .FirstOrDefaultAsync(m => m.Id == id);
        if (artist == null)
        {
            return NotFound();
        }

        return View(artist);
    }

    // POST: ARTISTS/Delete/5
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int? id)
    {
        var artist = await _context.Artists.FindAsync(id);
        if (artist != null)
        {
            _context.Artists.Remove(artist);
        }

        await _context.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    private bool ArtistExists(int? id)
    {
        return _context.Artists.Any(e => e.Id == id);
    }

    //private async Task<bool> IsModeratorAsync()
    //{
    //    var authResult = await _authorizationService.AuthorizeAsync(User, "CanModerateContent");
    //    return authResult.Succeeded;
    //}

    private async Task PopulateUsersDropdownAsync(CreateArtistViewModel model)
    {

        model.AvailableUsers = await _userManager.Users
            .OrderBy(u => u.Email)
            .Select(u => new SelectListItem
            {
                Value = u.Id,
                Text = $"{u.UserName}"
            })
            .ToListAsync();
    }
}
