using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using EmbyThemeMaker.Config;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Model.Logging;

namespace EmbyThemeMaker.Theme
{
    /// <summary>
    /// Scans existing theme audio (and optionally video backdrop audio) across Emby's Series and
    /// Movie libraries, measures each file's EBU R128 loudness, skips files already within
    /// tolerance, and normalizes the rest using two-pass linear loudnorm.
    /// </summary>
    internal sealed class ThemeNormalizer
    {
        private static readonly string[] ThemeVideoExts = { ".mp4", ".mkv", ".webm", ".m4v", ".mov" };
        private static readonly string[] ThemeAudioExts =
        {
            ".mp3", ".m4a", ".aac", ".flac", ".ogg", ".oga", ".opus", ".wav", ".wma",
        };

        private sealed class NormalizeTarget
        {
            public string ItemName { get; set; }
            public string FilePath { get; set; }
            public bool IsVideo { get; set; }
        }

        private readonly ILibraryManager _libraryManager;
        private readonly FfmpegRunner _ffmpeg;
        private readonly ILogger _logger;

        public ThemeNormalizer(ILibraryManager libraryManager, IFfmpegManager ffmpegManager, ILogger logger)
        {
            _libraryManager = libraryManager;
            _ffmpeg = new FfmpegRunner(ffmpegManager, logger);
            _logger = logger;
        }

        public List<ThemeResult> Run(ThemeMakerOptions cfg, IProgress<double> progress, CancellationToken ct)
        {
            var results = new List<ThemeResult>();
            progress?.Report(0);

            _logger.Info("[ThemeMaker] ===== NORMALIZE EXISTING THEMES run starting =====");
            _logger.Info("[ThemeMaker] loudness: enabled={0}, target={1:0.0} LUFS, tp={2:0.0} dBTP, lra={3:0.0} LU, " +
                         "tolerance=+/-{4:0.0} LU, normalizeVideo={5}, includeMovies={6}, jobs={7}{8}",
                cfg.NormalizeAudio, cfg.TargetLoudnessLufs, cfg.TruePeakDb, cfg.LoudnessRangeLu,
                cfg.NormalizeToleranceLu, cfg.NormalizeVideoBackdropAudio, cfg.NormalizeIncludeMovies,
                cfg.Jobs, string.IsNullOrWhiteSpace(cfg.OnlyUnderPath) ? "" : ", onlyUnder=" + cfg.OnlyUnderPath);

            if (!cfg.NormalizeAudio)
            {
                _logger.Info("[ThemeMaker] Normalize audio loudness is disabled in Theme Maker settings; nothing to do.");
                progress?.Report(100.0);
                return results;
            }

            var targets = CollectTargets(cfg);
            _logger.Info("[ThemeMaker] {0} existing theme file(s) found to check", targets.Count);

            if (targets.Count == 0)
            {
                progress?.Report(100.0);
                return results;
            }

            var jobs = Math.Max(1, cfg.Jobs);
            var gate = new SemaphoreSlim(jobs);
            var tasks = new List<System.Threading.Tasks.Task>();
            var resultsLock = new object();
            var progressLock = new object();
            int completed = 0;

            try
            {
                foreach (var target in targets)
                {
                    ct.ThrowIfCancellationRequested();
                    gate.Wait(ct);
                    var captured = target;
                    tasks.Add(System.Threading.Tasks.Task.Run(() =>
                    {
                        try
                        {
                            var r = ProcessFile(captured, cfg, ct);
                            lock (resultsLock)
                            {
                                results.Add(r);
                            }
                        }
                        catch (OperationCanceledException)
                        {
                            // outer run reports cancellation
                        }
                        catch (Exception ex)
                        {
                            lock (resultsLock)
                            {
                                results.Add(ThemeResult.Make(captured.ItemName, ResultStatus.Error,
                                    "unexpected: " + ex.Message,
                                    captured.IsVideo ? TargetKind.Video : TargetKind.Audio));
                            }
                        }
                        finally
                        {
                            gate.Release();
                            lock (progressLock)
                            {
                                completed++;
                                progress?.Report(100.0 * completed / Math.Max(1, targets.Count));
                            }
                        }
                    }, ct));
                }
            }
            finally
            {
                try { System.Threading.Tasks.Task.WaitAll(tasks.ToArray()); }
                catch (AggregateException) { /* handled per worker */ }
                gate.Dispose();
            }

            ct.ThrowIfCancellationRequested();
            progress?.Report(100.0);
            return results;
        }

        private ThemeResult ProcessFile(NormalizeTarget target, ThemeMakerOptions cfg, CancellationToken ct)
        {
            var kind = target.IsVideo ? TargetKind.Video : TargetKind.Audio;
            var measureErr = _ffmpeg.MeasureLoudness(target.FilePath, cfg, ct, out var stats, out var isSilentOrNoAudio);
            if (measureErr != null)
            {
                _logger.Error("[ThemeMaker] '{0}' [{1}]: measure failed for {2}: {3}",
                    target.ItemName, kind, target.FilePath, measureErr);
                return ThemeResult.Make(target.ItemName, ResultStatus.Error, measureErr, kind);
            }

            if (isSilentOrNoAudio)
            {
                return ThemeResult.Make(target.ItemName, ResultStatus.Skipped,
                    "silent or no audio stream: " + Path.GetFileName(target.FilePath), kind);
            }

            if (LoudnormStats.IsWithinTolerance(stats, cfg))
            {
                return ThemeResult.Make(target.ItemName, ResultStatus.Skipped,
                    string.Format("within tolerance ({0:0.0} LUFS, TP {1:0.0} dBTP)", stats.InputI, stats.InputTp), kind);
            }

            var normErr = _ffmpeg.NormalizeExistingFile(target.FilePath, target.IsVideo, stats, cfg, ct);
            if (normErr != null)
            {
                _logger.Error("[ThemeMaker] '{0}' [{1}]: normalize failed for {2}: {3}",
                    target.ItemName, kind, target.FilePath, normErr);
                return ThemeResult.Make(target.ItemName, ResultStatus.Error, normErr, kind);
            }

            var detail = string.Format("normalized {0:0.1} LUFS (TP {1:0.1}) -> {2:0.1} LUFS ({3})",
                stats.InputI, stats.InputTp, cfg.TargetLoudnessLufs, target.FilePath);
            _logger.Info("[ThemeMaker] '{0}' [{1}]: {2}", target.ItemName, kind, detail);
            return ThemeResult.Make(target.ItemName, ResultStatus.Created, detail, kind);
        }

