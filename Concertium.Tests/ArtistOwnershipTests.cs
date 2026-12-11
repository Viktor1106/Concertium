using System.Security.Claims;
using Concertium.Controllers;
using Concertium.Data;
using Concertium.Models;
using Concertium.Services;
using Concertium.ViewModels.Artists;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Concertium.Tests
{
    public class ArtistOwnershipTests
    {
        private sealed class TestTempDataProvider : ITempDataProvider
        {
            public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();

            public void SaveTempData(HttpContext context, IDictionary<string, object> values)
            {
            }
        }

        [Fact]
        public async Task Edit_OwnerWithPersistedUserProfileId_UpdatesArtistWithoutSuggestion()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            await using var context = new ApplicationDbContext(options);
            context.Artists.Add(new Artist
            {
                Id = 1,
                Name = "Original Band",
                Bio = "Original bio",
                ModerationStatus = ModerationStatus.Approved,
                UserProfileId = "owner-user-id"
            });
            await context.SaveChangesAsync();

            var userManager = new UserManager<ApplicationUser>(
                new UserStore<ApplicationUser>(context),
                Options.Create(new IdentityOptions()),
                new PasswordHasher<ApplicationUser>(),
                new IUserValidator<ApplicationUser>[] { new UserValidator<ApplicationUser>() },
                new IPasswordValidator<ApplicationUser>[] { new PasswordValidator<ApplicationUser>() },
                new UpperInvariantLookupNormalizer(),
                new IdentityErrorDescriber(),
                null!,
                NullLogger<UserManager<ApplicationUser>>.Instance);

            var controller = new ArtistsController(context, userManager, null!, new ModerationService(context));
            var identity = new ClaimsIdentity(
                new[] { new Claim(ClaimTypes.NameIdentifier, "owner-user-id") },
                "TestAuth");
            var httpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(identity)
            };
            controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
            controller.TempData = new TempDataDictionary(httpContext, new TestTempDataProvider());

            var result = await controller.Edit(1, new EditArtistViewModel
            {
                Id = 1,
                Name = "Updated Band",
                Bio = "Updated bio"
            });

            Assert.IsType<RedirectToActionResult>(result);
            Assert.Equal("Artist updated successfully.", controller.TempData["StatusMessage"]);

            var artist = await context.Artists.SingleAsync();
            Assert.Equal("Updated Band", artist.Name);
            Assert.Equal("Updated bio", artist.Bio);
            Assert.Null(artist.OriginalArtistId);
        }
    }
}
