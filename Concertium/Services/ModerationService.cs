using Concertium.Data;
using Concertium.Models;
using Concertium.ViewModels.Moderation;
using Microsoft.EntityFrameworkCore;

namespace Concertium.Services
{
    public sealed record ArtistClaimReviewResult(string StatusMessage);

    public sealed record PerformanceEditProposal(
        string Title,
        string? Description,
        PerformanceFormat Format,
        DateTime StartTimeUtc,
        DateTime? EndTimeUtc,
        int? VenueId,
        string? StreamUrl,
        IReadOnlyList<Artist> Artists);

    public interface IModerationService
    {
        Task<ModerationHubViewModel> GetHubAsync(bool isAdmin);
        Task<ArtistClaimReviewResult?> ReviewArtistClaimAsync(int claimId, ModerationStatus decision, string? reviewerNote);
        Task<Report?> UpdateReportStatusAsync(int reportId, ReportStatus newStatus, string? moderatorNote, string? moderatorUserId);
        Task<string> ApplyArtistEditAsync(Artist suggestion, string name, string? bio);
        Task RejectArtistEditAsync(Artist suggestion);
        Task<string> ApplyVenueEditAsync(Venue suggestion, string name, string city, string address, string? description, double latitude, double longitude);
        Task RejectVenueEditAsync(Venue suggestion);
        Task<string> ApplyPerformanceEditAsync(Performance suggestion, PerformanceEditProposal proposal);
        Task RejectPerformanceEditAsync(Performance suggestion);
    }

    public sealed class ModerationService : IModerationService
    {
        private readonly ApplicationDbContext _context;

        public ModerationService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<string> ApplyArtistEditAsync(Artist suggestion, string name, string? bio)
        {
            suggestion.OriginalArtist!.Name = name;
            suggestion.OriginalArtist.Bio = bio ?? string.Empty;
            string artistName = suggestion.OriginalArtist.Name;

            _context.Artists.Remove(suggestion);
            await _context.SaveChangesAsync();
            return artistName;
        }

        public async Task RejectArtistEditAsync(Artist suggestion)
        {
            _context.Artists.Remove(suggestion);
            await _context.SaveChangesAsync();
        }

        public async Task<string> ApplyVenueEditAsync(
            Venue suggestion,
            string name,
            string city,
            string address,
            string? description,
            double latitude,
            double longitude)
        {
            suggestion.OriginalVenue!.Name = name;
            suggestion.OriginalVenue.City = city;
            suggestion.OriginalVenue.Address = address;
            suggestion.OriginalVenue.Description = description;
            suggestion.OriginalVenue.Latitude = latitude;
            suggestion.OriginalVenue.Longitude = longitude;
            string venueName = suggestion.OriginalVenue.Name;

            _context.Venues.Remove(suggestion);
            await _context.SaveChangesAsync();
            return venueName;
        }

        public async Task RejectVenueEditAsync(Venue suggestion)
        {
            _context.Venues.Remove(suggestion);
            await _context.SaveChangesAsync();
        }

        public async Task<string> ApplyPerformanceEditAsync(Performance suggestion, PerformanceEditProposal proposal)
        {
            var original = suggestion.OriginalPerformance!;
            original.Title = proposal.Title;
            original.Description = proposal.Description;
            original.Format = proposal.Format;
            original.StartTimeUtc = DateTime.SpecifyKind(proposal.StartTimeUtc, DateTimeKind.Utc);
            original.EndTimeUtc = proposal.EndTimeUtc.HasValue
                ? DateTime.SpecifyKind(proposal.EndTimeUtc.Value, DateTimeKind.Utc)
                : null;
            original.VenueId = proposal.VenueId;
            original.StreamUrl = proposal.StreamUrl;

            original.Artists.Clear();
            foreach (var artist in proposal.Artists)
            {
                original.Artists.Add(artist);
            }

            string performanceTitle = original.Title;
            suggestion.Artists.Clear();
            _context.Performances.Remove(suggestion);
            await _context.SaveChangesAsync();
            return performanceTitle;
        }

        public async Task RejectPerformanceEditAsync(Performance suggestion)
        {
            suggestion.Artists.Clear();
            _context.Performances.Remove(suggestion);
            await _context.SaveChangesAsync();
        }

        public async Task<ModerationHubViewModel> GetHubAsync(bool isAdmin)
        {
            return new ModerationHubViewModel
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
                IsAdmin = isAdmin
            };
        }

        public async Task<ArtistClaimReviewResult?> ReviewArtistClaimAsync(
            int claimId,
            ModerationStatus decision,
            string? reviewerNote)
        {
            var claim = await _context.ArtistClaims
                .Include(c => c.Artist!)
                    .ThenInclude(a => a.UserProfile)
                .Include(c => c.ClaimantUser)
                .FirstOrDefaultAsync(c => c.Id == claimId);

            if (claim == null || claim.Artist == null)
            {
                return null;
            }

            claim.ReviewerNote = string.IsNullOrWhiteSpace(reviewerNote) ? null : reviewerNote.Trim();
            claim.ReviewedAtUtc = DateTime.UtcNow;

            string statusMessage;
            if (decision == ModerationStatus.Approved)
            {
                claim.Status = ModerationStatus.Approved;
                claim.Artist.UserProfile = claim.ClaimantUser;

                var otherPendingClaims = await _context.ArtistClaims
                    .Where(c => c.ArtistId == claim.ArtistId && c.Id != claim.Id && c.Status == ModerationStatus.Pending)
                    .ToListAsync();

                foreach (var other in otherPendingClaims)
                {
                    other.Status = ModerationStatus.Rejected;
                    other.ReviewerNote = "Another ownership claim for this artist was approved.";
                    other.ReviewedAtUtc = DateTime.UtcNow;
                }

                statusMessage = $"Artist '{claim.Artist.Name}' is now linked to {claim.ClaimantUser?.UserName}.";
            }
            else
            {
                claim.Status = ModerationStatus.Rejected;
                statusMessage = $"Claim for '{claim.Artist.Name}' rejected.";
            }

            await _context.SaveChangesAsync();
            return new ArtistClaimReviewResult(statusMessage);
        }

        public async Task<Report?> UpdateReportStatusAsync(
            int reportId,
            ReportStatus newStatus,
            string? moderatorNote,
            string? moderatorUserId)
        {
            var report = await _context.Reports.FindAsync(reportId);
            if (report == null)
            {
                return null;
            }

            report.Status = newStatus;
            report.ModeratorNote = string.IsNullOrWhiteSpace(moderatorNote) ? null : moderatorNote.Trim();
            report.ResolvedAtUtc = newStatus == ReportStatus.Open ? null : DateTime.UtcNow;
            report.ResolvedByUserId = newStatus == ReportStatus.Open ? null : moderatorUserId;

            await _context.SaveChangesAsync();
            return report;
        }
    }
}
