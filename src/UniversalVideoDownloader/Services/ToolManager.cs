using System;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using YouTubeShortsDownloader.Models;

namespace YouTubeShortsDownloader.Services
{
    public static class ToolManager
    {
        private const string FfmpegZipUrl = "https://www.gyan.dev/ffmpeg/builds/ffmpeg-release-essentials.zip";

        private static string LocalToolsDir => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "YouTubeShortsDownloader",
            "tools");

        public static string? FindYtDlp()
        {
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string[] candidates =
            {
                Path.Combine(baseDir, "yt-dlp.exe"),
                Path.Combine(baseDir, "tools", "yt-dlp.exe"),
                Path.Combine(LocalToolsDir, "yt-dlp.exe"),
            };

            foreach (var c in candidates)
            {
                if (File.Exists(c))
                    return c;
            }

            return FindOnPath("yt-dlp.exe");
        }

        public static string? FindFfmpeg()
        {
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string[] candidates =
            {
                Path.Combine(baseDir, "ffmpeg.exe"),
                Path.Combine(baseDir, "tools", "ffmpeg.exe"),
                Path.Combine(LocalToolsDir, "ffmpeg.exe"),
            };

            foreach (var c in candidates)
            {
                if (File.Exists(c))
                    return c;
            }

            return FindOnPath("ffmpeg.exe");
        }

        public static async Task<string> EnsureFfmpegAsync(
            IProgress<DownloadProgressInfo>? progress,
            CancellationToken ct)
        {
            var existing = FindFfmpeg();
            if (!string.IsNullOrEmpty(existing))
                return existing!;

            Directory.CreateDirectory(LocalToolsDir);
            var targetExe = Path.Combine(LocalToolsDir, "ffmpeg.exe");
            var tempZip = Path.Combine(Path.GetTempPath(), $"ytsd_ffmpeg_{Guid.NewGuid():N}.zip");

            try
            {
                progress?.Report(new DownloadProgressInfo
                {
                    Phase = "ffmpeg",
                    Percent = 0,
                    Message = "First-time setup: downloading FFmpeg for HD/MP3 support..."
                });

                using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) })
                using (var resp = await http.GetAsync(FfmpegZipUrl, HttpCompletionOption.ResponseHeadersRead, ct))
                {
                    resp.EnsureSuccessStatusCode();
                    var total = resp.Content.Headers.ContentLength ?? 0;

                    using (var src = await resp.Content.ReadAsStreamAsync())
                    using (var dst = new FileStream(tempZip, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
                    {
                        var buffer = new byte[81920];
                        long readTotal = 0;
                        int read;
                        while ((read = await src.ReadAsync(buffer, 0, buffer.Length, ct)) > 0)
                        {
                            await dst.WriteAsync(buffer, 0, read, ct);
                            readTotal += read;
                            double pct = total > 0 ? Math.Min(90.0, readTotal * 90.0 / total) : 25.0;
                            progress?.Report(new DownloadProgressInfo
                            {
                                Phase = "ffmpeg",
                                Percent = pct,
                                Message = $"Downloading FFmpeg: {readTotal / 1048576.0:0.0} MB" +
                                          (total > 0 ? $" / {total / 1048576.0:0.0} MB" : "")
                            });
                        }
                    }
                }

                progress?.Report(new DownloadProgressInfo
                {
                    Phase = "ffmpeg",
                    Percent = 94,
                    Message = "Extracting ffmpeg.exe..."
                });

                await Task.Run(() =>
                {
                    using (var archive = ZipFile.OpenRead(tempZip))
                    {
                        ZipArchiveEntry? ffmpegEntry = null;
                        foreach (var entry in archive.Entries)
                        {
                            if (entry.Name.Equals("ffmpeg.exe", StringComparison.OrdinalIgnoreCase))
                            {
                                ffmpegEntry = entry;
                                break;
                            }
                        }

                        if (ffmpegEntry == null)
                            throw new InvalidOperationException("ffmpeg.exe was not found inside the downloaded archive.");

                        var tmpOut = targetExe + ".tmp";
                        ffmpegEntry.ExtractToFile(tmpOut, true);
                        if (File.Exists(targetExe))
                            File.Delete(targetExe);
                        File.Move(tmpOut, targetExe);
                    }
                }, ct);

                progress?.Report(new DownloadProgressInfo
                {
                    Phase = "ffmpeg",
                    Percent = 100,
                    Message = "FFmpeg installed successfully."
                });

                return targetExe;
            }
            finally
            {
                try
                {
                    if (File.Exists(tempZip))
                        File.Delete(tempZip);
                }
                catch
                {
                    // Ignore temp cleanup failure
                }
            }
        }

        private static string? FindOnPath(string exeName)
        {
            var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (var dir in pathEnv.Split(Path.PathSeparator))
            {
                if (string.IsNullOrWhiteSpace(dir))
                    continue;
                try
                {
                    var full = Path.Combine(dir.Trim(), exeName);
                    if (File.Exists(full))
                        return full;
                }
                catch
                {
                    // Ignore malformed PATH entry
                }
            }
            return null;
        }
    }
}
