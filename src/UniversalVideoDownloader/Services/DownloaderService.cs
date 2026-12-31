using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using YouTubeShortsDownloader.Models;

namespace YouTubeShortsDownloader.Services
{
    public sealed class DownloaderService
    {
        private static readonly int[] StandardTiers = { 2160, 1440, 1080, 720, 480, 360, 240, 144 };

        private static readonly Dictionary<int, string> TierLabels = new Dictionary<int, string>
        {
            { 2160, "2160p (4K UHD)" },
            { 1440, "1440p (2K QHD)" },
            { 1080, "1080p (Full HD)" },
            { 720, "720p (HD)" },
            { 480, "480p (SD)" },
            { 360, "360p" },
            { 240, "240p" },
            { 144, "144p" },
        };

        public static bool IsUnsupportedOrNoVideoError(string? message)
        {
            if (string.IsNullOrWhiteSpace(message))
                return false;
            var m = message!;
            return m.IndexOf("Unsupported URL", StringComparison.OrdinalIgnoreCase) >= 0
                || m.IndexOf("No video formats found", StringComparison.OrdinalIgnoreCase) >= 0
                || m.IndexOf("Unable to extract", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public async Task<VideoInfo> FetchVideoInfoAsync(
            string rawUrl,
            CancellationToken ct,
            string? userAgent = null,
            Dictionary<string, string>? customHeaders = null,
            string? overrideTitle = null,
            string? overridePlatform = null)
        {
            var url = UrlHelper.NormalizeVideoUrl(rawUrl);
            var ytDlp = ToolManager.FindYtDlp()
                ?? throw new FileNotFoundException("yt-dlp.exe was not found next to the application.");

            var argSb = new StringBuilder();
            argSb.Append("--dump-single-json --no-playlist --skip-download --no-warnings ");
            AppendHeaderArgs(argSb, userAgent, customHeaders);
            argSb.Append($"\"{url}\"");

            var (exitCode, stdout, stderr) = await RunProcessCaptureAsync(ytDlp, argSb.ToString(), ct);

            if (exitCode != 0 || string.IsNullOrWhiteSpace(stdout))
            {
                var err = string.IsNullOrWhiteSpace(stderr) ? "Could not fetch video information." : stderr.Trim();
                throw new InvalidOperationException(err);
            }

            using var doc = JsonDocument.Parse(stdout);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                throw new InvalidOperationException("Unexpected response from yt-dlp.");

            var formats = new List<FormatEntry>();
            if (root.TryGetProperty("formats", out var formatsEl) && formatsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in formatsEl.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object)
                        continue;
                    formats.Add(new FormatEntry
                    {
                        FormatId = GetStr(item, "format_id"),
                        Ext = GetStr(item, "ext"),
                        Protocol = GetStr(item, "protocol"),
                        FormatNote = GetStr(item, "format_note"),
                        Resolution = GetStr(item, "resolution"),
                        Vcodec = GetStr(item, "vcodec", ""),
                        Acodec = GetStr(item, "acodec", ""),
                        Width = GetInt(item, "width"),
                        Height = GetInt(item, "height"),
                        Fps = GetDouble(item, "fps"),
                        Abr = GetDouble(item, "abr"),
                        Tbr = GetDouble(item, "tbr"),
                        Filesize = GetLong(item, "filesize"),
                        FilesizeApprox = GetLong(item, "filesize_approx"),
                    });
                }
            }

            // Generic/direct video URLs sometimes provide only top-level metadata without a formats array
            if (formats.Count == 0 && (!string.IsNullOrEmpty(GetStr(root, "url")) || !string.IsNullOrEmpty(GetStr(root, "ext"))))
            {
                formats.Add(new FormatEntry
                {
                    FormatId = GetStr(root, "format_id", "best"),
                    Ext = GetStr(root, "ext", "mp4"),
                    Protocol = GetStr(root, "protocol", "https"),
                    FormatNote = GetStr(root, "format_note"),
                    Resolution = GetStr(root, "resolution"),
                    Vcodec = GetStr(root, "vcodec", "unknown"),
                    Acodec = GetStr(root, "acodec", "unknown"),
                    Width = GetInt(root, "width"),
                    Height = GetInt(root, "height"),
                    Fps = GetDouble(root, "fps"),
                    Abr = GetDouble(root, "abr"),
                    Tbr = GetDouble(root, "tbr"),
                    Filesize = GetLong(root, "filesize"),
                    FilesizeApprox = GetLong(root, "filesize_approx"),
                });
            }

            int width = GetInt(root, "width");
            int height = GetInt(root, "height");
            int duration = GetInt(root, "duration");

            var options = BuildResolutionOptions(formats, duration);
            if (options.Count == 0)
                throw new InvalidOperationException("No downloadable video or audio formats were found for this URL.");

            var extractorKey = GetStr(root, "extractor_key", GetStr(root, "extractor"));
            bool isShort = url.IndexOf("/shorts/", StringComparison.OrdinalIgnoreCase) >= 0
                || url.IndexOf("/reel/", StringComparison.OrdinalIgnoreCase) >= 0
                || url.IndexOf("/reels/", StringComparison.OrdinalIgnoreCase) >= 0
                || (height > width && width > 0 && duration > 0 && duration <= 180);

            var platform = !string.IsNullOrWhiteSpace(overridePlatform)
                ? overridePlatform!
                : DetectPlatformLabel(url, extractorKey, isShort);

            var rawTitle = GetStr(root, "title");
            var title = !string.IsNullOrWhiteSpace(overrideTitle) && (string.IsNullOrWhiteSpace(rawTitle) || rawTitle == "master" || rawTitle == "playlist" || rawTitle == "index")
                ? overrideTitle!
                : (string.IsNullOrWhiteSpace(rawTitle) ? (overrideTitle ?? "Web Video") : rawTitle);

            return new VideoInfo
            {
                Url = GetStr(root, "webpage_url", url),
                VideoId = GetStr(root, "id", "video"),
                Title = title,
                Uploader = GetStr(root, "uploader", GetStr(root, "channel", GetStr(root, "uploader_id", new Uri(url).Host))),
                Duration = duration,
                ThumbnailUrl = GetStr(root, "thumbnail"),
                IsShort = isShort,
                Platform = platform,
                ViewCount = GetNullableLong(root, "view_count"),
                UserAgent = userAgent,
                CustomHeaders = customHeaders != null ? new Dictionary<string, string>(customHeaders) : new Dictionary<string, string>(),
                Options = options,
            };
        }

