using System;
using System.IO;
using EmbyThemeMaker.Config;
using EmbyThemeMaker.Theme;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Plugins;
using Xunit;

namespace EmbyThemeMaker.Tests
{
    public class LoudnessNormalizationTests
    {
        private const string SampleFfmpegStderr = @"
Input #0, mp3, from 'theme.mp3':
  Duration: 00:00:54.55, start: 0.025057, bitrate: 192 kb/s
[Parsed_loudnorm_0 @ 000001]
{
	""input_i"" : ""-13.38"",
	""input_tp"" : ""0.61"",
	""input_lra"" : ""0.90"",
	""input_thresh"" : ""-23.44"",
	""output_i"" : ""-28.02"",
	""output_tp"" : ""-14.30"",
	""output_lra"" : ""0.80"",
	""output_thresh"" : ""-38.05"",
	""normalization_type"" : ""dynamic"",
	""target_offset"" : ""0.02""
}
video:0KiB audio:10228KiB subtitle:0KiB global headers:0KiB muxing overhead: unknown
";

        [Fact]
        public void TryParse_ValidFfmpegOutput_ExtractsAllFields()
        {
            var ok = LoudnormStats.TryParse(SampleFfmpegStderr, out var stats, out var isSilent);

            Assert.True(ok);
            Assert.False(isSilent);
            Assert.NotNull(stats);
            Assert.Equal(-13.38, stats.InputI, 2);
            Assert.Equal(0.61, stats.InputTp, 2);
            Assert.Equal(0.90, stats.InputLra, 2);
            Assert.Equal(-23.44, stats.InputThresh, 2);
            Assert.Equal(0.02, stats.TargetOffset, 2);
        }

        [Fact]
        public void TryParse_SilentAudioInf_MarksSilentAndReturnsFalse()
        {
            const string silentStderr = @"
{
	""input_i"" : ""-inf"",
	""input_tp"" : ""-inf"",
	""input_lra"" : ""0.00"",
	""input_thresh"" : ""-70.00"",
	""target_offset"" : ""0.00""
}";
            var ok = LoudnormStats.TryParse(silentStderr, out var stats, out var isSilent);

            Assert.False(ok);
            Assert.True(isSilent);
            Assert.Null(stats);
        }

        [Fact]
        public void TryParse_VeryQuietBelowFloor_MarksSilentAndReturnsFalse()
        {
            const string quietStderr = @"
{
	""input_i"" : ""-72.50"",
	""input_tp"" : ""-60.00"",
	""input_lra"" : ""0.00"",
	""input_thresh"" : ""-80.00"",
	""target_offset"" : ""0.00""
}";
            var ok = LoudnormStats.TryParse(quietStderr, out var stats, out var isSilent);

            Assert.False(ok);
            Assert.True(isSilent);
            Assert.Null(stats);
        }

        [Theory]
        [InlineData("")]
        [InlineData("not json at all")]
        [InlineData(@"{ ""input_i"" : ""NaN"", ""input_tp"" : ""-2.0"", ""input_lra"" : ""1.0"", ""input_thresh"" : ""-30.0"", ""target_offset"" : ""0.0"" }")]
        public void TryParse_MalformedOrNonFinite_ReturnsFalseNotSilent(string stderr)
        {
            var ok = LoudnormStats.TryParse(stderr, out var stats, out var isSilent);

            Assert.False(ok);
            Assert.False(isSilent);
            Assert.Null(stats);
        }

        [Fact]
        public void IsWithinTolerance_ChecksBothLufsAndTruePeak()
        {
            var cfg = new ThemeMakerOptions
            {
                TargetLoudnessLufs = -28.0,
                TruePeakDb = -2.0,
                NormalizeToleranceLu = 1.5,
            };

            Assert.True(LoudnormStats.IsWithinTolerance(
                new LoudnormStats { InputI = -27.2, InputTp = -5.0 }, cfg));

            // Too loud
            Assert.False(LoudnormStats.IsWithinTolerance(
                new LoudnormStats { InputI = -25.0, InputTp = -5.0 }, cfg));

            // Too quiet
            Assert.False(LoudnormStats.IsWithinTolerance(
                new LoudnormStats { InputI = -30.5, InputTp = -10.0 }, cfg));

            // Loudness in range, but true peak exceeds TruePeakDb + 0.5 (-1.5)
            Assert.False(LoudnormStats.IsWithinTolerance(
                new LoudnormStats { InputI = -28.0, InputTp = -0.8 }, cfg));
        }

        [Fact]
        public void BuildAudioFilter_WithStats_PrependsTwoPassLoudnormBeforeAfade()
        {
            var cfg = new ThemeMakerOptions();
            var stats = new LoudnormStats
            {
                InputI = -13.38,
                InputTp = 0.61,
                InputLra = 0.90,
                InputThresh = -23.44,
                TargetOffset = 0.02,
            };

            var filter = FfmpegRunner.BuildAudioFilter(0.5, 1.0, 29.0, stats, cfg);

            Assert.StartsWith("loudnorm=I=-28.0:TP=-2.0:LRA=11.0:measured_I=-13.38:measured_LRA=0.90:measured_TP=0.61:measured_thresh=-23.44:offset=0.02:linear=true,", filter);
            Assert.Contains(",afade=t=in:st=0:d=0.500,afade=t=out:st=29.000:d=1.000", filter);
        }

