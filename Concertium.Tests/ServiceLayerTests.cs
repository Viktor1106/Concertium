using Concertium.Data;
using Concertium.Models;
using Concertium.Services;
using Microsoft.EntityFrameworkCore;

namespace Concertium.Tests
{
    public class ServiceLayerTests
    {
        private static ApplicationDbContext CreateContext()
        {
            var options = new DbContextOptionsBuilder<ApplicationDbContext>()
                .UseInMemoryDatabase(Guid.NewGuid().ToString())
                .Options;

            return new ApplicationDbContext(options);
        }

        [Fact]
        public async Task ApplyArtistEdit_UpdatesOriginalAndRemovesSuggestion()
        {
            await using var context = CreateContext();
            var original = new Artist { Id = 1, Name = "Original", ModerationStatus = ModerationStatus.Approved };
            var suggestion = new Artist
            {
                Id = 2,
                Name = "Suggested",
                ModerationStatus = ModerationStatus.Pending,
                OriginalArtistId = 1,
                OriginalArtist = original
            };
            context.Artists.AddRange(original, suggestion);
            await context.SaveChangesAsync();

            var artistName = await new ModerationService(context)
                .ApplyArtistEditAsync(suggestion, "Updated", "Updated bio");

            Assert.Equal("Updated", artistName);
            Assert.Equal("Updated", original.Name);
            Assert.Equal("Updated bio", original.Bio);
            Assert.Single(context.Artists);
        }

        [Fact]
        public async Task ApplyVenueEdit_UpdatesOriginalAndRemovesSuggestion()
        {
            await using var context = CreateContext();
            var original = new Venue { Id = 1, Name = "Original", City = "City", Address = "Old address" };
            var suggestion = new Venue
            {
                Id = 2,
                Name = "Suggested",
                City = "City",
                Address = "New address",
                OriginalVenueId = 1,
                OriginalVenue = original
            };
            context.Venues.AddRange(original, suggestion);
            await context.SaveChangesAsync();

            var venueName = await new ModerationService(context)
                .ApplyVenueEditAsync(suggestion, "Updated", "New City", "New address", "Description", 50.45, 30.52);

            Assert.Equal("Updated", venueName);
            Assert.Equal("Updated", original.Name);
            Assert.Equal("New City", original.City);
            Assert.Equal("New address", original.Address);
            Assert.Equal("Description", original.Description);
            Assert.Equal(50.45, original.Latitude);
            Assert.Equal(30.52, original.Longitude);
            Assert.Single(context.Venues);
        }

        [Fact]
        public async Task ApplyPerformanceEdit_UpdatesOriginalAndRemovesSuggestion()
        {
            await using var context = CreateContext();
            var originalArtist = new Artist { Id = 1, Name = "Artist" };
            var proposedArtist = new Artist { Id = 2, Name = "Proposed Artist" };
            var original = new Performance
            {
                Id = 1,
                Title = "Original",
                Format = PerformanceFormat.InPerson,
                StartTimeUtc = DateTime.UtcNow,
                Artists = new List<Artist> { originalArtist }
            };
            var suggestion = new Performance
            {
                Id = 2,
                Title = "Suggested",
                Format = PerformanceFormat.Online,
                StartTimeUtc = DateTime.UtcNow,
                OriginalPerformanceId = 1,
                OriginalPerformance = original,
                Artists = new List<Artist> { proposedArtist }
            };
            context.Artists.AddRange(originalArtist, proposedArtist);
            context.Performances.AddRange(original, suggestion);
            await context.SaveChangesAsync();
            DateTime proposedStart = new DateTime(2026, 12, 12, 18, 30, 0, DateTimeKind.Utc);

            var title = await new ModerationService(context).ApplyPerformanceEditAsync(
                suggestion,
                new PerformanceEditProposal(
                    "Updated performance",
                    "Updated description",
                    PerformanceFormat.Online,
                    proposedStart,
                    null,
                    null,
                    "https://youtu.be/dQw4w9WgXcQ",
                    new[] { proposedArtist }));

            Assert.Equal("Updated performance", title);
            Assert.Equal("Updated performance", original.Title);
            Assert.Equal("Updated description", original.Description);
            Assert.Equal(PerformanceFormat.Online, original.Format);
            Assert.Equal(proposedStart, original.StartTimeUtc);
            Assert.Null(original.EndTimeUtc);
            Assert.Null(original.VenueId);
            Assert.Equal("https://youtu.be/dQw4w9WgXcQ", original.StreamUrl);
            Assert.Equal(proposedArtist.Id, Assert.Single(original.Artists).Id);
            Assert.Single(context.Performances);
        }
    }
}