        public sealed class FormatEntry
        {
            public string FormatId { get; set; } = "";
            public string Ext { get; set; } = "";
            public string Protocol { get; set; } = "";
            public string FormatNote { get; set; } = "";
            public string Resolution { get; set; } = "";
            public string Vcodec { get; set; } = "none";
            public string Acodec { get; set; } = "none";
            public int Width { get; set; }
            public int Height { get; set; }
            public double Fps { get; set; }
            public double Abr { get; set; }
            public double Tbr { get; set; }
            public long Filesize { get; set; }
            public long FilesizeApprox { get; set; }
            public long EffectiveSize => Filesize > 0 ? Filesize : FilesizeApprox;
        }

        private readonly struct FormatRank : IComparable<FormatRank>
        {
            public readonly int IsDirectHttp;
            public readonly int HasKnownSize;
            public readonly int HighFps;
            public readonly int Fps;
            public readonly int CodecPriority;
            public readonly int IsMp4;
            public readonly int HasAudio;
            public readonly double Tbr;

            public FormatRank(
                int isDirectHttp,
                int hasKnownSize,
                int highFps,
                int fps,
                int codecPriority,
                int isMp4,
                int hasAudio,
                double tbr)
            {
                IsDirectHttp = isDirectHttp;
                HasKnownSize = hasKnownSize;
                HighFps = highFps;
                Fps = fps;
                CodecPriority = codecPriority;
                IsMp4 = isMp4;
                HasAudio = hasAudio;
                Tbr = tbr;
            }

            public int CompareTo(FormatRank other)
            {
                int c = IsDirectHttp.CompareTo(other.IsDirectHttp);
                if (c != 0) return c;
                c = HasKnownSize.CompareTo(other.HasKnownSize);
                if (c != 0) return c;
                c = HighFps.CompareTo(other.HighFps);
                if (c != 0) return c;
                c = Fps.CompareTo(other.Fps);
                if (c != 0) return c;
                c = CodecPriority.CompareTo(other.CodecPriority);
                if (c != 0) return c;
                c = IsMp4.CompareTo(other.IsMp4);
                if (c != 0) return c;
                c = HasAudio.CompareTo(other.HasAudio);
                if (c != 0) return c;
                return Tbr.CompareTo(other.Tbr);
            }
        }

