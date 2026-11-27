using System;
using EmbyThemeMaker.Theme;
using MediaBrowser.Model.Plugins;

namespace EmbyThemeMaker.Config
{
    /// <summary>
    /// Serializable configuration DTO exposed via <see cref="IHasPluginConfiguration"/> so the
    /// custom HTML/JS settings page can load and save settings through Emby's standard
    /// <c>ApiClient.getPluginConfiguration</c> / <c>updatePluginConfiguration</c> endpoints while
    /// keeping <see cref="ThemeMakerOptionsStore"/> (<c>Theme Maker.json</c>) as the backing store.
    /// </summary>
    public class ThemeMakerPluginConfiguration : BasePluginConfiguration
    {
        public string Mode { get; set; } = ThemeMode.Video.ToString();
        public bool Force { get; set; } = false;
        public bool IncludeMovies { get; set; } = false;
        public string OnlyUnderPath { get; set; } = string.Empty;
        public int Limit { get; set; } = 0;

        public string Prefer { get; set; } = SourcePref.Median.ToString();
        public double MinIntro { get; set; } = 8.0;
        public double MaxIntro { get; set; } = 150.0;
        public double PadStart { get; set; } = 0.0;
        public double PadEnd { get; set; } = 0.0;
        public string AudioLang { get; set; } = string.Empty;

        public int MaxHeight { get; set; } = 1080;
        public int Crf { get; set; } = 20;
        public string Preset { get; set; } = X264Preset.Slow.ToString();
        public string MaxRate { get; set; } = string.Empty;
        public string AudioBitrate { get; set; } = "192k";
        public double FadeIn { get; set; } = 0.5;
        public double FadeOut { get; set; } = 1.0;

        public bool NormalizeAudio { get; set; } = true;
        public double TargetLoudnessLufs { get; set; } = -28.0;
        public double TruePeakDb { get; set; } = -2.0;
        public double LoudnessRangeLu { get; set; } = 11.0;
        public bool NormalizeVideoBackdropAudio { get; set; } = true;
        public double NormalizeToleranceLu { get; set; } = 1.5;
        public bool NormalizeIncludeMovies { get; set; } = true;

        public string OutDirName { get; set; } = "backdrops";
        public string OutName { get; set; } = "theme.mp4";
        public string AudioOutName { get; set; } = "theme.mp3";

        public int Jobs { get; set; } = 1;
        public int MaxNewThemesPerRun { get; set; } = 1;
        public bool RefreshAfter { get; set; } = true;

        public static ThemeMakerPluginConfiguration FromOptions(ThemeMakerOptions opts)
        {
            var o = opts ?? new ThemeMakerOptions();
            return new ThemeMakerPluginConfiguration
            {
                Mode = o.Mode.ToString(),
                Force = o.Force,
                IncludeMovies = o.IncludeMovies,
                OnlyUnderPath = o.OnlyUnderPath ?? string.Empty,
                Limit = o.Limit,

                Prefer = o.Prefer.ToString(),
                MinIntro = o.MinIntro,
                MaxIntro = o.MaxIntro,
                PadStart = o.PadStart,
                PadEnd = o.PadEnd,
                AudioLang = o.AudioLang ?? string.Empty,

                MaxHeight = o.MaxHeight,
                Crf = o.Crf,
                Preset = o.Preset.ToString(),
                MaxRate = o.MaxRate ?? string.Empty,
                AudioBitrate = string.IsNullOrWhiteSpace(o.AudioBitrate) ? "192k" : o.AudioBitrate,
                FadeIn = o.FadeIn,
                FadeOut = o.FadeOut,

                NormalizeAudio = o.NormalizeAudio,
                TargetLoudnessLufs = o.TargetLoudnessLufs,
                TruePeakDb = o.TruePeakDb,
                LoudnessRangeLu = o.LoudnessRangeLu,
                NormalizeVideoBackdropAudio = o.NormalizeVideoBackdropAudio,
                NormalizeToleranceLu = o.NormalizeToleranceLu,
                NormalizeIncludeMovies = o.NormalizeIncludeMovies,

                OutDirName = string.IsNullOrWhiteSpace(o.OutDirName) ? "backdrops" : o.OutDirName,
                OutName = string.IsNullOrWhiteSpace(o.OutName) ? "theme.mp4" : o.OutName,
                AudioOutName = string.IsNullOrWhiteSpace(o.AudioOutName) ? "theme.mp3" : o.AudioOutName,

                Jobs = o.Jobs,
                MaxNewThemesPerRun = o.MaxNewThemesPerRun,
                RefreshAfter = o.RefreshAfter,
            };
        }

        public ThemeMakerOptions ToOptions()
        {
            return new ThemeMakerOptions
            {
                Mode = ParseEnum(Mode, ThemeMode.Video),
                Force = Force,
                IncludeMovies = IncludeMovies,
                OnlyUnderPath = (OnlyUnderPath ?? string.Empty).Trim(),
                Limit = Math.Max(0, Limit),

                Prefer = ParseEnum(Prefer, SourcePref.Median),
                MinIntro = Math.Max(0.0, MinIntro),
                MaxIntro = Math.Max(0.0, MaxIntro),
                PadStart = Math.Max(0.0, PadStart),
                PadEnd = Math.Max(0.0, PadEnd),
                AudioLang = (AudioLang ?? string.Empty).Trim(),

                MaxHeight = Math.Max(64, MaxHeight),
                Crf = Math.Max(0, Math.Min(51, Crf)),
                Preset = ParseEnum(Preset, X264Preset.Slow),
                MaxRate = (MaxRate ?? string.Empty).Trim(),
                AudioBitrate = string.IsNullOrWhiteSpace(AudioBitrate) ? "192k" : AudioBitrate.Trim(),
                FadeIn = Math.Max(0.0, FadeIn),
                FadeOut = Math.Max(0.0, FadeOut),

                NormalizeAudio = NormalizeAudio,
                TargetLoudnessLufs = Clamp(TargetLoudnessLufs, -50.0, -5.0),
                TruePeakDb = Clamp(TruePeakDb, -9.0, 0.0),
                LoudnessRangeLu = Clamp(LoudnessRangeLu, 1.0, 50.0),
                NormalizeVideoBackdropAudio = NormalizeVideoBackdropAudio,
                NormalizeToleranceLu = Clamp(NormalizeToleranceLu, 0.1, 10.0),
                NormalizeIncludeMovies = NormalizeIncludeMovies,

                OutDirName = string.IsNullOrWhiteSpace(OutDirName) ? "backdrops" : OutDirName.Trim(),
                OutName = string.IsNullOrWhiteSpace(OutName) ? "theme.mp4" : OutName.Trim(),
                AudioOutName = string.IsNullOrWhiteSpace(AudioOutName) ? "theme.mp3" : AudioOutName.Trim(),

                Jobs = Math.Max(1, Math.Min(16, Jobs)),
                MaxNewThemesPerRun = Math.Max(0, MaxNewThemesPerRun),
                RefreshAfter = RefreshAfter,
            };
        }

        private static TEnum ParseEnum<TEnum>(string value, TEnum fallback) where TEnum : struct
            => !string.IsNullOrWhiteSpace(value) && Enum.TryParse<TEnum>(value.Trim(), ignoreCase: true, out var parsed)
                ? parsed
                : fallback;

        private static double Clamp(double value, double min, double max)
            => value < min ? min : (value > max ? max : value);
    }
}
