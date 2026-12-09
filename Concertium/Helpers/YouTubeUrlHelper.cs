using System.Text.RegularExpressions;

namespace Concertium.Helpers
{
    public static partial class YouTubeUrlHelper
    {
        [GeneratedRegex(@"^[a-zA-Z0-9_-]{11}$")]
        private static partial Regex VideoIdRegex();

        public static bool TryExtractVideoId(string? url, out string videoId)
        {
            videoId = string.Empty;

            if (string.IsNullOrWhiteSpace(url) ||
                !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
            {
                return false;
            }

            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            {
                return false;
            }

            string host = uri.Host.ToLowerInvariant();
            string? candidate = null;

            if (host == "youtu.be")
            {
                candidate = uri.AbsolutePath.Trim('/').Split('/')[0];
            }
            else if (host is "youtube.com" or "www.youtube.com" or "m.youtube.com")
            {
                string path = uri.AbsolutePath.TrimEnd('/');

                if (path.Equals("/watch", StringComparison.OrdinalIgnoreCase))
                {
                    candidate = ExtractQueryParameter(uri.Query, "v");
                }
                else if (path.StartsWith("/live/", StringComparison.OrdinalIgnoreCase) ||
                         path.StartsWith("/embed/", StringComparison.OrdinalIgnoreCase))
                {
                    var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
                    if (segments.Length >= 2)
                    {
                        candidate = segments[1];
                    }
                }
            }

            if (string.IsNullOrEmpty(candidate) || !VideoIdRegex().IsMatch(candidate))
            {
                return false;
            }

            videoId = candidate;
            return true;
        }

        private static string? ExtractQueryParameter(string query, string key)
        {
            if (string.IsNullOrEmpty(query))
            {
                return null;
            }

            foreach (var pair in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = pair.Split('=', 2);
                if (parts.Length == 2 && parts[0].Equals(key, StringComparison.OrdinalIgnoreCase))
                {
                    return Uri.UnescapeDataString(parts[1]);
                }
            }

            return null;
        }

        public static string? GetEmbedUrl(string? url)
        {
            return TryExtractVideoId(url, out string videoId)
                ? $"https://www.youtube.com/embed/{videoId}"
                : null;
        }
    }
}