using Concertium.Data;
using Concertium.Helpers;
using Concertium.Models;
using Concertium.ViewModels.Recordings;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Concertium.Controllers
{
    [Authorize]
    public class RecordingsController : Controller
    {
        public const int MaxFileSizeMb = 20000; // Change this single value to adjust the limit (e.g., 200, 500, 1024)
        public const long MaxFileSizeBytes = MaxFileSizeMb * 1024L * 1024L;
        private const long TransportLimitBytes = (MaxFileSizeMb + 250L) * 1024L * 1024L;

        private static readonly Dictionary<string, (RecordingMediaType MediaType, string ContentType)> AllowedExtensions =
            new(StringComparer.OrdinalIgnoreCase)
            {
                [".mp4"] = (RecordingMediaType.Video, "video/mp4"),
                [".webm"] = (RecordingMediaType.Video, "video/webm"),
                [".mov"] = (RecordingMediaType.Video, "video/quicktime"),
                [".mp3"] = (RecordingMediaType.Audio, "audio/mpeg"),
                [".wav"] = (RecordingMediaType.Audio, "audio/wav"),
                [".ogg"] = (RecordingMediaType.Audio, "audio/ogg"),
                [".m4a"] = (RecordingMediaType.Audio, "audio/mp4"),
                [".flac"] = (RecordingMediaType.Audio, "audio/flac")
            };

        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IWebHostEnvironment _environment;

        public RecordingsController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IWebHostEnvironment environment)
        {
            _context = context;
            _userManager = userManager;
            _environment = environment;
        }

        private bool CanModerate() => User.IsInRole("Admin") || User.IsInRole("Moderator");

        // GET: /Recordings (Moderator Queue)
        [HttpGet]
        [Authorize(Roles = "Admin,Moderator")]
        public async Task<IActionResult> Index(ModerationStatus? statusFilter)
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

            var records = await query
                .OrderBy(r => r.ModerationStatus == ModerationStatus.Pending ? 0 : 1)
                .ThenByDescending(r => r.UploadedAtUtc)
                .ToListAsync();

            var vm = new ModerationRecordingsViewModel
            {
                StatusFilter = statusFilter,
                Recordings = records.Select(r => MapToItemViewModel(r, canModerate: true, canDelete: true)).ToList()
            };

            return View(vm);
        }

        // GET: /Recordings/Upload?performanceId=5
        [HttpGet]
        public async Task<IActionResult> Upload(int performanceId)
        {
            var performance = await LoadApprovedPerformanceAsync(performanceId);
            if (performance == null)
            {
                return NotFound();
            }

            bool canModerate = CanModerate();
            if (!CanUploadToPerformance(performance, canModerate))
            {
                TempData["StatusMessage"] = "Recordings can only be uploaded once a performance has started or concluded.";
                return RedirectToAction("Details", "Performances", new { id = performanceId });
            }

            bool isOwner = IsPerformanceOwner(performance);
            bool canPublishDirectly = canModerate || isOwner;

            var vm = new UploadRecordingViewModel
            {
                PerformanceId = performance.Id,
                PerformanceTitle = performance.Title,
                Title = $"{performance.Title} — Live Recording",
                IsMod = canModerate,
                CanPublishDirectly = canPublishDirectly,
                IsOfficial = canPublishDirectly,
                ModerationStatus = ModerationStatus.Approved
            };

            return View(vm);
        }

        // POST: /Recordings/Upload
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(TransportLimitBytes)]
        [RequestFormLimits(MultipartBodyLengthLimit = TransportLimitBytes)]
        public async Task<IActionResult> Upload(UploadRecordingViewModel model)
        {
            var performance = await LoadApprovedPerformanceAsync(model.PerformanceId);
            if (performance == null)
            {
                return NotFound();
            }

            bool canModerate = CanModerate();
            if (!CanUploadToPerformance(performance, canModerate))
            {
                return NotFound();
            }

            bool isOwner = IsPerformanceOwner(performance);
            bool canPublishDirectly = canModerate || isOwner;
            var fileSpec = ValidateMediaFile(model.MediaFile);

            if (!ModelState.IsValid || fileSpec == null || model.MediaFile == null)
            {
                model.PerformanceTitle = performance.Title;
                model.IsMod = canModerate;
                model.CanPublishDirectly = canPublishDirectly;
                if (!canPublishDirectly)
                {
                    model.IsOfficial = false;
                }
                return View(model);
            }

            string relativeWebPath = await SaveMediaFileToDiskAsync(model.MediaFile, fileSpec.Value.Extension);

            ModerationStatus status = canModerate
                ? model.ModerationStatus
                : (isOwner ? ModerationStatus.Approved : ModerationStatus.Pending);

            bool isOfficial = canPublishDirectly && model.IsOfficial;

            var recording = new PerformanceRecording
            {
                PerformanceId = performance.Id,
                Title = model.Title.Trim(),
                Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim(),
                MediaType = fileSpec.Value.MediaType,
                FilePath = relativeWebPath,
                OriginalFileName = Path.GetFileName(model.MediaFile.FileName),
                ContentType = fileSpec.Value.ContentType,
                FileSizeBytes = model.MediaFile.Length,
                UploadedAtUtc = DateTime.UtcNow,
                UploadedByUserId = _userManager.GetUserId(User),
                ModerationStatus = status,
                IsOfficial = isOfficial
            };

            _context.PerformanceRecordings.Add(recording);
            await _context.SaveChangesAsync();

            TempData["StatusMessage"] = status == ModerationStatus.Approved
                ? "Recording uploaded and published."
                : "Recording uploaded and submitted for moderation review.";

            return RedirectToAction("Details", "Performances", new { id = performance.Id });
        }

        // POST: /Recordings/Approve/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,Moderator")]
        public async Task<IActionResult> Approve(int id, string? returnUrl)
        {
            var recording = await _context.PerformanceRecordings.FindAsync(id);
            if (recording == null)
            {
                return NotFound();
            }

            recording.ModerationStatus = ModerationStatus.Approved;
            await _context.SaveChangesAsync();

            TempData["StatusMessage"] = $"Recording '{recording.Title}' approved.";
            return RedirectToLocalOrDefault(returnUrl, recording.PerformanceId);
        }

        // POST: /Recordings/Delete/5 (Also used to reject pending uploads)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, string? returnUrl)
        {
            var recording = await _context.PerformanceRecordings
                .AsSplitQuery()
                .Include(r => r.Performance!)
                    .ThenInclude(p => p.Artists)
                        .ThenInclude(a => a.UserProfile)
                .FirstOrDefaultAsync(r => r.Id == id);

            if (recording == null)
            {
                return NotFound();
            }

            var currentUserId = _userManager.GetUserId(User);
            bool canModerate = CanModerate();
            bool isUploader = currentUserId != null && recording.UploadedByUserId == currentUserId;
            bool isArtistOwner = recording.Performance != null && IsPerformanceOwner(recording.Performance);

            if (!canModerate && !isUploader && !isArtistOwner)
            {
                return Forbid();
            }

            int performanceId = recording.PerformanceId;
            string relativePath = recording.FilePath;

            _context.PerformanceRecordings.Remove(recording);
            await _context.SaveChangesAsync();

            DeletePhysicalFileIfExists(relativePath);

            TempData["StatusMessage"] = "Recording removed.";
            return RedirectToLocalOrDefault(returnUrl, performanceId);
        }

        private async Task<Performance?> LoadApprovedPerformanceAsync(int performanceId)
        {
            return await _context.Performances
                .AsNoTracking()
                .AsSplitQuery()
                .Include(p => p.Artists)
                    .ThenInclude(a => a.UserProfile)
                .FirstOrDefaultAsync(p =>
                    p.Id == performanceId &&
                    p.OriginalPerformanceId == null &&
                    p.ModerationStatus == ModerationStatus.Approved);
        }

        private bool IsPerformanceOwner(Performance performance)
        {
            var currentUserId = _userManager.GetUserId(User);
            return currentUserId != null && performance.Artists.Any(a => a.UserProfile?.Id == currentUserId);
        }

        private static bool CanUploadToPerformance(Performance performance, bool canModerate)
        {
            if (canModerate)
            {
                return true;
            }

            var status = PerformanceStatusHelper.GetStatus(performance.StartTimeUtc, performance.EndTimeUtc);
            return status != PerformanceStatus.Upcoming;
        }

        private (string Extension, RecordingMediaType MediaType, string ContentType)? ValidateMediaFile(IFormFile? file)
        {
            if (file == null || file.Length == 0)
            {
                ModelState.AddModelError(nameof(UploadRecordingViewModel.MediaFile), "Please select a non-empty media file.");
                return null;
            }

            if (file.Length > MaxFileSizeBytes)
            {
                ModelState.AddModelError(
                    nameof(UploadRecordingViewModel.MediaFile),
                    $"File size exceeds the {MaxFileSizeMb} MB limit.");
                return null;
            }

            string extension = Path.GetExtension(file.FileName);
            if (string.IsNullOrEmpty(extension) || !AllowedExtensions.TryGetValue(extension, out var spec))
            {
                ModelState.AddModelError(
                    nameof(UploadRecordingViewModel.MediaFile),
                    "Unsupported file format. Allowed formats: MP4, WebM, MOV, MP3, WAV, OGG, M4A, FLAC.");
                return null;
            }

            return (extension.ToLowerInvariant(), spec.MediaType, spec.ContentType);
        }

        private async Task<string> SaveMediaFileToDiskAsync(IFormFile file, string normalizedExtension)
        {
            string webRoot = _environment.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            string uploadsDir = Path.Combine(webRoot, "uploads", "recordings");
            Directory.CreateDirectory(uploadsDir);

            string storedFileName = $"{Guid.NewGuid():N}{normalizedExtension}";
            string fullPath = Path.Combine(uploadsDir, storedFileName);

            await using var stream = new FileStream(fullPath, FileMode.Create);
            await file.CopyToAsync(stream);

            return $"/uploads/recordings/{storedFileName}";
        }

        private void DeletePhysicalFileIfExists(string relativeWebPath)
        {
            if (string.IsNullOrWhiteSpace(relativeWebPath))
            {
                return;
            }

            string webRoot = _environment.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            string sanitizedRelative = relativeWebPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            string fullPath = Path.Combine(webRoot, sanitizedRelative);

            if (System.IO.File.Exists(fullPath))
            {
                System.IO.File.Delete(fullPath);
            }
        }

        private IActionResult RedirectToLocalOrDefault(string? returnUrl, int performanceId)
        {
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            return RedirectToAction("Details", "Performances", new { id = performanceId });
        }

        public static RecordingItemViewModel MapToItemViewModel(
            PerformanceRecording r,
            bool canModerate,
            bool canDelete)
        {
            return new RecordingItemViewModel
            {
                Id = r.Id,
                PerformanceId = r.PerformanceId,
                PerformanceTitle = r.Performance?.Title ?? string.Empty,
                Title = r.Title,
                Description = r.Description,
                MediaType = r.MediaType,
                FilePath = r.FilePath,
                OriginalFileName = r.OriginalFileName,
                ContentType = r.ContentType,
                FileSizeFormatted = FormatFileSize(r.FileSizeBytes),
                UploadedAtUtc = r.UploadedAtUtc,
                UploadedByUserName = r.UploadedByUser?.UserName ?? "Community Member",
                ModerationStatus = r.ModerationStatus,
                IsOfficial = r.IsOfficial,
                CanModerate = canModerate,
                CanDelete = canDelete
            };
        }

        private static string FormatFileSize(long bytes)
        {
            const double mb = 1024 * 1024;
            const double kb = 1024;

            if (bytes >= mb)
            {
                return $"{bytes / mb:F1} MB";
            }

            return $"{Math.Max(1, bytes / kb):F0} KB";
        }
    }
}