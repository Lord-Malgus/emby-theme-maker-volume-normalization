using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using EmbyThemeMaker.Theme;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Tasks;

namespace EmbyThemeMaker.Tasks
{
    /// <summary>
    /// Scheduled task that measures existing theme audio (and optionally video backdrop audio)
    /// and normalizes files outside the configured LUFS tolerance using two-pass EBU R128 loudnorm.
    /// </summary>
    public class NormalizeThemesTask : IScheduledTask, IConfigurableScheduledTask
    {
        private readonly ILibraryManager _libraryManager;
        private readonly IFfmpegManager _ffmpegManager;
        private readonly ILogger _logger;

        public NormalizeThemesTask(ILibraryManager libraryManager, IFfmpegManager ffmpegManager, ILogManager logManager)
        {
            _libraryManager = libraryManager;
            _ffmpegManager = ffmpegManager;
            _logger = logManager.GetLogger("ThemeMaker");
        }

        public string Name => "Theme Maker: Normalize Existing Themes";

        public string Key => "ThemeMakerNormalize";

        public string Description =>
            "Measure existing theme audio (and optionally video backdrop audio) and normalize files " +
            "outside the configured LUFS tolerance using two-pass EBU R128 loudnorm.";

        public string Category => "Theme Maker";

        public bool IsEnabled => true;
        public bool IsHidden => false;
        public bool IsLogged => true;

        public IEnumerable<TaskTriggerInfo> GetDefaultTriggers() => Array.Empty<TaskTriggerInfo>();

        public Task Execute(CancellationToken cancellationToken, IProgress<double> progress)
        {
            return Task.Run(() =>
            {
                var options = Plugin.Instance?.Options;
                if (options == null)
                {
                    _logger.Error("[ThemeMaker] plugin options unavailable; aborting normalize task");
                    return;
                }

                var normalizer = new ThemeNormalizer(_libraryManager, _ffmpegManager, _logger);
                var results = normalizer.Run(options, progress, cancellationToken);
                LogSummary(results);
            }, cancellationToken);
        }

        private void LogSummary(List<ThemeResult> results)
        {
            foreach (var r in results)
            {
                var kind = r.Kind.HasValue ? " [" + r.Kind.Value.ToString().ToLowerInvariant() + "]" : "";
                if (r.Status == ResultStatus.Created || r.Status == ResultStatus.Error)
                {
                    _logger.Info("[ThemeMaker]   {0} {1}{2}: {3}",
                        r.Status == ResultStatus.Created ? "Normalized" : "Error",
                        r.SeriesName, kind, r.Detail);
                }
                else
                {
                    _logger.Debug("[ThemeMaker]   {0} {1}{2}: {3}", r.Status, r.SeriesName, kind, r.Detail);
                }
            }

            var normalized = results.Count(r => r.Status == ResultStatus.Created);
            var skipped = results.Count(r => r.Status == ResultStatus.Skipped);
            var errors = results.Count(r => r.Status == ResultStatus.Error);
            _logger.Info("[ThemeMaker] normalize summary: normalized={0}, skipped={1}, error={2}",
                normalized, skipped, errors);
        }
    }
}
