# Changelog

## v1.2.0

- **Card-based settings UI**: Redesigned the Dashboard → Theme Maker settings page with clean rounded cards, multi-column grids, collapsible advanced sections (**Intro Selection**, **Encoding & Output Files**), an Emby-green primary **Save Settings** button, and toast feedback.
- **Live loudness status badge**: Added a status indicator and pill badge on the **Audio Loudness (EBU R128)** card showing whether normalization is enabled and the active LUFS target.
- **Seamless configuration persistence**: Kept `Theme Maker.json` as the backing store so existing settings carry over untouched.

## v1.1.2

- **Plugin card logo**: Updated the embedded 16:9 plugin thumbnail (`thumb.png`) to include the **THEME MAKER** title alongside the cinema + audio equalizer emblem.

## v1.1.1

- **Plugin thumbnail support**: Added `IHasThumbImage` to `Plugin` with an embedded 16:9 PNG icon so Theme Maker displays a custom card image in Dashboard → Plugins.

## v1.1.0

- **Two-pass EBU R128 loudness normalization**: Added configurable `loudnorm` support in `FfmpegRunner` (default `-28.0 LUFS`, `-2.0 dBTP` true peak ceiling, `11.0 LU` LRA) for newly generated `theme.mp3` and `backdrops/theme.mp4` audio.
- **Normalize Existing Themes scheduled task**: Added **Theme Maker: Normalize Existing Themes** to scan existing `theme.mp3` / `theme-music/*` (and optionally `backdrops/theme.mp4` with lossless video stream copy), skipping files already within `±1.5 LU` tolerance.
- **Settings & documentation**: Added Audio Loudness settings to `ThemeMakerOptions`, unit tests, and fork documentation in `README.md`.
