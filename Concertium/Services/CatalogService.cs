using Concertium.Data;
using Concertium.Helpers;
using Concertium.Models;
using Microsoft.EntityFrameworkCore;

namespace Concertium.Services
{
    public sealed record VenueMapPerformanceData(
        int Id,
        string Title,
        string Format,
        string StartDate,
        string Status);

    public sealed record VenueMapData(
        int Id,
        string Name,
        string City,
        string Address,
        double Latitude,
        double Longitude,
        IReadOnlyList<VenueMapPerformanceData> Performances);

    public interface ICatalogService
    {
        Task<List<Performance>> GetPerformancesAsync(
            PerformanceStatus? statusFilter,
            PerformanceFormat? formatFilter,
            string? timeFilter,
            bool hasRecordings,
            string? searchQuery,
            bool canModerate,
            DateTime utcNow);

        Task<IReadOnlyList<VenueMapData>> GetVenueMapDataAsync(
            string? searchQuery = null,
            PerformanceFormat? formatFilter = null,
            string? timeFilter = null,
            bool hasRecordings = false);
    }

    public sealed class CatalogService : ICatalogService
    {
        private readonly ApplicationDbContext _context;

        public CatalogService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<List<Performance>> GetPerformancesAsync(
            PerformanceStatus? statusFilter,
            PerformanceFormat? formatFilter,
            string? timeFilter,
            bool hasRecordings,
            string? searchQuery,
            bool canModerate,
            DateTime utcNow)
        {
            var query = _context.Performances
                .AsNoTracking()
                .AsSplitQuery()
                .Include(p => p.Venue)
                .Include(p => p.Artists)
                .Include(p => p.Recordings)
                .Include(p => p.OriginalPerformance)
                .AsQueryable();

            if (!canModerate)
            {
                query = query.Where(p =>
                    p.ModerationStatus == ModerationStatus.Approved &&
                    p.OriginalPerformanceId == null);
            }

            if (formatFilter.HasValue)
            {
                query = query.Where(p => p.Format == formatFilter.Value);
            }

            if (hasRecordings)
            {
                query = query.Where(p => p.Recordings.Any(r => r.ModerationStatus == ModerationStatus.Approved));
            }

            if (!string.IsNullOrWhiteSpace(timeFilter))
            {
                DateTime todayStart = utcNow.Date;
                DateTime monthStart = new DateTime(utcNow.Year, utcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);

                query = timeFilter.Trim().ToLowerInvariant() switch
                {
                    "now" => query.Where(p =>
                        p.StartTimeUtc <= utcNow &&
                        (p.EndTimeUtc == null || p.EndTimeUtc >= utcNow)),
                    "today" => query.Where(p =>
                        p.StartTimeUtc >= todayStart &&
                        p.StartTimeUtc < todayStart.AddDays(1)),
                    "month" => query.Where(p =>
                        p.StartTimeUtc >= monthStart &&
                        p.StartTimeUtc < monthStart.AddMonths(1)),
                    _ => query
                };
            }

            if (!string.IsNullOrWhiteSpace(searchQuery))
            {
                string term = searchQuery.Trim();
                query = query.Where(p =>
                    p.Title.Contains(term) ||
                    p.Artists.Any(a => a.Name.Contains(term)) ||
                    (p.Venue != null && (p.Venue.Name.Contains(term) || p.Venue.City.Contains(term))));
            }

            var performances = await query.ToListAsync();
            return statusFilter.HasValue
                ? performances.Where(p => PerformanceStatusHelper.GetStatus(p.StartTimeUtc, p.EndTimeUtc, utcNow) == statusFilter.Value).ToList()
                : performances;
        }

        public async Task<IReadOnlyList<VenueMapData>> GetVenueMapDataAsync(
            string? searchQuery = null,
            PerformanceFormat? formatFilter = null,
            string? timeFilter = null,
            bool hasRecordings = false)
        {
            DateTime utcNow = DateTime.UtcNow;
            DateTime todayStart = utcNow.Date;
            DateTime monthStart = new DateTime(utcNow.Year, utcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);

            bool hasPerfFilters = formatFilter.HasValue || !string.IsNullOrWhiteSpace(timeFilter) || hasRecordings;
            string? term = string.IsNullOrWhiteSpace(searchQuery) ? null : searchQuery.Trim();

            var rawVenues = await _context.Venues
                .AsNoTracking()
                .Where(v => v.ModerationStatus == ModerationStatus.Approved && v.OriginalVenueId == null)
                .Select(v => new
                {
                    v.Id,
                    v.Name,
                    v.City,
                    v.Address,
                    v.Latitude,
                    v.Longitude,
                    Performances = v.Performances
                        .Where(p => p.ModerationStatus == ModerationStatus.Approved && p.OriginalPerformanceId == null)
                        .Select(p => new
                        {
                            p.Id,
                            p.Title,
                            p.Format,
                            p.StartTimeUtc,
                            p.EndTimeUtc,
                            ArtistNames = p.Artists.Select(a => a.Name).ToList(),
                            HasApprovedRecordings = p.Recordings.Any(r => r.ModerationStatus == ModerationStatus.Approved)
                        })
                        .ToList()
                })
                .ToListAsync();

            return rawVenues
                .Select(v =>
                {
                    var performances = v.Performances.AsEnumerable();

                    if (formatFilter.HasValue)
                    {
                        performances = performances.Where(p => p.Format == formatFilter.Value);
                    }

                    if (hasRecordings)
                    {
                        performances = performances.Where(p => p.HasApprovedRecordings);
                    }

                    if (!string.IsNullOrWhiteSpace(timeFilter))
                    {
                        performances = timeFilter.Trim().ToLowerInvariant() switch
                        {
                            "now" => performances.Where(p => p.StartTimeUtc <= utcNow && (p.EndTimeUtc == null || p.EndTimeUtc >= utcNow)),
                            "today" => performances.Where(p => p.StartTimeUtc >= todayStart && p.StartTimeUtc < todayStart.AddDays(1)),
                            "month" => performances.Where(p => p.StartTimeUtc >= monthStart && p.StartTimeUtc < monthStart.AddMonths(1)),
                            _ => performances
                        };
                    }

                    bool venueMatchesText = term == null ||
                        v.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                        v.City.Contains(term, StringComparison.OrdinalIgnoreCase);

                    if (term != null && !venueMatchesText)
                    {
                        performances = performances.Where(p =>
                            p.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                            p.ArtistNames.Any(a => a.Contains(term, StringComparison.OrdinalIgnoreCase)));
                    }

                    var matchingPerformances = performances
                        .OrderByDescending(p => p.StartTimeUtc)
                        .Take(4)
                        .Select(p => new VenueMapPerformanceData(
                            p.Id,
                            p.Title,
                            p.Format.ToString(),
                            p.StartTimeUtc.ToString("yyyy-MM-dd"),
                            PerformanceStatusHelper.GetStatus(p.StartTimeUtc, p.EndTimeUtc, utcNow).ToString()))
                        .ToList();

                    bool includeVenue = hasPerfFilters
                        ? matchingPerformances.Count > 0
                        : (venueMatchesText || matchingPerformances.Count > 0);

                    return new
                    {
                        Venue = new VenueMapData(
                            v.Id,
                            v.Name,
                            v.City,
                            v.Address,
                            v.Latitude,
                            v.Longitude,
                            matchingPerformances),
                        Include = includeVenue
                    };
                })
                .Where(x => x.Include)
                .Select(x => x.Venue)
                .ToList();
        }
    }
}
