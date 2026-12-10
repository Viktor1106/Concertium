using Concertium.Helpers;

namespace Concertium.Tests
{
    public class YouTubeUrlHelperTests
    {
        [Theory]
        [InlineData("https://www.youtube.com/watch?v=dQw4w9WgXcQ", "dQw4w9WgXcQ")]
        [InlineData("https://youtu.be/dQw4w9WgXcQ?si=12345", "dQw4w9WgXcQ")]
        [InlineData("https://www.youtube.com/live/dQw4w9WgXcQ", "dQw4w9WgXcQ")]
        [InlineData("https://m.youtube.com/embed/dQw4w9WgXcQ", "dQw4w9WgXcQ")]
        public void TryExtractVideoId_ValidUrls_ExtractsExpectedId(string url, string expectedId)
        {
            bool result = YouTubeUrlHelper.TryExtractVideoId(url, out string videoId);

            Assert.True(result);
            Assert.Equal(expectedId, videoId);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("not-a-url")]
        [InlineData("ftp://youtube.com/watch?v=dQw4w9WgXcQ")]
        [InlineData("https://vimeo.com/123456789")]
        [InlineData("https://www.youtube.com/watch?v=short")]
        public void TryExtractVideoId_InvalidUrls_ReturnsFalse(string? url)
        {
            bool result = YouTubeUrlHelper.TryExtractVideoId(url, out string videoId);

            Assert.False(result);
            Assert.Equal(string.Empty, videoId);
        }
    }
}