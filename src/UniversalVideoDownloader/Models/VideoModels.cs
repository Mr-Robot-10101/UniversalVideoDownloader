using System.Collections.Generic;

namespace YouTubeShortsDownloader.Models
{
    public sealed class ResolutionOption
    {
        public string Key { get; set; } = "";
        public string Label { get; set; } = "";
        public string ShortTitle { get; set; } = "";
        public string BadgeText { get; set; } = "";
        public string BadgeKind { get; set; } = "standard"; // primary | accent | standard
        public string SpecText { get; set; } = "";
        public int ResolutionTier { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public int Fps { get; set; }
        public string Ext { get; set; } = "mp4";
        public string ExtUpper => Ext.ToUpperInvariant();
        public string FormatId { get; set; } = "";
        public bool HasAudio { get; set; }
        public bool IsAudioOnly { get; set; }
        public long EstimatedSizeBytes { get; set; }
        public string SizeText { get; set; } = "Auto";
    }

    public sealed class VideoInfo
    {
        public string Url { get; set; } = "";
        public string VideoId { get; set; } = "";
        public string Title { get; set; } = "";
        public string Uploader { get; set; } = "";
        public int Duration { get; set; }
        public string ThumbnailUrl { get; set; } = "";
        public bool IsShort { get; set; }
        public string Platform { get; set; } = "VIDEO";
        public long? ViewCount { get; set; }
        public string? UserAgent { get; set; }
        public Dictionary<string, string> CustomHeaders { get; set; } = new Dictionary<string, string>();
        public List<ResolutionOption> Options { get; set; } = new List<ResolutionOption>();
    }

    public sealed class CapturedStreamItem
    {
        public string StreamUrl { get; set; } = "";
        public string Referer { get; set; } = "";
        public string Origin { get; set; } = "";
        public string UserAgent { get; set; } = "";
        public string CookieHeader { get; set; } = "";
        public string PageTitle { get; set; } = "";
        public string KindLabel { get; set; } = "HLS"; // HLS | MP4 | DASH
        public long SizeBytes { get; set; }
        public string SizeText { get; set; } = "";
        public string HostLabel { get; set; } = "";
        public string ShortUrl { get; set; } = "";
    }

    public sealed class DownloadProgressInfo
    {
        public string Phase { get; set; } = "downloading"; // ffmpeg | downloading | processing | done
        public double Percent { get; set; }
        public string Message { get; set; } = "";
    }
}