        private static long EstimateStreamBytes(FormatEntry f, int durationSeconds)
        {
            if (f.EffectiveSize > 0)
                return f.EffectiveSize;
            double rate = f.Tbr > 0 ? f.Tbr : f.Abr;
            if (durationSeconds > 0 && rate > 0)
                return (long)Math.Round(rate * 1000.0 / 8.0 * durationSeconds);
            return 0L;
        }

        public static List<ResolutionOption> BuildResolutionOptions(List<FormatEntry> formats, int durationSeconds = 0)
        {
            var bestAudio = PickBestAudioStream(formats);
            long bestAudioSize = bestAudio != null ? EstimateStreamBytes(bestAudio, durationSeconds) : 0L;

            var tierBest = new Dictionary<int, (FormatRank Rank, ResolutionOption Option)>();

            foreach (var f in formats)
            {
                var ext = (f.Ext ?? "").ToLowerInvariant();
                if (ext == "mhtml" || ext == "jpg" || ext == "jpeg" || ext == "png" || ext == "webp" || ext == "vtt" || ext == "srt")
                    continue;

                var vcodec = string.IsNullOrEmpty(f.Vcodec) ? "" : f.Vcodec;
                var acodec = string.IsNullOrEmpty(f.Acodec) ? "" : f.Acodec;
                bool isVideoExt = ext == "mp4" || ext == "webm" || ext == "mov" || ext == "mkv" || ext == "m4v" || ext == "flv" || ext == "ts";
                if (string.Equals(vcodec, "none", StringComparison.OrdinalIgnoreCase))
                    continue;
                if (string.IsNullOrEmpty(vcodec) && !isVideoExt)
                    continue;

                var protocol = (f.Protocol ?? "").ToLowerInvariant();
                bool isHls = protocol == "m3u8" || protocol == "m3u8_native";
                int width = f.Width;
                int height = f.Height;

                var formatId = f.FormatId ?? "";
                if (string.IsNullOrEmpty(formatId))
                    continue;

                bool hasAudio = !string.Equals(acodec, "none", StringComparison.OrdinalIgnoreCase);
                int tier = ResolveTier(width, height, f.FormatNote, f.Resolution);
                int fps = (int)Math.Round(f.Fps);

                long rawSize = EstimateStreamBytes(f, durationSeconds);
                long estSize = rawSize;
                if (!hasAudio && rawSize > 0 && bestAudioSize > 0)
                    estSize = rawSize + bestAudioSize;

                double tbr = f.Tbr;
                int isMp4 = ext == "mp4" ? 1 : 0;
                var rank = new FormatRank(
                    isDirectHttp: isHls ? 0 : 1,
                    hasKnownSize: f.EffectiveSize > 0 ? 1 : 0,
                    highFps: fps >= 50 ? 1 : 0,
                    fps: fps,
                    codecPriority: CodecPriority(vcodec),
                    isMp4: isMp4,
                    hasAudio: hasAudio ? 1 : 0,
                    tbr: tbr);

                if (!tierBest.TryGetValue(tier, out var existing) || rank.CompareTo(existing.Rank) > 0)
                {
                    bool isUnknownTier = tier <= 1;
                    var label = isUnknownTier
                        ? "Best Quality"
                        : (TierLabels.TryGetValue(tier, out var lbl) ? lbl : $"{tier}p");
                    var (badgeText, badgeKind) = GetBadgeMeta(tier, false);
                    var fpsPart = fps > 0 ? $" • {fps}fps" : "";
                    var specText = (width > 0 && height > 0)
                        ? $"{width}×{height}{fpsPart}"
                        : (!string.IsNullOrWhiteSpace(f.FormatNote) ? $"{f.FormatNote}{fpsPart}" : $"Original quality{fpsPart}");

                    var opt = new ResolutionOption
                    {
                        Key = isUnknownTier ? $"video_best_{formatId}" : $"video_{tier}",
                        Label = label,
                        ShortTitle = isUnknownTier ? "Original" : $"{tier}p",
                        BadgeText = badgeText,
                        BadgeKind = badgeKind,
                        SpecText = specText,
                        ResolutionTier = tier,
                        Width = width,
                        Height = height,
                        Fps = fps,
                        Ext = "mp4",
                        FormatId = formatId,
                        HasAudio = hasAudio,
                        IsAudioOnly = false,
                        EstimatedSizeBytes = estSize,
                        SizeText = UrlHelper.FormatBytes(estSize),
                    };
                    tierBest[tier] = (rank, opt);
                }
            }

            var options = tierBest.Values
                .Select(x => x.Option)
                .OrderByDescending(o => o.ResolutionTier)
                .ToList();

            bool hasAnyAudio = bestAudio != null || formats.Any(f => !string.IsNullOrEmpty(f.Acodec) && f.Acodec != "none");
            if (hasAnyAudio)
            {
                long mp3EstSize = durationSeconds > 0 ? durationSeconds * 192L * 1000L / 8L : bestAudioSize;
                options.Add(new ResolutionOption
                {
                    Key = "audio_mp3",
                    Label = "Audio Only (MP3)",
                    ShortTitle = "Audio MP3",
                    BadgeText = "AUDIO",
                    BadgeKind = "accent",
                    SpecText = "192 kbps stereo MP3",
                    ResolutionTier = 0,
                    Ext = "mp3",
                    FormatId = bestAudio != null && !string.IsNullOrEmpty(bestAudio.FormatId) ? bestAudio.FormatId : "bestaudio",
                    HasAudio = true,
                    IsAudioOnly = true,
                    EstimatedSizeBytes = mp3EstSize,
                    SizeText = UrlHelper.FormatBytes(mp3EstSize),
                });

                options.Add(new ResolutionOption
                {
                    Key = "audio_m4a",
                    Label = "Audio Only (M4A)",
                    ShortTitle = "Audio M4A",
                    BadgeText = "AUDIO",
                    BadgeKind = "accent",
                    SpecText = "Original AAC audio",
                    ResolutionTier = -1,
                    Ext = "m4a",
                    FormatId = bestAudio != null && !string.IsNullOrEmpty(bestAudio.FormatId) ? bestAudio.FormatId : "bestaudio",
                    HasAudio = true,
                    IsAudioOnly = true,
                    EstimatedSizeBytes = bestAudioSize,
                    SizeText = UrlHelper.FormatBytes(bestAudioSize),
                });
            }

            return options;
        }

