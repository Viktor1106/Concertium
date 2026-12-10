using System.Net;
using System.Text;
using Concertium.Models;
using Concertium.Services;
using Microsoft.Extensions.Configuration;

namespace Concertium.Tests
{
    public class YouTubeBroadcastServiceTests
    {
        private sealed class StubHttpMessageHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, HttpResponseMessage> _handler;

            public StubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> handler)
            {
                _handler = handler;
            }

            protected override Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                return Task.FromResult(_handler(request));
            }
        }

        private static IConfiguration BuildConfig(string? apiKey)
        {
            var dict = new Dictionary<string, string?>();
            if (apiKey != null)
            {
                dict["YouTube:ApiKey"] = apiKey;
            }

            return new ConfigurationBuilder()
                .AddInMemoryCollection(dict)
                .Build();
        }

        [Fact]
        public async Task GetBroadcastInfoAsync_WhenApiKeyMissing_ReturnsNull()
        {
            var client = new HttpClient(new StubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)));
            var service = new YouTubeBroadcastService(client, BuildConfig(null));

            var result = await service.GetBroadcastInfoAsync("https://youtu.be/dQw4w9WgXcQ");

            Assert.Null(result);
        }

        [Fact]
        public async Task GetBroadcastInfoAsync_WhenVideoNotFound_ReturnsExistsFalse()
        {
            const string json = """{ "items": [] }""";
            var client = new HttpClient(new StubHttpMessageHandler(_ =>
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                }));

            var service = new YouTubeBroadcastService(client, BuildConfig("test-api-key"));

            var result = await service.GetBroadcastInfoAsync("https://youtu.be/dQw4w9WgXcQ");

            Assert.NotNull(result);
            Assert.False(result.Exists);
        }

        [Fact]
        public async Task GetBroadcastInfoAsync_WhenLiveBroadcast_ParsesStatusAndTimestamps()
        {
            const string json = """
            {
              "items": [
                {
                  "snippet": { "liveBroadcastContent": "live" },
                  "liveStreamingDetails": {
                    "scheduledStartTime": "2026-12-10T18:00:00Z",
                    "actualStartTime": "2026-12-10T18:05:00Z"
                  }
                }
              ]
            }
            """;

            var client = new HttpClient(new StubHttpMessageHandler(_ =>
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                }));

            var service = new YouTubeBroadcastService(client, BuildConfig("test-api-key"));

            var result = await service.GetBroadcastInfoAsync("https://www.youtube.com/watch?v=dQw4w9WgXcQ");

            Assert.NotNull(result);
            Assert.True(result.Exists);
            Assert.Equal(PerformanceStatus.Live, result.Status);
            Assert.Equal(new DateTime(2026, 12, 10, 18, 0, 0, DateTimeKind.Utc), result.ScheduledStartUtc);
            Assert.Equal(new DateTime(2026, 12, 10, 18, 5, 0, DateTimeKind.Utc), result.ActualStartUtc);
            Assert.Null(result.ActualEndUtc);
        }
    }
}