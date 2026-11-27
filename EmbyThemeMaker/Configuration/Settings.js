define(['baseView'], function (BaseView) {
    'use strict';

    function ThemeMakerSettingsView(view) {
        BaseView.apply(this, arguments);

        const pluginId = '3132e1e1-5884-4478-8b20-b1db7de27b25';
        const toastEl = view.querySelector('#tmToast');
        const form = view.querySelector('#tmForm');
        const saveBtn = view.querySelector('#tmSaveBtn');
        const reloadBtn = view.querySelector('#tmReloadBtn');
        const normDot = view.querySelector('#tmNormDot');
        const normBadge = view.querySelector('#tmNormBadge');

        function showToast(msg, isError) {
            toastEl.textContent = msg || '';
            toastEl.className = 'tm-toast ' + (isError ? 'is-err' : 'is-ok');
            toastEl.scrollIntoView({ behavior: 'smooth', block: 'nearest' });
        }

        function clearToast() {
            toastEl.textContent = '';
            toastEl.className = 'tm-toast';
        }

        function updateLoudnessStatus() {
            const enabled = form.elements.normalizeAudio.checked;
            const target = Number(form.elements.targetLoudnessLufs.value);
            normDot.className = 'tm-dot' + (enabled ? ' is-enabled' : '');
            normBadge.className = 'tm-badge' + (enabled ? ' is-enabled' : '');
            if (enabled) {
                const label = Number.isFinite(target) ? target.toFixed(1) + ' LUFS' : '-28.0 LUFS';
                normBadge.textContent = 'Enabled \u00B7 ' + label;
            } else {
                normBadge.textContent = 'Disabled';
            }
        }

        function isBareName(val) {
            const v = (val || '').trim();
            return v.length > 0 && v.indexOf('/') < 0 && v.indexOf('\\') < 0 && v.indexOf('..') < 0 && v.indexOf(':') < 0;
        }

        async function loadSettings() {
            saveBtn.disabled = true;
            try {
                const config = await window.ApiClient.getPluginConfiguration(pluginId);
                form.elements.mode.value = config.Mode || 'Video';
                form.elements.audioLang.value = config.AudioLang || '';
                form.elements.limit.value = config.Limit ?? 0;
                form.elements.onlyUnderPath.value = config.OnlyUnderPath || '';
                form.elements.force.checked = Boolean(config.Force);
                form.elements.includeMovies.checked = Boolean(config.IncludeMovies);

                form.elements.normalizeAudio.checked = config.NormalizeAudio !== false;
                form.elements.targetLoudnessLufs.value = config.TargetLoudnessLufs ?? -28.0;
                form.elements.truePeakDb.value = config.TruePeakDb ?? -2.0;
                form.elements.loudnessRangeLu.value = config.LoudnessRangeLu ?? 11.0;
                form.elements.normalizeToleranceLu.value = config.NormalizeToleranceLu ?? 1.5;
                form.elements.normalizeVideoBackdropAudio.checked = config.NormalizeVideoBackdropAudio !== false;
                form.elements.normalizeIncludeMovies.checked = config.NormalizeIncludeMovies !== false;

                form.elements.jobs.value = config.Jobs ?? 1;
                form.elements.maxNewThemesPerRun.value = config.MaxNewThemesPerRun ?? 1;
                form.elements.refreshAfter.checked = config.RefreshAfter !== false;

                form.elements.prefer.value = config.Prefer || 'Median';
                form.elements.minIntro.value = config.MinIntro ?? 8.0;
                form.elements.maxIntro.value = config.MaxIntro ?? 150.0;
                form.elements.padStart.value = config.PadStart ?? 0.0;
                form.elements.padEnd.value = config.PadEnd ?? 0.0;

                form.elements.maxHeight.value = config.MaxHeight ?? 1080;
                form.elements.crf.value = config.Crf ?? 20;
                form.elements.preset.value = config.Preset || 'Slow';
                form.elements.maxRate.value = config.MaxRate || '';
                form.elements.audioBitrate.value = config.AudioBitrate || '192k';
                form.elements.fadeIn.value = config.FadeIn ?? 0.5;
                form.elements.fadeOut.value = config.FadeOut ?? 1.0;

                form.elements.outDirName.value = config.OutDirName || 'backdrops';
                form.elements.outName.value = config.OutName || 'theme.mp4';
                form.elements.audioOutName.value = config.AudioOutName || 'theme.mp3';

                updateLoudnessStatus();
                saveBtn.disabled = false;
            } catch {
                showToast('Could not load Theme Maker settings.', true);
            }
        }

        form.elements.normalizeAudio.addEventListener('change', updateLoudnessStatus);
        form.elements.targetLoudnessLufs.addEventListener('input', updateLoudnessStatus);

        form.addEventListener('submit', async function (event) {
            event.preventDefault();
            clearToast();

            const targetLufs = Number(form.elements.targetLoudnessLufs.value);
            const truePeak = Number(form.elements.truePeakDb.value);
            const lra = Number(form.elements.loudnessRangeLu.value);
            const tolerance = Number(form.elements.normalizeToleranceLu.value);
            const minIntro = Number(form.elements.minIntro.value);
            const maxIntro = Number(form.elements.maxIntro.value);
            const jobs = Number(form.elements.jobs.value);
            const maxHeight = Number(form.elements.maxHeight.value);
            const crf = Number(form.elements.crf.value);
            const rateRe = /^\d+(\.\d+)?[kKmMgG]?$/;
            const maxRate = form.elements.maxRate.value.trim();
            const audioBitrate = form.elements.audioBitrate.value.trim();

            if (!Number.isFinite(targetLufs) || targetLufs < -50 || targetLufs > -5) {
                showToast('Target loudness must be between -50 and -5 LUFS.', true);
                return;
            }
            if (!Number.isFinite(truePeak) || truePeak < -9 || truePeak > 0) {
                showToast('True peak ceiling must be between -9 and 0 dBTP.', true);
                return;
            }
            if (!Number.isFinite(lra) || lra < 1 || lra > 50) {
                showToast('Loudness range (LRA) must be between 1 and 50 LU.', true);
                return;
            }
            if (!Number.isFinite(tolerance) || tolerance < 0.1 || tolerance > 10) {
                showToast('Skip tolerance must be between 0.1 and 10 LU.', true);
                return;
            }
            if (!Number.isFinite(minIntro) || !Number.isFinite(maxIntro) || maxIntro < minIntro) {
                showToast('Maximum intro length must be greater than or equal to minimum intro length.', true);
                return;
            }
            if (!Number.isInteger(jobs) || jobs < 1 || jobs > 16) {
                showToast('Parallel encodes must be a whole number between 1 and 16.', true);
                return;
            }
            if (!Number.isFinite(maxHeight) || maxHeight < 64 || !Number.isInteger(crf) || crf < 0 || crf > 51) {
                showToast('Max height must be >= 64 and CRF must be between 0 and 51.', true);
                return;
            }
            if (maxRate && !rateRe.test(maxRate)) {
                showToast('Peak bitrate cap must be a number with optional k/M/G suffix (e.g. 4M).', true);
                return;
            }
            if (!audioBitrate || !rateRe.test(audioBitrate)) {
                showToast('Audio bitrate must be a number with optional k/M/G suffix (e.g. 192k).', true);
                return;
            }
            if (!isBareName(form.elements.outDirName.value) || !isBareName(form.elements.outName.value) || !isBareName(form.elements.audioOutName.value)) {
                showToast('Output subfolder and filenames must be plain names without slashes or "..".', true);
                return;
            }

            saveBtn.disabled = true;
            try {
                const config = await window.ApiClient.getPluginConfiguration(pluginId);
                config.Mode = form.elements.mode.value;
                config.AudioLang = form.elements.audioLang.value.trim();
                config.Limit = Math.max(0, Math.trunc(Number(form.elements.limit.value) || 0));
                config.OnlyUnderPath = form.elements.onlyUnderPath.value.trim();
                config.Force = form.elements.force.checked;
                config.IncludeMovies = form.elements.includeMovies.checked;

                config.NormalizeAudio = form.elements.normalizeAudio.checked;
                config.TargetLoudnessLufs = targetLufs;
                config.TruePeakDb = truePeak;
                config.LoudnessRangeLu = lra;
                config.NormalizeToleranceLu = tolerance;
                config.NormalizeVideoBackdropAudio = form.elements.normalizeVideoBackdropAudio.checked;
                config.NormalizeIncludeMovies = form.elements.normalizeIncludeMovies.checked;

                config.Jobs = jobs;
                config.MaxNewThemesPerRun = Math.max(0, Math.trunc(Number(form.elements.maxNewThemesPerRun.value) || 0));
                config.RefreshAfter = form.elements.refreshAfter.checked;

                config.Prefer = form.elements.prefer.value;
                config.MinIntro = Math.max(0, minIntro);
                config.MaxIntro = Math.max(0, maxIntro);
                config.PadStart = Math.max(0, Number(form.elements.padStart.value) || 0);
                config.PadEnd = Math.max(0, Number(form.elements.padEnd.value) || 0);

                config.MaxHeight = Math.trunc(maxHeight);
                config.Crf = crf;
                config.Preset = form.elements.preset.value;
                config.MaxRate = maxRate;
                config.AudioBitrate = audioBitrate;
                config.FadeIn = Math.max(0, Number(form.elements.fadeIn.value) || 0);
                config.FadeOut = Math.max(0, Number(form.elements.fadeOut.value) || 0);

                config.OutDirName = form.elements.outDirName.value.trim();
                config.OutName = form.elements.outName.value.trim();
                config.AudioOutName = form.elements.audioOutName.value.trim();

                await window.ApiClient.updatePluginConfiguration(pluginId, config);
                updateLoudnessStatus();
                showToast('Settings saved.', false);
            } catch {
                showToast('Could not save Theme Maker settings.', true);
            } finally {
                saveBtn.disabled = false;
            }
        });

        reloadBtn.addEventListener('click', function () {
            clearToast();
            loadSettings();
        });

        this.onResume = function () {
            BaseView.prototype.onResume.apply(this, arguments);
            clearToast();
            loadSettings();
        };
    }

    ThemeMakerSettingsView.prototype = Object.create(BaseView.prototype);
    ThemeMakerSettingsView.prototype.constructor = ThemeMakerSettingsView;

    return ThemeMakerSettingsView;
});