        public async Task<string> DownloadVideoAsync(
            VideoInfo info,
            ResolutionOption option,
            string outputDir,
            IProgress<DownloadProgressInfo>? progress,
            CancellationToken ct)
        {
            var ytDlp = ToolManager.FindYtDlp()
                ?? throw new FileNotFoundException("yt-dlp.exe was not found next to the application.");

            Directory.CreateDirectory(outputDir);

            string? ffmpegPath = ToolManager.FindFfmpeg();
            bool needsFfmpeg = !option.HasAudio || option.IsAudioOnly;
            if (needsFfmpeg && string.IsNullOrEmpty(ffmpegPath))
            {
                ffmpegPath = await ToolManager.EnsureFfmpegAsync(progress, ct);
            }

            var tag = option.IsAudioOnly ? option.ExtUpper : (option.ResolutionTier > 0 ? $"{option.ResolutionTier}p" : "Best");
            var outTemplate = Path.Combine(outputDir, $"%(title).100s [%(id)s - {tag}].%(ext)s");
            var formatSelector = BuildFormatSelector(option);

            var sb = new StringBuilder();
            sb.Append($"--no-playlist --no-warnings --newline --progress --no-quiet --concurrent-fragments 4 --windows-filenames --force-overwrites ");
            AppendHeaderArgs(sb, info.UserAgent, info.CustomHeaders);
            sb.Append($"-f \"{formatSelector}\" ");
            sb.Append($"-o \"{outTemplate}\" ");
            sb.Append("--progress-template \"download:YTSD|%(progress.downloaded_bytes)s|%(progress.total_bytes)s|%(progress.total_bytes_estimate)s|%(progress.speed)s|%(progress.eta)s\" ");
            sb.Append("--print \"after_move:YTSD_FILE:%(filepath)s\" ");

            if (!string.IsNullOrEmpty(ffmpegPath))
            {
                sb.Append($"--ffmpeg-location \"{ffmpegPath}\" ");
            }

            if (option.IsAudioOnly)
            {
                sb.Append($"-x --audio-format {option.Ext} --audio-quality 192K ");
            }
            else
            {
                sb.Append("--merge-output-format mp4 ");
            }

            sb.Append($"\"{info.Url}\"");

            string? finalFile = null;
            var errorLines = new List<string>();

            var psi = new ProcessStartInfo
            {
                FileName = ytDlp,
                Arguments = sb.ToString(),
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            psi.EnvironmentVariables["PYTHONUNBUFFERED"] = "1";
            psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";

            bool expectTwoStreams = !option.HasAudio && !option.IsAudioOnly;
            int streamIndex = 0;

            using (var proc = new Process { StartInfo = psi, EnableRaisingEvents = true })
            {
                if (!proc.Start())
                    throw new InvalidOperationException("Failed to start yt-dlp.exe.");

                using (ct.Register(() =>
                {
                    try
                    {
                        if (!proc.HasExited)
                            KillProcessTree(proc.Id);
                    }
                    catch
                    {
                        // Ignore kill race
                    }
                }))
                {
                    var outTask = Task.Run(async () =>
                    {
                        string? line;
                        while ((line = await proc.StandardOutput.ReadLineAsync()) != null)
                        {
                            if (line.StartsWith("YTSD_FILE:", StringComparison.Ordinal))
                            {
                                finalFile = line.Substring("YTSD_FILE:".Length).Trim();
                                continue;
                            }

                            if (line.StartsWith("[download] Destination:", StringComparison.OrdinalIgnoreCase))
                            {
                                streamIndex++;
                                double startPct = (expectTwoStreams && streamIndex >= 2) ? 82.0 : 5.0;
                                progress?.Report(new DownloadProgressInfo
                                {
                                    Phase = "downloading",
                                    Percent = startPct,
                                    Message = (expectTwoStreams && streamIndex >= 2)
                                        ? "Downloading audio stream..."
                                        : "Downloading video stream..."
                                });
                                continue;
                            }

                            if (line.StartsWith("YTSD|", StringComparison.Ordinal))
                            {
                                int activeIdx = streamIndex > 0 ? streamIndex : 1;
                                var p = ParseProgressLine(line, activeIdx, expectTwoStreams);
                                if (p != null)
                                    progress?.Report(p);
                                continue;
                            }

                            if (line.IndexOf("[youtube] Extracting URL", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                progress?.Report(new DownloadProgressInfo
                                {
                                    Phase = "preparing",
                                    Percent = 2.0,
                                    Message = "Connecting to YouTube..."
                                });
                            }
                            else if (line.IndexOf("[info]", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                progress?.Report(new DownloadProgressInfo
                                {
                                    Phase = "preparing",
                                    Percent = 4.0,
                                    Message = "Preparing media streams..."
                                });
                            }
                            else if (line.IndexOf("[Merger]", StringComparison.OrdinalIgnoreCase) >= 0
                                || line.IndexOf("[ExtractAudio]", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                progress?.Report(new DownloadProgressInfo
                                {
                                    Phase = "processing",
                                    Percent = 98.0,
                                    Message = "Merging video and audio with FFmpeg..."
                                });
                            }
                        }
                    }, ct);

                    var errTask = Task.Run(async () =>
                    {
                        string? line;
                        while ((line = await proc.StandardError.ReadLineAsync()) != null)
                        {
                            if (!string.IsNullOrWhiteSpace(line))
                                errorLines.Add(line.Trim());
                        }
                    }, ct);

                    await Task.WhenAll(outTask, errTask);
                    proc.WaitForExit();

                    ct.ThrowIfCancellationRequested();

                    if (proc.ExitCode != 0)
                    {
                        var errMsg = errorLines.Count > 0
                            ? string.Join(Environment.NewLine, errorLines.Take(3))
                            : $"yt-dlp exited with code {proc.ExitCode}.";
                        throw new InvalidOperationException(errMsg);
                    }
                }
            }

            if (!string.IsNullOrEmpty(finalFile) && File.Exists(finalFile))
                return finalFile!;

            // Fallback: locate newest matching file in outputDir
            var newest = Directory.GetFiles(outputDir, $"*[{info.VideoId} - {tag}].*")
                .OrderByDescending(File.GetLastWriteTimeUtc)
                .FirstOrDefault();

            if (newest != null && File.Exists(newest))
                return newest;

            throw new FileNotFoundException("Download finished, but the output file could not be located.");
        }

        private static void AppendHeaderArgs(StringBuilder sb, string? userAgent, Dictionary<string, string>? headers)
        {
            if (!string.IsNullOrWhiteSpace(userAgent))
            {
                var safeUa = userAgent!.Replace("\"", "\\\"");
                sb.Append($"--user-agent \"{safeUa}\" ");
            }
            if (headers != null)
            {
                foreach (var kv in headers)
                {
                    if (string.IsNullOrWhiteSpace(kv.Key) || string.IsNullOrWhiteSpace(kv.Value))
                        continue;
                    var safeVal = kv.Value.Replace("\"", "\\\"");
                    sb.Append($"--add-header \"{kv.Key}: {safeVal}\" ");
                }
            }
        }

        private static string BuildFormatSelector(ResolutionOption option)
        {
            if (option.isAudioOnlyAlias())
            {
                return option.Ext == "m4a"
                    ? "bestaudio[ext=m4a]/bestaudio/best"
                    : "bestaudio/best";
            }

            if (option.HasAudio)
                return option.FormatId;

            return $"{option.FormatId}+bestaudio[ext=m4a]/{option.FormatId}+bestaudio/{option.FormatId}/best";
        }

        public static DownloadProgressInfo? ParseProgressLine(string line, int streamIndex = 1, bool expectTwoStreams = false)
        {
            var parts = line.Split('|');
            if (parts.Length < 6)
                return null;

            long downloaded = ParseLongSafe(parts[1]);
            long total = ParseLongSafe(parts[2]);
            if (total <= 0)
                total = ParseLongSafe(parts[3]);
            double speed = ParseDoubleSafe(parts[4]);
            double eta = ParseDoubleSafe(parts[5]);

            double rawPct = total > 0 ? Math.Min(100.0, Math.Max(0.0, downloaded * 100.0 / total)) : 0.0;
            double mappedPct;
            string prefix;
            if (expectTwoStreams)
            {
                if (streamIndex <= 1)
                {
                    mappedPct = 5.0 + rawPct * 0.77;
                    prefix = "Video";
                }
                else
                {
                    mappedPct = 82.0 + rawPct * 0.14;
                    prefix = "Audio";
                }
            }
            else
            {
                mappedPct = 5.0 + rawPct * 0.91;
                prefix = "Downloading";
            }

            var dlTxt = downloaded > 0 ? UrlHelper.FormatBytes(downloaded).TrimStart('~') : "0 B";
            var totTxt = total > 0 ? UrlHelper.FormatBytes(total).TrimStart('~') : "?";
            var spdTxt = speed > 0 ? $"{UrlHelper.FormatBytes((long)speed).TrimStart('~')}/s" : "...";
            var etaTxt = eta >= 0 && !string.Equals(parts[5], "NA", StringComparison.OrdinalIgnoreCase)
                ? $" • ETA {(int)Math.Round(eta)}s"
                : "";

            return new DownloadProgressInfo
            {
                Phase = "downloading",
                Percent = mappedPct,
                Message = $"{prefix}: {dlTxt} / {totTxt} ({rawPct:0}%) • {spdTxt}{etaTxt}",
            };
        }

        private static async Task<(int ExitCode, string StdOut, string StdErr)> RunProcessCaptureAsync(
            string exe,
            string arguments,
            CancellationToken ct)
        {
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            psi.EnvironmentVariables["PYTHONUNBUFFERED"] = "1";
            psi.EnvironmentVariables["PYTHONIOENCODING"] = "utf-8";

            using (var proc = new Process { StartInfo = psi })
            {
                if (!proc.Start())
                    throw new InvalidOperationException($"Failed to start {Path.GetFileName(exe)}.");

                using (ct.Register(() =>
                {
                    try
                    {
                        if (!proc.HasExited)
                            KillProcessTree(proc.Id);
                    }
                    catch
                    {
                    }
                }))
                {
                    var outTask = proc.StandardOutput.ReadToEndAsync();
                    var errTask = proc.StandardError.ReadToEndAsync();
                    await Task.WhenAll(outTask, errTask);
                    proc.WaitForExit();
                    ct.ThrowIfCancellationRequested();
                    return (proc.ExitCode, outTask.Result, errTask.Result);
                }
            }
        }

        private static void KillProcessTree(int pid)
        {
            try
            {
                var killer = Process.Start(new ProcessStartInfo
                {
                    FileName = "taskkill",
                    Arguments = $"/F /T /PID {pid}",
                    CreateNoWindow = true,
                    UseShellExecute = false,
                });
                killer?.WaitForExit(2000);
            }
            catch
            {
                // Ignore
            }
        }

        private static string DetectPlatformLabel(string url, string extractorKey, bool isShort)
        {
            var key = (extractorKey ?? "").ToLowerInvariant();
            if (key.Contains("youtube"))
                return isShort ? "YOUTUBE SHORT" : "YOUTUBE";
            if (key.Contains("tiktok"))
                return "TIKTOK";
            if (key.Contains("instagram"))
                return isShort ? "IG REEL" : "INSTAGRAM";
            if (key.Contains("facebook"))
                return "FACEBOOK";
            if (key.Contains("twitter"))
                return "X / TWITTER";
            if (key.Contains("reddit"))
                return "REDDIT";
            if (key.Contains("vimeo"))
                return "VIMEO";
            if (key.Contains("twitch"))
                return "TWITCH";
            if (key.Contains("dailymotion"))
                return "DAILYMOTION";
            if (key.Contains("soundcloud"))
                return "SOUNDCLOUD";
            if (key == "generic" || string.IsNullOrWhiteSpace(key))
                return "WEB VIDEO";
            return (extractorKey ?? "VIDEO").ToUpperInvariant();
        }

        private static int ResolveTier(int width, int height, string formatNote, string resolution)
        {
            if (width > 0 && height > 0)
                return SnapResolutionTier(width, height);

            var combined = $"{formatNote} {resolution}".ToLowerInvariant();
            var m = System.Text.RegularExpressions.Regex.Match(combined, @"(\d{3,4})\s*p");
            if (m.Success && int.TryParse(m.Groups[1].Value, out var pTier))
                return pTier;

            var dimMatch = System.Text.RegularExpressions.Regex.Match(combined, @"(\d{3,4})\s*x\s*(\d{3,4})");
            if (dimMatch.Success
                && int.TryParse(dimMatch.Groups[1].Value, out var w)
                && int.TryParse(dimMatch.Groups[2].Value, out var h))
            {
                return SnapResolutionTier(w, h);
            }

            if (combined.Contains("4k") || combined.Contains("uhd")) return 2160;
            if (combined.Contains("hd")) return 720;
            if (combined.Contains("sd")) return 480;
            return 1; // "Original" unknown resolution tier (above audio tiers 0 and -1)
        }

        private static int SnapResolutionTier(int width, int height)
        {
            int shortSide = Math.Min(width, height);
            foreach (var tier in StandardTiers)
            {
                if (Math.Abs(shortSide - tier) <= 18)
                    return tier;
            }

            // Ultrawide landscape (e.g. 21:9 cinema 3840x1650, 2560x1100, 1920x826): map standard width
            if (width > height)
            {
                (int StdWidth, int Tier)[] widthTiers =
                {
                    (3840, 2160),
                    (2560, 1440),
                    (1920, 1080),
                    (1280, 720),
                    (854, 480),
                    (640, 360),
                    (426, 240),
                    (256, 144),
                };
                foreach (var wt in widthTiers)
                {
                    if (Math.Abs(width - wt.StdWidth) <= 24)
                        return wt.Tier;
                }
            }

            return shortSide;
        }

        private static int CodecPriority(string vcodec)
        {
            var vc = (vcodec ?? "").ToLowerInvariant();
            if (vc.StartsWith("avc1") || vc.Contains("h264")) return 3;
            if (vc.StartsWith("vp9") || vc.StartsWith("vp09")) return 2;
            if (vc.StartsWith("av01")) return 1;
            return 0;
        }

        private static FormatEntry? PickBestAudioStream(List<FormatEntry> formats)
        {
            FormatEntry? best = null;
            int bestM4a = -1;
            double bestAbr = -1;

            foreach (var f in formats)
            {
                var acodec = string.IsNullOrEmpty(f.Acodec) ? "none" : f.Acodec;
                var vcodec = string.IsNullOrEmpty(f.Vcodec) ? "none" : f.Vcodec;
                if (acodec == "none" || vcodec != "none")
                    continue;

                var ext = (f.Ext ?? "").ToLowerInvariant();
                int isM4a = (ext == "m4a" || acodec.StartsWith("mp4a", StringComparison.OrdinalIgnoreCase)) ? 1 : 0;
                double abr = f.Abr > 0 ? f.Abr : f.Tbr;

                if (isM4a > bestM4a || (isM4a == bestM4a && abr > bestAbr))
                {
                    best = f;
                    bestM4a = isM4a;
                    bestAbr = abr;
                }
            }
            return best;
        }

        private static (string Text, string Kind) GetBadgeMeta(int tier, bool isAudio)
        {
            if (isAudio) return ("AUDIO", "accent");
            if (tier <= 1) return ("BEST", "primary");
            if (tier >= 2160) return ("4K UHD", "primary");
            if (tier >= 1440) return ("2K QHD", "primary");
            if (tier >= 1080) return ("FULL HD", "primary");
            if (tier >= 720) return ("HD", "accent");
            return ("SD", "standard");
        }

        private static string GetStr(JsonElement obj, string key, string fallback = "")
        {
            if (!obj.TryGetProperty(key, out var val))
                return fallback;
            if (val.ValueKind == JsonValueKind.String)
                return val.GetString() ?? fallback;
            if (val.ValueKind == JsonValueKind.Null || val.ValueKind == JsonValueKind.Undefined)
                return fallback;
            return val.ToString();
        }

        private static int GetInt(JsonElement obj, string key)
        {
            if (!obj.TryGetProperty(key, out var val))
                return 0;
            if (val.ValueKind == JsonValueKind.Number && val.TryGetDouble(out var d))
                return (int)Math.Round(d);
            return 0;
        }

        private static long GetLong(JsonElement obj, string key)
        {
            if (!obj.TryGetProperty(key, out var val))
                return 0L;
            if (val.ValueKind == JsonValueKind.Number && val.TryGetDouble(out var d))
                return (long)Math.Round(d);
            return 0L;
        }

        private static long? GetNullableLong(JsonElement obj, string key)
        {
            if (!obj.TryGetProperty(key, out var val))
                return null;
            if (val.ValueKind == JsonValueKind.Number && val.TryGetDouble(out var d))
                return (long)Math.Round(d);
            return null;
        }

        private static double GetDouble(JsonElement obj, string key)
        {
            if (!obj.TryGetProperty(key, out var val))
                return 0.0;
            if (val.ValueKind == JsonValueKind.Number && val.TryGetDouble(out var d))
                return d;
            return 0.0;
        }

        private static long ParseLongSafe(string s)
        {
            return long.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var val) ? val : 0L;
        }

        private static double ParseDoubleSafe(string s)
        {
            return double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var val) ? val : -1.0;
        }
    }

    internal static class ResolutionOptionExtensions
    {
        public static bool isAudioOnlyAlias(this ResolutionOption opt) => opt.IsAudioOnly;
    }
}