        private List<NormalizeTarget> CollectTargets(ThemeMakerOptions cfg)
        {
            var types = cfg.NormalizeIncludeMovies ? new[] { "Series", "Movie" } : new[] { "Series" };
            BaseItem[] items;
            try
            {
                items = _libraryManager.GetItemList(new InternalItemsQuery
                {
                    IncludeItemTypes = types,
                    Recursive = true,
                });
            }
            catch (Exception ex)
            {
                _logger.Error("[ThemeMaker] failed to query items for normalization: {0}", ex.Message);
                return new List<NormalizeTarget>();
            }

            var dirs = new List<(string Name, string Dir)>();
            foreach (var it in items ?? Array.Empty<BaseItem>())
            {
                if (string.IsNullOrEmpty(it.Path))
                {
                    continue;
                }

                if (!string.IsNullOrWhiteSpace(cfg.OnlyUnderPath) && !IsUnder(it.Path, cfg.OnlyUnderPath))
                {
                    continue;
                }

                string dir = null;
                if (it is Series)
                {
                    dir = it.Path;
                }
                else if (it is Movie)
                {
                    dir = Path.GetDirectoryName(it.Path) ?? it.Path;
                }

                if (!string.IsNullOrEmpty(dir))
                {
                    dirs.Add((it.Name ?? "?", dir));
                }
            }

            // Deduplicate by normalized directory path and sort deterministically.
            var seenDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var uniqueDirs = new List<(string Name, string Dir)>();
            foreach (var entry in dirs.OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase))
            {
                var norm = NormDir(entry.Dir);
                if (seenDirs.Add(norm))
                {
                    uniqueDirs.Add(entry);
                }
            }

            if (cfg.Limit > 0 && uniqueDirs.Count > cfg.Limit)
            {
                uniqueDirs = uniqueDirs.Take(cfg.Limit).ToList();
            }

            var audioStem = Path.GetFileNameWithoutExtension(string.IsNullOrWhiteSpace(cfg.AudioOutName) ? "theme.mp3" : cfg.AudioOutName);
            var audioOutExt = Path.GetExtension(cfg.AudioOutName ?? ".mp3");
            var videoDirName = string.IsNullOrWhiteSpace(cfg.OutDirName) ? "backdrops" : cfg.OutDirName;
            var videoStem = Path.GetFileNameWithoutExtension(string.IsNullOrWhiteSpace(cfg.OutName) ? "theme.mp4" : cfg.OutName);
            var videoOutExt = Path.GetExtension(cfg.OutName ?? ".mp4");

            var targets = new List<NormalizeTarget>();
            var seenFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void AddIfExists(string name, string path, bool isVideo)
            {
                if (File.Exists(path) && seenFiles.Add(Path.GetFullPath(path)))
                {
                    targets.Add(new NormalizeTarget { ItemName = name, FilePath = path, IsVideo = isVideo });
                }
            }

            foreach (var (name, dir) in uniqueDirs)
            {
                if (!Directory.Exists(dir))
                {
                    continue;
                }

                foreach (var ext in ThemeAudioExts.Concat(new[] { audioOutExt }).Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrEmpty(ext))
                    {
                        AddIfExists(name, Path.Combine(dir, audioStem + ext), isVideo: false);
                    }
                }

                var tmDir = Path.Combine(dir, "theme-music");
                if (Directory.Exists(tmDir))
                {
                    foreach (var entry in Directory.EnumerateFiles(tmDir).OrderBy(x => x))
                    {
                        if (ThemeAudioExts.Contains(Path.GetExtension(entry), StringComparer.OrdinalIgnoreCase))
                        {
                            AddIfExists(name, entry, isVideo: false);
                        }
                    }
                }

                if (cfg.NormalizeVideoBackdropAudio)
                {
                    var backdropsDir = Path.Combine(dir, videoDirName);
                    if (Directory.Exists(backdropsDir))
                    {
                        foreach (var ext in ThemeVideoExts.Concat(new[] { videoOutExt }).Distinct(StringComparer.OrdinalIgnoreCase))
                        {
                            if (!string.IsNullOrEmpty(ext))
                            {
                                AddIfExists(name, Path.Combine(backdropsDir, videoStem + ext), isVideo: true);
                            }
                        }
                    }
                }
            }

            return targets;
        }

        private static string NormDir(string dir)
        {
            try { return Path.GetFullPath(dir).TrimEnd(Path.DirectorySeparatorChar); }
            catch { return dir ?? string.Empty; }
        }

        private static bool IsUnder(string path, string root)
        {
            var p = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar);
            var r = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
            return string.Equals(p, r, StringComparison.OrdinalIgnoreCase)
                || p.StartsWith(r + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }
    }
}
