using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using YouTubeShortsDownloader.Models;
using YouTubeShortsDownloader.Services;

namespace YouTubeShortsDownloader.Tests
{
    internal static class Program
    {
        private static int _passed = 0;

        private static void AssertTrue(bool cond, string name)
        {
            if (!cond)
                throw new Exception("Assertion failed: " + name);
            _passed++;
            Console.WriteLine($"[PASS] {name}");
        }

        private static void AssertEqual<T>(T actual, T expected, string name)
        {
            if (!EqualityComparer<T>.Default.Equals(actual, expected))
                throw new Exception($"Assertion failed ({name}): expected '{expected}', got '{actual}'");
            _passed++;
            Console.WriteLine($"[PASS] {name}");
        }

        public static void Main(string[] args)
        {
            // 1. Universal URL Validation & Auto-Clipboard Detection Tests
            AssertEqual(
                UrlHelper.NormalizeVideoUrl("https://www.youtube.com/shorts/dQw4w9WgXcQ"),
                "https://www.youtube.com/shorts/dQw4w9WgXcQ",
                "Valid YouTube Shorts URL");

            AssertEqual(
                UrlHelper.NormalizeVideoUrl("tiktok.com/@creator/video/123456"),
                "https://tiktok.com/@creator/video/123456",
                "TikTok URL without scheme");

            AssertEqual(
                UrlHelper.NormalizeVideoUrl("https://www.instagram.com/reel/ABC123/"),
                "https://www.instagram.com/reel/ABC123/",
                "Instagram Reel URL");

            AssertEqual(
                UrlHelper.NormalizeVideoUrl("https://www.facebook.com/watch/?v=99999"),
                "https://www.facebook.com/watch/?v=99999",
                "Facebook Watch URL");

            AssertTrue(UrlHelper.IsAutoClipboardVideoUrl("https://www.tiktok.com/@u/video/1"), "Auto-clipboard accepts TikTok");
            AssertTrue(UrlHelper.IsAutoClipboardVideoUrl("https://www.instagram.com/reel/xyz/"), "Auto-clipboard accepts Instagram");
            AssertTrue(UrlHelper.IsAutoClipboardVideoUrl("https://cdn.example.com/clip.mp4"), "Auto-clipboard accepts direct MP4");
            AssertTrue(!UrlHelper.IsAutoClipboardVideoUrl("https://www.google.com/search?q=hello"), "Auto-clipboard ignores Google search");

            bool invalidRejected = false;
            try { UrlHelper.NormalizeVideoUrl("hello world not a url"); }
            catch (InvalidUrlException) { invalidRejected = true; }
            AssertTrue(invalidRejected, "Invalid text with spaces rejected");

            bool noDotRejected = false;
            try { UrlHelper.NormalizeVideoUrl("notadomain"); }
            catch (InvalidUrlException) { noDotRejected = true; }
            AssertTrue(noDotRejected, "Plain word without domain rejected");

            bool emptyRejected = false;
            try { UrlHelper.NormalizeVideoUrl("   "); }
            catch (InvalidUrlException) { emptyRejected = true; }
            AssertTrue(emptyRejected, "Empty URL rejected");

            // 2. Vertical Shorts Resolution Mapping
            var formats = new List<DownloaderService.FormatEntry>
            {
                new DownloaderService.FormatEntry { FormatId = "140", Ext = "m4a", Vcodec = "none", Acodec = "mp4a.40.2", Abr = 128, Filesize = 600_000 },
                new DownloaderService.FormatEntry { FormatId = "248", Ext = "webm", Vcodec = "vp9", Acodec = "none", Width = 1080, Height = 1920, Fps = 60, Tbr = 2400, Filesize = 5_000_000 },
                new DownloaderService.FormatEntry { FormatId = "299", Ext = "mp4", Vcodec = "avc1.64002a", Acodec = "none", Width = 1080, Height = 1920, Fps = 60, Tbr = 2200, Filesize = 4_800_000 },
                new DownloaderService.FormatEntry { FormatId = "136", Ext = "mp4", Vcodec = "avc1.4d401f", Acodec = "none", Width = 720, Height = 1280, Fps = 30, Tbr = 1100, Filesize = 2_200_000 },
                new DownloaderService.FormatEntry { FormatId = "18", Ext = "mp4", Vcodec = "avc1.42001E", Acodec = "mp4a.40.2", Width = 360, Height = 640, Fps = 30, Tbr = 500, Filesize = 1_200_000 },
            };

            var opts = DownloaderService.BuildResolutionOptions(formats);
            AssertEqual(opts.Count, 5, "3 video tiers + MP3 + M4A");
            AssertEqual(opts[0].ResolutionTier, 1080, "Vertical 1080x1920 maps to 1080p");
            AssertEqual(opts[0].FormatId, "299", "Prefers avc1 (299) over vp9 (248)");
            AssertEqual(opts[0].BadgeText, "FULL HD", "1080p badge is FULL HD");
            AssertEqual(opts[0].EstimatedSizeBytes, 5_400_000L, "Estimated size includes audio");
            AssertEqual(opts[3].Key, "audio_mp3", "Includes MP3 audio option");
            AssertEqual(opts[4].Key, "audio_m4a", "Includes M4A audio option");

            // 3. Formatting helpers
            AssertEqual(UrlHelper.FormatDuration(65), "1:05", "FormatDuration 65s");
            AssertEqual(UrlHelper.FormatBytes(5 * 1024 * 1024), "~5.0 MB", "FormatBytes 5MB");

            // 4. Direct HTTPS preferred over m3u8 + bitrate*duration fallback + ultrawide mapping
            var hlsVsDirect = new List<DownloaderService.FormatEntry>
            {
                new DownloaderService.FormatEntry { FormatId = "140", Ext = "m4a", Protocol = "https", Vcodec = "none", Acodec = "mp4a.40.2", Abr = 128, Tbr = 128, Filesize = 0 },
                new DownloaderService.FormatEntry { FormatId = "312", Ext = "mp4", Protocol = "m3u8_native", Vcodec = "avc1", Acodec = "none", Width = 1920, Height = 826, Fps = 24, Tbr = 7200, Filesize = 0 },
                new DownloaderService.FormatEntry { FormatId = "299", Ext = "mp4", Protocol = "https", Vcodec = "avc1", Acodec = "none", Width = 1920, Height = 826, Fps = 24, Tbr = 3500, Filesize = 8_000_000 },
                new DownloaderService.FormatEntry { FormatId = "605", Ext = "mp4", Protocol = "https", Vcodec = "vp9", Acodec = "none", Width = 3840, Height = 1650, Fps = 24, Tbr = 8000, Filesize = 0 },
            };
            var uwOpts = DownloaderService.BuildResolutionOptions(hlsVsDirect, durationSeconds: 20);
            AssertEqual(uwOpts[0].ResolutionTier, 2160, "Ultrawide 3840x1650 maps to 2160p");
            AssertTrue(uwOpts[0].EstimatedSizeBytes > 0, "Bitrate fallback computes non-zero size");
            AssertEqual(uwOpts[1].ResolutionTier, 1080, "Ultrawide 1920x826 maps to 1080p");
            AssertEqual(uwOpts[1].FormatId, "299", "Prefers direct HTTPS (299) over m3u8 (312)");
            AssertTrue(uwOpts[1].SizeText != "Auto", "Direct stream shows MB size instead of Auto");

            // 5. Localization (EN & SI)
            AssertTrue(LocalizationService.Get("en", "DownloadSelected") == "Download Selected", "EN DownloadSelected");
            AssertTrue(LocalizationService.Get("si", "DownloadSelected") == "බාගත කරන්න", "SI DownloadSelected");
            AssertTrue(LocalizationService.Get("si", "ColSize") == "ප්‍රමාණය", "SI ColSize");
            AssertTrue(LocalizationService.Get("en", "NotifyCompleteTitle") == "Download Complete", "EN NotifyCompleteTitle");
            AssertTrue(LocalizationService.Get("si", "NotifyCompleteTitle") == "බාගත කිරීම අවසන්", "SI NotifyCompleteTitle");

            // 6. Live progress ratio mapping (two-stream video + audio)
            var pVid = DownloaderService.ParseProgressLine("YTSD|500|1000|NA|1048576|1", streamIndex: 1, expectTwoStreams: true);
            AssertTrue(pVid != null && Math.Abs(pVid.Percent - 43.5) < 0.2, "Video 50% maps to ~43.5%");
            AssertTrue(pVid != null && pVid.Message.Contains("Video:") && pVid.Message.Contains("50%"), "Video message shows stream ratio");

            var pAud = DownloaderService.ParseProgressLine("YTSD|500|1000|NA|1048576|0", streamIndex: 2, expectTwoStreams: true);
            AssertTrue(pAud != null && Math.Abs(pAud.Percent - 89.0) < 0.2, "Audio 50% maps to ~89%");
            AssertTrue(pAud != null && pAud.Message.Contains("Audio:") && pAud.Message.Contains("50%"), "Audio message shows stream ratio");

            // 7. Generic/social formats without explicit pixel width/height or codec metadata
            var genericFormats = new List<DownloaderService.FormatEntry>
            {
                new DownloaderService.FormatEntry { FormatId = "mp4-hd", Ext = "mp4", Protocol = "https", FormatNote = "hd", Vcodec = "", Acodec = "", Width = 0, Height = 0, Filesize = 3_500_000 },
                new DownloaderService.FormatEntry { FormatId = "direct", Ext = "mp4", Protocol = "https", FormatNote = "", Vcodec = "unknown", Acodec = "unknown", Width = 0, Height = 0, Filesize = 2_000_000 },
                new DownloaderService.FormatEntry { FormatId = "sb0", Ext = "mhtml", Protocol = "https", Vcodec = "none", Acodec = "none" },
            };
            var genOpts = DownloaderService.BuildResolutionOptions(genericFormats, durationSeconds: 15);
            AssertEqual(genOpts.Count, 4, "Generic formats exclude mhtml and keep HD + Original + MP3 + M4A");
            AssertEqual(genOpts[0].ShortTitle, "720p", "FormatNote 'hd' maps to 720p");
            AssertEqual(genOpts[1].ShortTitle, "Original", "Unknown resolution maps to Original");
            AssertEqual(genOpts[1].BadgeText, "BEST", "Original tier badge is BEST");

            // 8. MediaStream classifier & Unsupported URL detector
            AssertEqual(UrlHelper.ClassifyMediaStream("https://cdn.site/master.m3u8?t=1", "", 0), "HLS", "Detects HLS m3u8");
            AssertEqual(UrlHelper.ClassifyMediaStream("https://cdn.site/video.mp4", "video/mp4", 5_000_000), "MP4", "Detects MP4 video");
            AssertTrue(UrlHelper.ClassifyMediaStream("https://cdn.site/seg-1.ts", "video/mp2t", 100_000) == null, "Ignores .ts chunk");
            AssertTrue(UrlHelper.ClassifyMediaStream("https://cdn.site/pixel.mp4", "video/mp4", 12_000) == null, "Ignores tiny <150KB clip");
            AssertTrue(DownloaderService.IsUnsupportedOrNoVideoError("ERROR: Unsupported URL: https://dramadunyam.com/..."), "Detects unsupported URL error");

            Console.WriteLine($"All {_passed} tests passed.");

            if (args != null && args.Contains("--live"))
            {
                RunLiveProgressCheck();
            }
        }

