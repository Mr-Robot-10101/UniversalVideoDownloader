using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace YouTubeShortsDownloader.Services
{
    public sealed class InvalidUrlException : Exception
    {
        public InvalidUrlException(string message) : base(message) { }
    }

    public static class UrlHelper
    {
        private static readonly HashSet<string> VideoPlatformHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "youtube.com", "www.youtube.com", "m.youtube.com", "music.youtube.com",
            "youtu.be", "www.youtu.be", "youtube-nocookie.com", "www.youtube-nocookie.com",
            "tiktok.com", "www.tiktok.com", "vm.tiktok.com", "vt.tiktok.com",
            "instagram.com", "www.instagram.com",
            "facebook.com", "www.facebook.com", "m.facebook.com", "fb.watch", "web.facebook.com",
            "twitter.com", "www.twitter.com", "x.com", "www.x.com", "mobile.twitter.com",
            "reddit.com", "www.reddit.com", "old.reddit.com", "v.redd.it",
            "vimeo.com", "www.vimeo.com", "player.vimeo.com",
            "twitch.tv", "www.twitch.tv", "clips.twitch.tv",
            "dailymotion.com", "www.dailymotion.com", "dai.ly",
            "pinterest.com", "www.pinterest.com", "pin.it",
            "threads.net", "www.threads.net", "threads.com", "www.threads.com",
            "linkedin.com", "www.linkedin.com",
            "rumble.com", "www.rumble.com",
            "kick.com", "www.kick.com",
            "bilibili.com", "www.bilibili.com", "b23.tv",
            "streamable.com", "www.streamable.com",
            "soundcloud.com", "www.soundcloud.com", "on.soundcloud.com",
            "snapchat.com", "www.snapchat.com", "t.snapchat.com",
            "vk.com", "www.vk.com", "vkvideo.ru",
            "ted.com", "www.ted.com",
            "bandcamp.com",
        };

        /// <summary>
        /// Validate and normalize ANY web video URL (YouTube, TikTok, Instagram, Facebook, X, Reddit, Vimeo, etc.).
        /// </summary>
        public static string NormalizeVideoUrl(string? rawUrl)
        {
            var url = (rawUrl ?? "").Trim();
            if (string.IsNullOrEmpty(url))
                throw new InvalidUrlException("Please enter a video URL.");

            if (url.Contains(" ") || url.Contains("\n") || url.Contains("\r"))
                throw new InvalidUrlException("Please enter a valid single video URL without spaces.");

            if (!Regex.IsMatch(url, @"^https?://", RegexOptions.IgnoreCase))
            {
                // Require at least one dot or localhost-like structure before auto-prepending https://
                if (!url.Contains("."))
                    throw new InvalidUrlException("Please enter a valid video URL (e.g. https://...).");
                url = "https://" + url;
            }

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
                || string.IsNullOrWhiteSpace(uri.Host)
                || !uri.Host.Contains("."))
            {
                throw new InvalidUrlException("Please enter a valid http:// or https:// video URL.");
            }

            return uri.AbsoluteUri;
        }

        /// <summary>
        /// Backward-compatible alias for universal web video URL validation.
        /// </summary>
        public static string NormalizeYouTubeUrl(string? rawUrl) => NormalizeVideoUrl(rawUrl);

        /// <summary>
        /// Returns true when a copied clipboard string looks like a shareable video/media link
        /// (prevents firing yt-dlp on random non-video links like google.com).
        /// </summary>
        public static bool IsAutoClipboardVideoUrl(string? rawUrl)
        {
            try
            {
                var normalized = NormalizeVideoUrl(rawUrl);
                var uri = new Uri(normalized);
                var host = uri.Host.ToLowerInvariant();
                if (VideoPlatformHosts.Contains(host))
                    return true;

                // Also match subdomains of known platforms (e.g. *.tiktok.com, *.bandcamp.com)
                foreach (var known in VideoPlatformHosts)
                {
                    if (host.EndsWith("." + known, StringComparison.OrdinalIgnoreCase))
                        return true;
                }

                var lower = normalized.ToLowerInvariant();
                if (lower.Contains("/shorts/") || lower.Contains("/reel/") || lower.Contains("/reels/")
                    || lower.Contains("/video/") || lower.Contains("/videos/") || lower.Contains("/watch")
                    || lower.Contains("/clip/") || lower.EndsWith(".mp4") || lower.EndsWith(".webm")
                    || lower.EndsWith(".mov") || lower.EndsWith(".m3u8"))
                {
                    return true;
                }

                return false;
            }
            catch
            {
                return false;
            }
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes <= 0)
                return "Auto";

            double size = bytes;
            string[] units = { "B", "KB", "MB", "GB" };
            int idx = 0;
            while (size >= 1024.0 && idx < units.Length - 1)
            {
                size /= 1024.0;
                idx++;
            }
            return idx == 0 ? $"~{(long)size} B" : $"~{size:0.0} {units[idx]}";
        }

        public static string FormatDuration(int seconds)
        {
            if (seconds <= 0)
                return "0:00";
            var ts = TimeSpan.FromSeconds(seconds);
            return ts.TotalHours >= 1
                ? $"{(int)ts.TotalHours}:{ts.Minutes:00}:{ts.Seconds:00}"
                : $"{ts.Minutes}:{ts.Seconds:00}";
        }

        public static string FormatViews(long? views)
        {
            if (!views.HasValue)
                return "";
            long v = views.Value;
            if (v >= 1_000_000) return $"{v / 1_000_000.0:0.0}M views";
            if (v >= 1_000) return $"{v / 1_000.0:0.0}K views";
            return $"{v} views";
        }

        public static string? ClassifyMediaStream(string url, string contentType, long contentLength)
        {
            var lower = (url ?? "").ToLowerInvariant();
            var ct = (contentType ?? "").ToLowerInvariant();

            if (lower.Contains(".ts?") || lower.EndsWith(".ts")
                || lower.Contains(".m4s?") || lower.EndsWith(".m4s")
                || lower.Contains(".vtt") || lower.EndsWith(".vtt")
                || lower.Contains(".srt") || lower.EndsWith(".srt")
                || lower.Contains(".jpg") || lower.Contains(".png") || lower.Contains(".webp"))
            {
                return null;
            }

            if (ct.Contains("mpegurl") || lower.Contains(".m3u8"))
                return "HLS";

            if (ct.Contains("dash+xml") || lower.Contains(".mpd"))
                return "DASH";

            if (ct.StartsWith("video/") || lower.Contains(".mp4") || lower.Contains(".webm") || lower.Contains(".mov"))
            {
                if (contentLength > 0 && contentLength < 150_000)
                    return null;
                return "MP4";
            }

            return null;
        }
    }
}
