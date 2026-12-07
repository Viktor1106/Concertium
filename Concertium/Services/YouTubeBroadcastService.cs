using System.Text.Json;
using Concertium.Helpers;
using Concertium.Models;

namespace Concertium.Services
{
    public record YouTubeBroadcastInfo(
        bool Exists,
        PerformanceStatus Status,
        DateTime? ScheduledStartUtc,
        DateTime? ActualStartUtc,
        DateTime? ActualEndUtc);

    public interface IYouTubeBroadcastService
    {
        Task<YouTubeBroadcastInfo?> GetBroadcastInfoAsync(string streamUrl, CancellationToken cancellationToken = default);
    }

    public class YouTubeBroadcastService : IYouTubeBroadcastService
    {
        private readonly HttpClient _httpClient;
        private readonly string? _apiKey;

        public YouTubeBroadcastService(HttpClient httpClient, IConfiguration configuration)
        {
            _httpClient = httpClient;
            _apiKey = configuration["YouTube:ApiKey"];
        }

        public async Task<YouTubeBroadcastInfo?> GetBroadcastInfoAsync(
            string streamUrl,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(_apiKey) ||
                !YouTubeUrlHelper.TryExtractVideoId(streamUrl, out string videoId))
            {
                return null;
            }

            string requestUrl =
                $"https://www.googleapis.com/youtube/v3/videos?part=snippet,liveStreamingDetails&id={Uri.EscapeDataString(videoId)}&key={Uri.EscapeDataString(_apiKey)}";

            using var response = await _httpClient.GetAsync(requestUrl, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);

            if (!doc.RootElement.TryGetProperty("items", out var items) || items.GetArrayLength() == 0)
            {
                return new YouTubeBroadcastInfo(false, PerformanceStatus.Upcoming, null, null, null);
            }

            var item = items[0];
            string? broadcastContent = item.GetProperty("snippet")
                .GetProperty("liveBroadcastContent")
                .GetString();

            DateTime? scheduledStart = null;
            DateTime? actualStart = null;
            DateTime? actualEnd = null;

            if (item.TryGetProperty("liveStreamingDetails", out var liveDetails))
            {
                scheduledStart = ParseUtcDateTime(liveDetails, "scheduledStartTime");
                actualStart = ParseUtcDateTime(liveDetails, "actualStartTime");
                actualEnd = ParseUtcDateTime(liveDetails, "actualEndTime");
            }

            PerformanceStatus status = broadcastContent switch
            {
                "live" => PerformanceStatus.Live,
                "upcoming" => PerformanceStatus.Upcoming,
                _ => PerformanceStatus.Completed
            };

            return new YouTubeBroadcastInfo(true, status, scheduledStart, actualStart, actualEnd);
        }

        private static DateTime? ParseUtcDateTime(JsonElement element, string propertyName)
        {
            if (element.TryGetProperty(propertyName, out var prop) &&
                DateTime.TryParse(prop.GetString(), out var parsed))
            {
                return parsed.ToUniversalTime();
            }

            return null;
        }
    }
}