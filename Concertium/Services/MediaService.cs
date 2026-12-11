using Concertium.Data;
using Concertium.Models;
using Microsoft.EntityFrameworkCore;

namespace Concertium.Services
{
    public interface IMediaService
    {
        Task<YouTubeBroadcastInfo?> GetBroadcastInfoAsync(string streamUrl, CancellationToken cancellationToken = default);
        Task<List<PerformanceRecording>> GetModerationQueueAsync(ModerationStatus? statusFilter);
        Task<Performance?> GetApprovedPerformanceAsync(int performanceId);
        Task SaveRecordingAsync(PerformanceRecording recording);
        Task<PerformanceRecording?> ApproveRecordingAsync(int recordingId);
        Task<PerformanceRecording?> GetRecordingForDeletionAsync(int recordingId);
        Task RemoveRecordingAsync(PerformanceRecording recording);
    }

    public sealed class MediaService : IMediaService
    {
        private readonly ApplicationDbContext _context;
        private readonly IYouTubeBroadcastService _youTubeBroadcastService;

        public MediaService(ApplicationDbContext context, IYouTubeBroadcastService youTubeBroadcastService)
        {
            _context = context;
            _youTubeBroadcastService = youTubeBroadcastService;
        }

        public Task<YouTubeBroadcastInfo?> GetBroadcastInfoAsync(
            string streamUrl,
            CancellationToken cancellationToken = default)
        {
            return _youTubeBroadcastService.GetBroadcastInfoAsync(streamUrl, cancellationToken);
        }

        public async Task<List<PerformanceRecording>> GetModerationQueueAsync(ModerationStatus? statusFilter)
        {
            var query = _context.PerformanceRecordings
                .AsNoTracking()
                .Include(r => r.Performance)
                .Include(r => r.UploadedByUser)
                .AsQueryable();

            if (statusFilter.HasValue)
            {
                query = query.Where(r => r.ModerationStatus == statusFilter.Value);
            }

            return await query
                .OrderBy(r => r.ModerationStatus == ModerationStatus.Pending ? 0 : 1)
                .ThenByDescending(r => r.UploadedAtUtc)
                .ToListAsync();
        }

        public Task<Performance?> GetApprovedPerformanceAsync(int performanceId)
        {
            return _context.Performances
                .AsNoTracking()
                .AsSplitQuery()
                .Include(p => p.Artists)
                    .ThenInclude(a => a.UserProfile)
                .FirstOrDefaultAsync(p =>
                    p.Id == performanceId &&
                    p.OriginalPerformanceId == null &&
                    p.ModerationStatus == ModerationStatus.Approved);
        }

        public async Task SaveRecordingAsync(PerformanceRecording recording)
        {
            _context.PerformanceRecordings.Add(recording);
            await _context.SaveChangesAsync();
        }

        public async Task<PerformanceRecording?> ApproveRecordingAsync(int recordingId)
        {
            var recording = await _context.PerformanceRecordings.FindAsync(recordingId);
            if (recording == null)
            {
                return null;
            }

            recording.ModerationStatus = ModerationStatus.Approved;
            await _context.SaveChangesAsync();
            return recording;
        }

        public Task<PerformanceRecording?> GetRecordingForDeletionAsync(int recordingId)
        {
            return _context.PerformanceRecordings
                .AsSplitQuery()
                .Include(r => r.Performance!)
                    .ThenInclude(p => p.Artists)
                        .ThenInclude(a => a.UserProfile)
                .FirstOrDefaultAsync(r => r.Id == recordingId);
        }

        public async Task RemoveRecordingAsync(PerformanceRecording recording)
        {
            _context.PerformanceRecordings.Remove(recording);
            await _context.SaveChangesAsync();
        }
    }
}
