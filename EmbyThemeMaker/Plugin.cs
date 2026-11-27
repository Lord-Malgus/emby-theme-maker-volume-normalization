using System;
using System.Collections.Generic;
using System.IO;
using EmbyThemeMaker.Config;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Controller;
using MediaBrowser.Model.Drawing;
using MediaBrowser.Model.Logging;
using MediaBrowser.Model.Plugins;

namespace EmbyThemeMaker
{
    /// <summary>
    /// Entry point for the Theme Maker plugin. Uses <see cref="IHasWebPages"/> with an embedded
    /// card-based HTML/JS settings page and <see cref="ThemeMakerOptionsStore"/> as the backing
    /// store. The generation and normalization logic runs from Scheduled Tasks.
    /// </summary>
    public class Plugin : BasePlugin, IHasWebPages, IHasPluginConfiguration, IHasThumbImage
    {
        private readonly ThemeMakerOptionsStore _optionsStore;

        public static Plugin Instance { get; private set; }

        public Plugin(IServerApplicationHost applicationHost, ILogManager logManager)
        {
            var logger = logManager.GetLogger(Name);
            _optionsStore = new ThemeMakerOptionsStore(applicationHost, logger, Name);
            Instance = this;
            logger.Info("[ThemeMaker] plugin loaded. Run it from Dashboard -> Scheduled Tasks: " +
                        "\"Theme Maker: Generate\", \"Theme Maker: Preview (read-only)\", or \"Theme Maker: Normalize Existing Themes\".");
        }

        public override string Name => "Theme Maker";

        public override string Description =>
            "Generate per-series theme videos and music from Emby intro markers, using the " +
            "server's built-in ffmpeg. Runs from Scheduled Tasks.";

        public override Guid Id => new Guid("3132e1e1-5884-4478-8b20-b1db7de27b25");

        public Stream GetThumbImage()
        {
            return GetType().Assembly.GetManifestResourceStream(GetType().Namespace + ".thumb.png");
        }

        public ImageFormat ThumbImageFormat => ImageFormat.Png;

        /// <summary>Live, persisted settings — the single source of truth for the plugin.</summary>
        public ThemeMakerOptions Options => _optionsStore.GetOptions();

        public IEnumerable<PluginPageInfo> GetPages()
        {
            var ns = GetType().Namespace;
            return new[]
            {
                new PluginPageInfo
                {
                    Name = "ThemeMaker",
                    DisplayName = "Theme Maker",
                    MenuIcon = "movie",
                    EnableInMainMenu = true,
                    IsMainConfigPage = true,
                    EmbeddedResourcePath = ns + ".Configuration.Settings.html",
                },
                new PluginPageInfo
                {
                    Name = "ThemeMakerSettings",
                    EmbeddedResourcePath = ns + ".Configuration.Settings.js",
                },
            };
        }

        public Type ConfigurationType => typeof(ThemeMakerPluginConfiguration);

        public BasePluginConfiguration Configuration =>
            ThemeMakerPluginConfiguration.FromOptions(_optionsStore.GetOptions());

        public void UpdateConfiguration(BasePluginConfiguration configuration)
        {
            if (configuration is ThemeMakerPluginConfiguration dto)
            {
                _optionsStore.SetOptions(dto.ToOptions());
            }
        }

        public void SetStartupInfo(Action<string> directoryCreateFn)
        {
        }
    }
}