        private static void RunLiveProgressCheck()
        {
            Console.WriteLine("Running live DownloadVideoAsync progress check...");
            var tmpDir = Path.Combine(Path.GetTempPath(), "ytsd_live_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tmpDir);
            try
            {
                var svc = new DownloaderService();
                var info = svc.FetchVideoInfoAsync("https://www.youtube.com/watch?v=jNQXAC9IVRw", CancellationToken.None).GetAwaiter().GetResult();
                var opt = info.Options.Last(o => !o.IsAudioOnly);
                var events = new List<DownloadProgressInfo>();
                var progress = new Progress<DownloadProgressInfo>(p =>
                {
                    lock (events) { events.Add(p); }
                    Console.WriteLine($"  [PROGRESS] {p.Phase} | {p.Percent:0.0}% | {p.Message}");
                });
                var saved = svc.DownloadVideoAsync(info, opt, tmpDir, progress, CancellationToken.None).GetAwaiter().GetResult();
                Thread.Sleep(250);
                Console.WriteLine($"Live saved: {Path.GetFileName(saved)} ({new FileInfo(saved).Length} bytes), progress events: {events.Count}");
                AssertTrue(events.Any(e => e.Phase == "downloading" && e.Percent > 5 && e.Percent < 95), "Received intermediate download % events");
            }
            finally
            {
                try { Directory.Delete(tmpDir, true); } catch { }
            }
        }
    }
}
