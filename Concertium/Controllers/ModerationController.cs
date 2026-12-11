using Concertium.Data;
using Concertium.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Concertium.Controllers
{
    [Authorize(Roles = "Admin,Moderator")]
    public class ModerationController : Controller
    {
        private readonly IModerationService _moderationService;

        public ModerationController(IModerationService moderationService)
        {
            _moderationService = moderationService;
        }

        // GET: /Moderation
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var vm = await _moderationService.GetHubAsync(User.IsInRole("Admin"));
            return View(vm);
        }
    }
}