        [Fact]
        public void BuildAudioFilter_WithoutStats_OutputsFadeOnly()
        {
            var cfg = new ThemeMakerOptions();
            var filter = FfmpegRunner.BuildAudioFilter(0.5, 1.0, 29.0, null, cfg);

            Assert.Equal("afade=t=in:st=0:d=0.500,afade=t=out:st=29.000:d=1.000", filter);
        }

        [Fact]
        public void ThemeMakerOptions_DefaultsAndValidation_MatchExpected()
        {
            var opts = new ThemeMakerOptions();
            Assert.True(opts.NormalizeAudio);
            Assert.Equal(-28.0, opts.TargetLoudnessLufs);
            Assert.Equal(-2.0, opts.TruePeakDb);
            Assert.Equal(11.0, opts.LoudnessRangeLu);
            Assert.True(opts.NormalizeVideoBackdropAudio);
            Assert.Equal(1.5, opts.NormalizeToleranceLu);
            Assert.True(opts.NormalizeIncludeMovies);
        }

        [Fact]
        public void Plugin_ImplementsIHasThumbImage_WithEmbeddedPng()
        {
            Assert.True(typeof(IHasThumbImage).IsAssignableFrom(typeof(Plugin)));

            using var stream = typeof(Plugin).Assembly.GetManifestResourceStream("EmbyThemeMaker.thumb.png");
            Assert.NotNull(stream);

            var header = new byte[4];
            var read = stream.Read(header, 0, 4);
            Assert.Equal(4, read);
            Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, header);
        }

        [Fact]
        public void Plugin_ImplementsIHasWebPages_WithEmbeddedHtmlAndJs()
        {
            Assert.True(typeof(IHasWebPages).IsAssignableFrom(typeof(Plugin)));

            var asm = typeof(Plugin).Assembly;
            using var htmlStream = asm.GetManifestResourceStream("EmbyThemeMaker.Configuration.Settings.html");
            using var jsStream = asm.GetManifestResourceStream("EmbyThemeMaker.Configuration.Settings.js");
            Assert.NotNull(htmlStream);
            Assert.NotNull(jsStream);

            using var htmlReader = new StreamReader(htmlStream);
            using var jsReader = new StreamReader(jsStream);
            var html = htmlReader.ReadToEnd();
            var js = jsReader.ReadToEnd();

            Assert.Contains("data-controller=\"__plugin/ThemeMakerSettings\"", html);
            Assert.Contains("3132e1e1-5884-4478-8b20-b1db7de27b25", js);
        }

        [Fact]
        public void ThemeMakerPluginConfiguration_RoundTripsOptions()
        {
            var original = new ThemeMakerOptions
            {
                Mode = ThemeMode.Both,
                Force = true,
                IncludeMovies = true,
                OnlyUnderPath = @"D:\tv",
                Limit = 25,
                Prefer = SourcePref.First,
                AudioLang = "eng",
                Preset = X264Preset.Medium,
                Crf = 23,
                NormalizeAudio = true,
                TargetLoudnessLufs = -28.0,
                TruePeakDb = -2.0,
                LoudnessRangeLu = 11.0,
                NormalizeVideoBackdropAudio = true,
                NormalizeToleranceLu = 1.5,
                NormalizeIncludeMovies = true,
                Jobs = 4,
                MaxNewThemesPerRun = 10,
                RefreshAfter = false,
            };

            var dto = ThemeMakerPluginConfiguration.FromOptions(original);
            var roundTripped = dto.ToOptions();

            Assert.Equal(original.Mode, roundTripped.Mode);
            Assert.Equal(original.Force, roundTripped.Force);
            Assert.Equal(original.IncludeMovies, roundTripped.IncludeMovies);
            Assert.Equal(original.OnlyUnderPath, roundTripped.OnlyUnderPath);
            Assert.Equal(original.Limit, roundTripped.Limit);
            Assert.Equal(original.Prefer, roundTripped.Prefer);
            Assert.Equal(original.AudioLang, roundTripped.AudioLang);
            Assert.Equal(original.Preset, roundTripped.Preset);
            Assert.Equal(original.Crf, roundTripped.Crf);
            Assert.Equal(original.NormalizeAudio, roundTripped.NormalizeAudio);
            Assert.Equal(original.TargetLoudnessLufs, roundTripped.TargetLoudnessLufs);
            Assert.Equal(original.TruePeakDb, roundTripped.TruePeakDb);
            Assert.Equal(original.LoudnessRangeLu, roundTripped.LoudnessRangeLu);
            Assert.Equal(original.NormalizeVideoBackdropAudio, roundTripped.NormalizeVideoBackdropAudio);
            Assert.Equal(original.NormalizeToleranceLu, roundTripped.NormalizeToleranceLu);
            Assert.Equal(original.NormalizeIncludeMovies, roundTripped.NormalizeIncludeMovies);
            Assert.Equal(original.Jobs, roundTripped.Jobs);
            Assert.Equal(original.MaxNewThemesPerRun, roundTripped.MaxNewThemesPerRun);
            Assert.Equal(original.RefreshAfter, roundTripped.RefreshAfter);
        }
    }
}
