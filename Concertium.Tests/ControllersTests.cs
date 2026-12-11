using System.Security.Claims;
using Concertium.Controllers;
using Concertium.Data;
using Concertium.Models;
using Concertium.Services;
using Concertium.ViewModels.Home;
using Concertium.ViewModels.Moderation;
using Concertium.ViewModels.Performances;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Concertium.Tests
{
    public class ControllersTests
    {
        private sealed class DummyYouTubeService : IYouTubeBroadcastService
        {
            public Task<YouTubeBroadcastInfo?> GetBroadcastInfoAsync(
                string streamUrl,
                CancellationToken cancellationToken = default)
                => Task.FromResult<YouTubeBroadcastInfo?>(null);
        }

        private static T AttachUser<T>(T controller, params string[] roles) where T : Controller
        {
            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, "test-user-id"),
                new(ClaimTypes.Name, "testuser")
            };

            foreach (var role in roles)
            {
                claims.Add(new Claim(ClaimTypes.Role, role));
            }

            var identity = roles.Length > 0
                ? new ClaimsIdentity(claims, "TestAuth")
                : new ClaimsIdentity();

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(identity)
                }
            };

            return controller;
        }

        private static ApplicationDbContext CreateSeededContext()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            var context = new ApplicationDbContext(options);
            var now = DateTime.UtcNow;

            var artist = new Artist
            {
                Id = 1,
                Name = "Okean Elzy",
                ModerationStatus = ModerationStatus.Approved
            };

            var pendingArtist = new Artist
            {
                Id = 2,
                Name = "Draft Band",
                ModerationStatus = ModerationStatus.Pending
            };

            var kyivVenue = new Venue
            {
                Id = 1,
                Name = "Atlas",
                City = "Kyiv",
                Address = "Sichovykh Striltsiv 37-41",
                Latitude = 50.4567,
                Longitude = 30.4932,
                ModerationStatus = ModerationStatus.Approved
            };

            var lvivVenue = new Venue
            {
                Id = 2,
                Name = "Malevich",
                City = "Lviv",
                Address = "Chornovola Ave 2",
                Latitude = 49.8485,
                Longitude = 24.0258,
                ModerationStatus = ModerationStatus.Approved
            };

            var livePerf = new Performance
            {
                Id = 1,
                Title = "Kyiv Live Session",
                Format = PerformanceFormat.Hybrid,
                StartTimeUtc = now.AddMinutes(-30),
                EndTimeUtc = now.AddHours(2),
                VenueId = kyivVenue.Id,
                ModerationStatus = ModerationStatus.Approved,
                Artists = new List<Artist> { artist }
            };

            var upcomingPerf = new Performance
            {
                Id = 2,
                Title = "Lviv Acoustic Night",
                Format = PerformanceFormat.InPerson,
                StartTimeUtc = now.AddDays(5),
                VenueId = lvivVenue.Id,
                ModerationStatus = ModerationStatus.Approved,
                Artists = new List<Artist> { artist }
            };

            var pendingPerf = new Performance
            {
                Id = 3,
                Title = "Unapproved Show",
                Format = PerformanceFormat.Online,
                StartTimeUtc = now.AddDays(10),
                ModerationStatus = ModerationStatus.Pending
            };

            var recording = new PerformanceRecording
            {
                Id = 1,
                Title = "Official Soundboard",
                MediaType = RecordingMediaType.Audio,
                FilePath = "/uploads/recordings/test.mp3",
                OriginalFileName = "test.mp3",
                ContentType = "audio/mpeg",
                FileSizeBytes = 1024 * 1024,
                PerformanceId = livePerf.Id,
                ModerationStatus = ModerationStatus.Approved,
                IsOfficial = true
            };

            context.Artists.AddRange(artist, pendingArtist);
            context.Venues.AddRange(kyivVenue, lvivVenue);
            context.Performances.AddRange(livePerf, upcomingPerf, pendingPerf);
            context.PerformanceRecordings.Add(recording);
            context.SaveChanges();

            return context;
        }

        [Fact]
        public void MapToItemViewModel_PreservesOfficialFlag()
        {
            var recording = new PerformanceRecording
            {
                Id = 1,
                Title = "Official Soundboard",
                MediaType = RecordingMediaType.Audio,
                FilePath = "/uploads/recordings/test.mp3",
                OriginalFileName = "test.mp3",
                ContentType = "audio/mpeg",
                IsOfficial = true
            };

            var item = RecordingsController.MapToItemViewModel(recording, canModerate: false, canDelete: false);

            Assert.True(item.IsOfficial);
        }

        [Fact]
        public async Task HomeIndex_ReturnsApprovedStatsAndSections()
        {
            await using var context = CreateSeededContext();
            var controller = AttachUser(new HomeController(context));

            var result = await controller.Index();

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<HomeIndexViewModel>(viewResult.Model);
            Assert.Equal(2, model.ApprovedPerformancesCount);
            Assert.Equal(1, model.ApprovedArtistsCount);
            Assert.Equal(2, model.ApprovedVenuesCount);
            Assert.Equal(1, model.ApprovedRecordingsCount);
            Assert.Single(model.LivePerformances);
            Assert.Single(model.UpcomingPerformances);
            Assert.Single(model.RecentRecordings);
        }

        [Fact]
        public async Task PerformancesIndex_FiltersByRecordingsAndSearchQuery()
        {
            await using var context = CreateSeededContext();
            var controller = AttachUser(new PerformancesController(
                context,
                null!,
                new CatalogService(context),
                new MediaService(context, new DummyYouTubeService()),
                new ModerationService(context)));

            var result = await controller.Index(
                statusFilter: null,
                formatFilter: PerformanceFormat.Hybrid,
                timeFilter: "now",
                hasRecordings: true,
                searchQuery: "Kyiv");

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<IndexPerformanceViewModel>(viewResult.Model);
            var single = Assert.Single(model.Performances);
            Assert.Equal("Kyiv Live Session", single.Title);
            Assert.Equal(1, single.RecordingsCount);
        }

        [Fact]
        public async Task PerformancesIndex_AsModerator_IncludesPendingPerformances()
        {
            await using var context = CreateSeededContext();
            var controller = AttachUser(
                new PerformancesController(
                    context,
                    null!,
                    new CatalogService(context),
                    new MediaService(context, new DummyYouTubeService()),
                    new ModerationService(context)),
                "Moderator");

            var result = await controller.Index(
                statusFilter: null,
                formatFilter: null,
                timeFilter: null,
                hasRecordings: false,
                searchQuery: null);

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<IndexPerformanceViewModel>(viewResult.Model);
            Assert.True(model.IsMod);
            Assert.Equal(3, model.Performances.Count());
        }

        [Fact]
        public async Task VenuesGetMapData_FiltersVenuesWithRecordedPerformances()
        {
            await using var context = CreateSeededContext();
            var controller = AttachUser(new VenuesController(context, new CatalogService(context), new ModerationService(context)));

            var result = await controller.GetMapData(
                searchQuery: null,
                formatFilter: null,
                timeFilter: null,
                hasRecordings: true);

            var jsonResult = Assert.IsType<JsonResult>(result);
            var venues = Assert.IsAssignableFrom<IEnumerable<object>>(jsonResult.Value);
            Assert.Single(venues);
        }

        [Fact]
        public async Task ModerationIndex_CountsPendingItemsAcrossQueues()
        {
            await using var context = CreateSeededContext();
            var controller = AttachUser(new ModerationController(new ModerationService(context)), "Admin");

            var result = await controller.Index();

            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<ModerationHubViewModel>(viewResult.Model);
            Assert.True(model.IsAdmin);
            Assert.Equal(1, model.PendingArtistsCount);
            Assert.Equal(0, model.PendingVenuesCount);
            Assert.Equal(1, model.PendingPerformancesCount);
            Assert.Equal(0, model.PendingRecordingsCount);
        }
    }
}