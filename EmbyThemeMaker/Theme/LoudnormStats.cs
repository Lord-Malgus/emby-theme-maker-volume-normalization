using System;
using System.Globalization;
using System.Text.RegularExpressions;
using EmbyThemeMaker.Config;

namespace EmbyThemeMaker.Theme
{
    /// <summary>
    /// Parsed first-pass measurements from ffmpeg's <c>loudnorm=...:print_format=json</c> output,
    /// plus helpers for building two-pass linear loudnorm filter strings and checking tolerance.
    /// </summary>
    internal sealed class LoudnormStats
    {
        private static readonly Regex JsonFieldRe = new Regex(
            @"""(?<key>input_i|input_tp|input_lra|input_thresh|target_offset)""\s*:\s*""(?<val>[^""]+)""",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        public double InputI { get; set; }
        public double InputTp { get; set; }
        public double InputLra { get; set; }
        public double InputThresh { get; set; }
        public double TargetOffset { get; set; }

        /// <summary>
        /// Extract the last loudnorm JSON block from ffmpeg stderr. Returns false for malformed
        /// output, non-finite values, or digital silence (<c>-inf</c> / <c>&lt;= -69.5 LUFS</c>).
        /// </summary>
        public static bool TryParse(string ffmpegStderr, out LoudnormStats stats, out bool isSilent)
        {
            stats = null;
            isSilent = false;

            if (string.IsNullOrWhiteSpace(ffmpegStderr))
            {
                return false;
            }

            // Locate the last JSON object containing "input_i" in ffmpeg's stderr output.
            int marker = ffmpegStderr.LastIndexOf("\"input_i\"", StringComparison.Ordinal);
            if (marker < 0)
            {
                return false;
            }

            int start = ffmpegStderr.LastIndexOf('{', marker);
            if (start < 0)
            {
                return false;
            }

            int end = ffmpegStderr.IndexOf('}', marker);
            if (end <= start)
            {
                return false;
            }

            string block = ffmpegStderr.Substring(start, end - start + 1);
            double? inputI = null, inputTp = null, inputLra = null, inputThresh = null, targetOffset = null;

            foreach (Match m in JsonFieldRe.Matches(block))
            {
                string key = m.Groups["key"].Value;
                string raw = m.Groups["val"].Value.Trim();

                if (string.Equals(raw, "-inf", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(raw, "inf", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(raw, "nan", StringComparison.OrdinalIgnoreCase))
                {
                    if (key == "input_i" && string.Equals(raw, "-inf", StringComparison.OrdinalIgnoreCase))
                    {
                        isSilent = true;
                    }

                    return false;
                }

                if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var val)
                    || double.IsNaN(val) || double.IsInfinity(val))
                {
                    return false;
                }

                switch (key)
                {
                    case "input_i": inputI = val; break;
                    case "input_tp": inputTp = val; break;
                    case "input_lra": inputLra = val; break;
                    case "input_thresh": inputThresh = val; break;
                    case "target_offset": targetOffset = val; break;
                }
            }

            if (!inputI.HasValue || !inputTp.HasValue || !inputLra.HasValue
                || !inputThresh.HasValue || !targetOffset.HasValue)
            {
                return false;
            }

            if (inputI.Value <= -69.5)
            {
                isSilent = true;
                return false;
            }

            stats = new LoudnormStats
            {
                InputI = inputI.Value,
                InputTp = inputTp.Value,
                InputLra = inputLra.Value,
                InputThresh = inputThresh.Value,
                TargetOffset = targetOffset.Value,
            };
            return true;
        }

        /// <summary>
        /// Returns true if the measured file is already within the configured LU tolerance of
        /// <see cref="ThemeMakerOptions.TargetLoudnessLufs"/> and under the true peak ceiling.
        /// </summary>
        public static bool IsWithinTolerance(LoudnormStats stats, ThemeMakerOptions cfg)
        {
            if (stats == null || cfg == null)
            {
                return false;
            }

            return Math.Abs(stats.InputI - cfg.TargetLoudnessLufs) <= cfg.NormalizeToleranceLu
                && stats.InputTp <= cfg.TruePeakDb + 0.5;
        }

        public static string BuildPass1Filter(ThemeMakerOptions cfg)
        {
            var ci = CultureInfo.InvariantCulture;
            return string.Format(ci,
                "loudnorm=I={0:0.0}:TP={1:0.0}:LRA={2:0.0}:print_format=json",
                cfg.TargetLoudnessLufs, cfg.TruePeakDb, cfg.LoudnessRangeLu);
        }

        public static string BuildPass2Filter(ThemeMakerOptions cfg, LoudnormStats measured)
        {
            var ci = CultureInfo.InvariantCulture;
            return string.Format(ci,
                "loudnorm=I={0:0.0}:TP={1:0.0}:LRA={2:0.0}:measured_I={3:0.00}:measured_LRA={4:0.00}:measured_TP={5:0.00}:measured_thresh={6:0.00}:offset={7:0.00}:linear=true",
                cfg.TargetLoudnessLufs, cfg.TruePeakDb, cfg.LoudnessRangeLu,
                measured.InputI, measured.InputLra, measured.InputTp,
                measured.InputThresh, measured.TargetOffset);
        }
    }
}
