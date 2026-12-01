using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using CozyXenLauncher.Models;
using CozyXenLauncher.Services;

namespace CozyXenLauncher
{
    public partial class MainWindow : Window
    {
        private HardwareInfo _hardware;
        private RuntimeInfo _runtime;
        private LauncherSettings _settings;
        private FrameStatsResult _currentStats;
        private bool _isInitialized;
        private bool _isLoadingUi;

        private sealed class CsvItem
        {
            public string FilePath { get; set; }
            public string FileName { get; set; }
            public override string ToString() => FileName;
        }

        public MainWindow()
        {
            InitializeComponent();
            PopulateProfileDropdown();
            _isInitialized = true;
            Loaded += MainWindow_Loaded;
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            string defaultRuntimeDir = RuntimeInspector.DiscoverDefaultRuntimeDir();
            _settings = SettingsService.LoadOrDefault(defaultRuntimeDir);
            BindSettingsToUi();

            // Detect hardware & inspect runtime once asynchronously (no continuous polling)
            await RefreshHardwareAndRuntimeAsync();
            RefreshCsvLogList();
            RefreshSanitizedPreview();
        }

        private void PopulateProfileDropdown()
        {
            _isLoadingUi = true;
            CmbProfile.Items.Clear();
            foreach (var p in SettingsService.CompatibilityProfiles)
            {
                CmbProfile.Items.Add(new ComboBoxItem { Content = p.DisplayName, Tag = p.Key });
            }
            _isLoadingUi = false;
        }

        private async Task RefreshHardwareAndRuntimeAsync()
        {
            TxtHeaderRuntimeStatus.Text = "Scanning hardware & runtime...";
            string runtimeDir = _settings?.RuntimeDir ?? string.Empty;

            var hwTask = Task.Run(() => HardwareDetector.DetectOnce());
            var rtTask = Task.Run(() => RuntimeInspector.Inspect(runtimeDir));
            await Task.WhenAll(hwTask, rtTask);

            _hardware = hwTask.Result;
            _runtime = rtTask.Result;

            UpdateHardwareUi();
            UpdateRuntimeUi();
            UpdateFrameGenAvailability();
            ValidateTargetAndDisplay();
            UpdateOverviewSummary();
        }

        private void UpdateHardwareUi()
        {
            if (_hardware == null) return;

            TxtCpuInfo.Text = _hardware.CpuCores > 0
                ? $"{_hardware.CpuName} ({_hardware.CpuCores}C / {_hardware.CpuThreads}T)"
                : $"{_hardware.CpuName} ({_hardware.CpuThreads} Threads)";
            if (_hardware.PrimaryGpu != null)
            {
                TxtGpuInfo.Text = string.IsNullOrEmpty(_hardware.PrimaryGpu.DriverVersion)
                    ? _hardware.PrimaryGpu.Name
                    : $"{_hardware.PrimaryGpu.Name} (Driver {_hardware.PrimaryGpu.DriverVersion})";
                TxtVramInfo.Text = $"{_hardware.PrimaryGpu.DedicatedVramGb:0.0} GB";
            }
            else
            {
                TxtGpuInfo.Text = "No GPU detected";
                TxtVramInfo.Text = "Unknown";
            }

            TxtRamInfo.Text = $"{_hardware.InstalledRamGb:0.0} GB (Free commit {_hardware.FreeCommitGb:0.0} GB)";

            var tiers = HardwareDetector.BuildHardwareProfileTiers(_hardware);
            var vramTiers = new List<HardwareProfileTier>();
            var ramTiers = new List<HardwareProfileTier>();
            var matched = new List<string>();

            foreach (var t in tiers)
            {
                if (t.Category == "VRAM") vramTiers.Add(t);
                else ramTiers.Add(t);
                if (t.MatchesDetectedHardware) matched.Add($"{t.Title} ({t.Classification})");
            }

            ListVramTiers.ItemsSource = vramTiers;
            ListRamTiers.ItemsSource = ramTiers;

            TxtHardwareTierSummary.Text = matched.Count > 0
                ? "Matched tiers: " + string.Join(" · ", matched)
                : "Hardware outside reference tiers (16 GB VRAM / 32 GB RAM).";
        }

        private void UpdateRuntimeUi()
        {
            if (_runtime == null) return;

            TxtRuntimeDir.Text = _runtime.RuntimeDir;
            TxtRuntimeVersion.Text = !string.IsNullOrEmpty(_runtime.FileProductVersion) && _runtime.WaveJsonPresent && _runtime.WaveNumber.HasValue
                ? $"{_runtime.RuntimeVersion} (Wave {_runtime.WaveNumber} · {_runtime.WaveCommit})"
                : _runtime.RuntimeVersion;
            BtnVerifyRuntimeVersion.IsEnabled = _runtime.RuntimeExeExists;

            TxtRuntimeShaOverview.Text = string.IsNullOrEmpty(_runtime.RuntimeSha256)
                ? "Unavailable"
                : _runtime.RuntimeSha256;

            string agilityText = _runtime.AgilitySdkPresent ? "Agility SDK: Present" : "Agility SDK: Missing";
            string fgText = _runtime.FidelityFxFrameGenSupported ? "FidelityFX FG: Supported" : "FidelityFX FG: Not present";
            string sumText = _runtime.MatchesSha256Sums.HasValue
                ? (_runtime.MatchesSha256Sums.Value ? "SHA256SUMS: Exact match" : "SHA256SUMS: Custom build (differs from base manifest)")
                : "SHA256SUMS: Not present";

            TxtRuntimeCapabilities.Text = $"{agilityText}  ·  {fgText}  ·  {sumText}";

            TxtDiagRuntimeSha.Text = string.IsNullOrEmpty(_runtime.RuntimeSha256) ? "N/A" : _runtime.RuntimeSha256;
            TxtDiagAgilitySha.Text = string.IsNullOrEmpty(_runtime.AgilityDllSha256) ? "N/A" : _runtime.AgilityDllSha256;
            TxtDiagLauncherSha.Text = RuntimeInspector.ComputeSha256(Assembly.GetExecutingAssembly().Location);

            if (_runtime.IsValidRuntimeFolder)
            {
                HeaderStatusDot.Fill = (Brush)FindResource("StatusOkTextBrush");
                TxtHeaderRuntimeStatus.Text = $"Runtime ready · {_runtime.RuntimeVersion}";
            }
            else
            {
                HeaderStatusDot.Fill = (Brush)FindResource("CrimsonTextBrush");
                TxtHeaderRuntimeStatus.Text = "Runtime folder incomplete";
            }
        }

        private void BindSettingsToUi()
        {
            if (_settings == null) return;
            _isLoadingUi = true;

            TxtRuntimeDir.Text = _settings.RuntimeDir;
            TxtTargetExe.Text = _settings.TargetAppExe;
            SelectComboByTag(CmbConsoleModel, _settings.ConsoleModel);
            SelectComboByTag(CmbProfile, _settings.CompatibilityProfile);
            UpdateProfileBlurb(_settings.CompatibilityProfile);
            ChkExitAfterLaunch.IsChecked = _settings.ExitAfterLaunch;

            TxtThinThreads.Text = _settings.ThinThreads.ToString();
            TxtSubmitFrames.Text = _settings.SubmitFrames.ToString();
            TxtPipelineWorkers.Text = _settings.PipelineWorkers.ToString();

            ChkFrameGen.IsChecked = _settings.FrameGenEnabled;
            ChkFrameGenHudless.IsChecked = _settings.FrameGenHudless;
            ChkFrameGenAhead.IsChecked = _settings.FrameGenAhead;
            ChkAllowTearing.IsChecked = _settings.AllowTearing;
            ChkVSync.IsChecked = _settings.VSync;

            SetResolutionControls(_settings.OutputResolution);
            SelectComboByTag(CmbWindowMode, _settings.WindowMode);

            TxtJoinParts.Text = _settings.JoinParts.ToString();
            SelectComboByTag(CmbFilePhysical, _settings.FilePhysical);
            SelectComboByTag(CmbOverlayCorner, _settings.OverlayCorner);
            TxtPipelineWaitMs.Text = _settings.PipelineWaitMs ?? string.Empty;

            ChkHelperPriority.IsChecked = _settings.HelperPriority;
            ChkPortDescriptors.IsChecked = _settings.PortDescriptors;
            ChkOverlayEnabled.IsChecked = _settings.OverlayEnabled;
            ChkSkipIntro.IsChecked = _settings.SkipIntro;
            ChkRecordFrameCsv.IsChecked = _settings.RecordFrameTimesCsv;
            ChkPhase2Profile.IsChecked = _settings.Phase2Profile;
            ChkHeapRecheck.IsChecked = _settings.HeapRecheck;
            ChkLaneCore.IsChecked = _settings.LaneCore;
            ChkExperimentalCbv.IsChecked = _settings.ExperimentalCbv;

            _isLoadingUi = false;

            UpdateFrameGenAvailability();
            ValidateTargetAndDisplay();
            UpdateOverviewSummary();
        }

        private bool TryReadSettingsFromUi(out LauncherSettings candidate, out List<string> parseErrors)
        {
            parseErrors = new List<string>();
            candidate = _settings.Clone();

            candidate.RuntimeDir = TxtRuntimeDir.Text.Trim();
            candidate.TargetAppExe = TxtTargetExe.Text.Trim();
            candidate.ConsoleModel = GetSelectedTag(CmbConsoleModel, "series-s");
            candidate.CompatibilityProfile = GetSelectedTag(CmbProfile, "reference");
            candidate.ExitAfterLaunch = ChkExitAfterLaunch.IsChecked == true;

            int v;
            if (int.TryParse(TxtThinThreads.Text.Trim(), out v)) candidate.ThinThreads = v;
            else parseErrors.Add("Translation workers must be a valid integer.");

            if (int.TryParse(TxtSubmitFrames.Text.Trim(), out v)) candidate.SubmitFrames = v;
            else parseErrors.Add("Submission frames ahead must be a valid integer.");

            if (int.TryParse(TxtPipelineWorkers.Text.Trim(), out v)) candidate.PipelineWorkers = v;
            else parseErrors.Add("Pipeline workers must be a valid integer.");

            if (int.TryParse(TxtJoinParts.Text.Trim(), out v)) candidate.JoinParts = v;
            else parseErrors.Add("Joined list parts must be a valid integer.");

            candidate.FrameGenEnabled = ChkFrameGen.IsChecked == true;
            candidate.FrameGenHudless = ChkFrameGenHudless.IsChecked == true;
            candidate.FrameGenAhead = ChkFrameGenAhead.IsChecked == true;
            candidate.AllowTearing = ChkAllowTearing.IsChecked == true;
            candidate.VSync = ChkVSync.IsChecked == true;

            string resTag = GetSelectedTag(CmbResolutionPreset, string.Empty);
            candidate.OutputResolution = resTag == "custom" ? TxtCustomResolution.Text.Trim() : resTag;
            candidate.WindowMode = GetSelectedTag(CmbWindowMode, "windowed");

            candidate.FilePhysical = GetSelectedTag(CmbFilePhysical, "auto");
            candidate.OverlayCorner = GetSelectedTag(CmbOverlayCorner, "top-right");
            candidate.PipelineWaitMs = TxtPipelineWaitMs.Text.Trim();
            candidate.HelperPriority = ChkHelperPriority.IsChecked == true;
            candidate.PortDescriptors = ChkPortDescriptors.IsChecked == true;
            candidate.OverlayEnabled = ChkOverlayEnabled.IsChecked == true;
            candidate.SkipIntro = ChkSkipIntro.IsChecked == true;
            candidate.RecordFrameTimesCsv = ChkRecordFrameCsv.IsChecked == true;
            candidate.Phase2Profile = ChkPhase2Profile.IsChecked == true;
            candidate.HeapRecheck = ChkHeapRecheck.IsChecked == true;
            candidate.LaneCore = ChkLaneCore.IsChecked == true;
            candidate.ExperimentalCbv = ChkExperimentalCbv.IsChecked == true;

            return parseErrors.Count == 0;
        }

        private void UpdateFrameGenAvailability()
        {
            bool supported = _runtime != null && _runtime.FidelityFxFrameGenSupported;
            ChkFrameGen.IsEnabled = supported;
            ChkFrameGenHudless.IsEnabled = supported;
            ChkFrameGenAhead.IsEnabled = supported;
            if (!supported)
            {
                TxtFgSupportHint.Text = "Not supported in current runtime folder (FidelityFX Frame Generation DLLs not found).";
            }
            else
            {
                TxtFgSupportHint.Text = "Interpolates displayed frames; native FPS remains unchanged.";
            }
        }

        private void ValidateTargetAndDisplay()
        {
            if (_settings == null) return;
            _settings.TargetAppExe = TxtTargetExe.Text.Trim();

            var summary = SettingsService.Validate(_settings, _runtime, requireTargetApp: true);
            if (summary.IsValid)
            {
                BorderTargetValidation.Background = (Brush)FindResource("StatusOkBgBrush");
                BorderTargetValidation.BorderBrush = (Brush)FindResource("StatusOkBorderBrush");
                TxtTargetValidation.Foreground = (Brush)FindResource("StatusOkTextBrush");
                TxtTargetValidation.Text = "Authorized test application verified (MicrosoftGame.config present). Ready to launch.";
                TxtFooterMessage.Text = "Configuration validated and ready.";
                TxtFooterMessage.Foreground = (Brush)FindResource("TextSecondaryBrush");
            }
            else
            {
                BorderTargetValidation.Background = (Brush)FindResource("StatusWarnBgBrush");
                BorderTargetValidation.BorderBrush = (Brush)FindResource("StatusWarnBorderBrush");
                TxtTargetValidation.Foreground = (Brush)FindResource("StatusWarnTextBrush");
                TxtTargetValidation.Text = string.Join(" ", summary.Errors);
                TxtFooterMessage.Text = summary.Errors[0];
                TxtFooterMessage.Foreground = (Brush)FindResource("StatusWarnTextBrush");
            }
        }

        private void UpdateOverviewSummary()
        {
            if (_settings == null) return;

            string profileName = _settings.CompatibilityProfile;
            foreach (var p in SettingsService.CompatibilityProfiles)
            {
                if (string.Equals(p.Key, _settings.CompatibilityProfile, StringComparison.OrdinalIgnoreCase))
                {
                    profileName = p.DisplayName;
                    break;
                }
            }

            TxtOverviewProfile.Text = profileName;
            string resLabel = string.IsNullOrWhiteSpace(_settings.OutputResolution) ? "Default (3840x2160)" : _settings.OutputResolution;
            string fgLabel = (_settings.FrameGenEnabled && (_runtime?.FidelityFxFrameGenSupported ?? false)) ? "ON" : "OFF";
            TxtOverviewConfigSummary.Text =
                $"Translation Workers: {_settings.ThinThreads}  ·  Submission Frames Ahead: {_settings.SubmitFrames}  ·  Pipeline Workers: {_settings.PipelineWorkers}\n" +
                $"Frame Generation: {fgLabel}  ·  Display Mode: {resLabel} ({_settings.WindowMode})  ·  Console Target: {_settings.ConsoleModel}";
        }

        // ==================== NAVIGATION ====================

        private void NavTab_Checked(object sender, RoutedEventArgs e)
        {
            if (!_isInitialized || ViewOverview == null) return;
            ViewOverview.Visibility = NavOverview.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            ViewSettings.Visibility = NavSettings.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            ViewProfiles.Visibility = NavProfiles.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            ViewDiagnostics.Visibility = NavDiagnostics.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        }

        private void BtnGoToSettings_Click(object sender, RoutedEventArgs e)
        {
            NavSettings.IsChecked = true;
        }

        // ==================== OVERVIEW HANDLERS ====================

        private async void BtnRescanHardware_Click(object sender, RoutedEventArgs e)
        {
            await RefreshHardwareAndRuntimeAsync();
        }

        private async void BtnVerifyRuntimeVersion_Click(object sender, RoutedEventArgs e)
        {
            if (_runtime == null || !_runtime.RuntimeExeExists)
            {
                MessageBox.Show("Runtime executable was not found in the selected runtime directory.", "Verify Binary", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            bool trusted = _runtime.IsTrustVerifiedByManifest;
            if (!trusted)
            {
                var confirm = MessageBox.Show(
                    "The runtime binary SHA-256 does not match an official SHA256SUMS.txt manifest entry.\n\n" +
                    $"SHA-256: {_runtime.RuntimeSha256}\n\n" +
                    "Do you explicitly trust this executable to run '--version' (2-second timeout)?",
                    "Explicit Trust Required",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Question,
                    MessageBoxResult.No);
                if (confirm != MessageBoxResult.Yes)
                    return;
                trusted = true;
            }

            BtnVerifyRuntimeVersion.IsEnabled = false;
            TxtRuntimeVersion.Text = "Querying (--version)...";
            try
            {
                string exePath = _runtime.RuntimeExePath;
                string ver = await Task.Run(() => RuntimeInspector.QueryRuntimeVersionTrusted(exePath, trusted, 2000));
                _runtime.VersionExecuted = true;
                _runtime.RuntimeVersion = _runtime.WaveJsonPresent && _runtime.WaveNumber.HasValue
                    ? $"{ver} (Wave {_runtime.WaveNumber} · {_runtime.WaveCommit})"
                    : ver;
                TxtRuntimeVersion.Text = _runtime.RuntimeVersion;
                TxtHeaderRuntimeStatus.Text = $"Runtime ready · {ver}";
                RefreshSanitizedPreview();
            }
            catch (Exception ex)
            {
                TxtRuntimeVersion.Text = "Verification failed: " + ex.Message;
            }
            finally
            {
                BtnVerifyRuntimeVersion.IsEnabled = true;
            }
        }

        private async void BtnBrowseRuntime_Click(object sender, RoutedEventArgs e)
        {
            string fallbackParent = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, ".."));
            var dlg = new OpenFileDialog
            {
                Title = "Select RAZDA4A_XEN.exe inside your runtime directory",
                Filter = "Runtime executable (RAZDA4A_XEN.exe)|RAZDA4A_XEN.exe|Executable files (*.exe)|*.exe",
                InitialDirectory = Directory.Exists(_settings?.RuntimeDir) ? _settings.RuntimeDir : fallbackParent
            };
            if (dlg.ShowDialog() == true)
            {
                _settings.RuntimeDir = Path.GetDirectoryName(dlg.FileName) ?? string.Empty;
                SettingsService.Save(_settings);
                await RefreshHardwareAndRuntimeAsync();
                RefreshCsvLogList();
                RefreshSanitizedPreview();
            }
        }

        private void BtnBrowseTargetExe_Click(object sender, RoutedEventArgs e)
        {
            string initial = string.Empty;
            if (!string.IsNullOrWhiteSpace(TxtTargetExe.Text))
            {
                try { initial = Path.GetDirectoryName(TxtTargetExe.Text.Trim()); } catch { }
            }

            var dlg = new OpenFileDialog
            {
                Title = "Select authorized test application executable",
                Filter = "Executable files (*.exe)|*.exe|All files (*.*)|*.*",
                InitialDirectory = !string.IsNullOrEmpty(initial) && Directory.Exists(initial) ? initial : Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
            };
            if (dlg.ShowDialog() == true)
            {
                TxtTargetExe.Text = dlg.FileName;
                _settings.TargetAppExe = dlg.FileName;
                SettingsService.Save(_settings);
                ValidateTargetAndDisplay();
            }
        }

        private void TxtTargetExe_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!_isInitialized || _isLoadingUi || _settings == null) return;
            ValidateTargetAndDisplay();
        }

        private void CmbConsoleModel_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitialized || _isLoadingUi || _settings == null) return;
            _settings.ConsoleModel = GetSelectedTag(CmbConsoleModel, "series-s");
            SettingsService.Save(_settings);
            UpdateOverviewSummary();
        }

        private void ChkExitAfterLaunch_Changed(object sender, RoutedEventArgs e)
        {
            if (!_isInitialized || _isLoadingUi || _settings == null) return;
            _settings.ExitAfterLaunch = ChkExitAfterLaunch.IsChecked == true;
            SettingsService.Save(_settings);
        }

        private void BtnLaunch_Click(object sender, RoutedEventArgs e)
        {
            if (_settings == null) return;
            LauncherSettings candidate;
            List<string> parseErrors;
            if (!TryReadSettingsFromUi(out candidate, out parseErrors))
            {
                MessageBox.Show(string.Join("\n", parseErrors), "Settings Validation Failed", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var validation = SettingsService.Validate(candidate, _runtime, requireTargetApp: true);
            if (!validation.IsValid)
            {
                MessageBox.Show(string.Join("\n", validation.Errors), "Cannot Launch Runtime", MessageBoxButton.OK, MessageBoxImage.Warning);
                ValidateTargetAndDisplay();
                return;
            }

            try
            {
                _settings = candidate;
                SettingsService.Save(_settings);
                LaunchService.LaunchRuntime(_settings, _runtime);

                if (_settings.ExitAfterLaunch)
                {
                    Application.Current.Shutdown(0);
                }
                else
                {
                    TxtFooterMessage.Text = "Runtime started successfully.";
                    TxtFooterMessage.Foreground = (Brush)FindResource("StatusOkTextBrush");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to start runtime:\n" + ex.Message, "Launch Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ==================== SETTINGS HANDLERS ====================

        private void CmbProfile_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitialized || _isLoadingUi || _settings == null) return;
            string key = GetSelectedTag(CmbProfile, "reference");
            SettingsService.ApplyCompatibilityProfile(_settings, key);
            BindSettingsToUi();
            TxtSettingsValidation.Text = "Profile loaded. Click 'Validate & Apply' to save changes.";
            TxtSettingsValidation.Foreground = (Brush)FindResource("TextSecondaryBrush");
        }

        private void UpdateProfileBlurb(string key)
        {
            foreach (var p in SettingsService.CompatibilityProfiles)
            {
                if (string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    TxtProfileBlurb.Text = p.Summary;
                    return;
                }
            }
            TxtProfileBlurb.Text = string.Empty;
        }

        private void CmbResolutionPreset_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitialized || TxtCustomResolution == null) return;
            string tag = GetSelectedTag(CmbResolutionPreset, string.Empty);
            TxtCustomResolution.Visibility = tag == "custom" ? Visibility.Visible : Visibility.Collapsed;
        }

        private void BtnRestoreDefaults_Click(object sender, RoutedEventArgs e)
        {
            if (_settings == null) return;
            _settings = SettingsService.CreateReferenceDefaults(_settings.RuntimeDir, _settings.TargetAppExe);
            SettingsService.Save(_settings);
            BindSettingsToUi();
            TxtSettingsValidation.Text = "Restored preserved C0ZY-XEN Reference Defaults (6 translation workers, 1 submit frame, 4 pipeline workers).";
            TxtSettingsValidation.Foreground = (Brush)FindResource("StatusOkTextBrush");
        }

        private void BtnApplySettings_Click(object sender, RoutedEventArgs e)
        {
            if (_settings == null) return;
            LauncherSettings candidate;
            List<string> parseErrors;
            if (!TryReadSettingsFromUi(out candidate, out parseErrors))
            {
                TxtSettingsValidation.Text = string.Join(" ", parseErrors);
                TxtSettingsValidation.Foreground = (Brush)FindResource("CrimsonTextBrush");
                return;
            }

            var validation = SettingsService.Validate(candidate, _runtime, requireTargetApp: false);
            if (!validation.IsValid)
            {
                TxtSettingsValidation.Text = string.Join(" ", validation.Errors);
                TxtSettingsValidation.Foreground = (Brush)FindResource("CrimsonTextBrush");
                return;
            }

            _settings = candidate;
            SettingsService.Save(_settings);
            UpdateOverviewSummary();
            ValidateTargetAndDisplay();
            RefreshSanitizedPreview();

            if (validation.Warnings.Count > 0)
            {
                TxtSettingsValidation.Text = "Applied with note: " + string.Join(" ", validation.Warnings);
                TxtSettingsValidation.Foreground = (Brush)FindResource("StatusWarnTextBrush");
            }
            else
            {
                TxtSettingsValidation.Text = "All settings validated and applied.";
                TxtSettingsValidation.Foreground = (Brush)FindResource("StatusOkTextBrush");
            }
        }

        // ==================== DIAGNOSTICS HANDLERS ====================

        private void BtnCopyRuntimeSha_Click(object sender, RoutedEventArgs e)
        {
            if (_runtime != null && !string.IsNullOrEmpty(_runtime.RuntimeSha256))
            {
                Clipboard.SetText(_runtime.RuntimeSha256);
                TxtFooterMessage.Text = "Runtime SHA-256 copied to clipboard.";
            }
        }

        private void BtnOpenLogDir_Click(object sender, RoutedEventArgs e)
        {
            string dir = _runtime?.RuntimeDir;
            if (string.IsNullOrWhiteSpace(dir)) return;

            string logsDir = Path.Combine(dir, "logs");
            string target = Directory.Exists(logsDir) ? logsDir : dir;
            if (Directory.Exists(target))
            {
                Process.Start("explorer.exe", $"\"{target}\"");
            }
        }

        private void RefreshCsvLogList()
        {
            CmbCsvLogs.Items.Clear();
            var files = FrameStatsService.FindCompatibleCsvLogs(_runtime?.RuntimeDir);
            foreach (var f in files)
            {
                CmbCsvLogs.Items.Add(new CsvItem { FilePath = f, FileName = Path.GetFileName(f) });
            }

            if (CmbCsvLogs.Items.Count > 0)
            {
                CmbCsvLogs.SelectedIndex = 0;
            }
            else
            {
                ClearFrameStatsUi();
            }
        }

        private void BtnRefreshCsv_Click(object sender, RoutedEventArgs e)
        {
            RefreshCsvLogList();
        }

        private void BtnBrowseCsv_Click(object sender, RoutedEventArgs e)
        {
            string logsDir = !string.IsNullOrWhiteSpace(_runtime?.RuntimeDir) ? Path.Combine(_runtime.RuntimeDir, "logs") : string.Empty;
            var dlg = new OpenFileDialog
            {
                Title = "Select compatible frame-time CSV log (elapsed_s,dt_ms,draws)",
                Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
                InitialDirectory = Directory.Exists(logsDir) ? logsDir : Environment.GetFolderPath(Environment.SpecialFolder.Desktop)
            };
            if (dlg.ShowDialog() == true)
            {
                if (!FrameStatsService.IsCompatibleCsv(dlg.FileName))
                {
                    MessageBox.Show("The selected CSV does not contain the required 'elapsed_s,dt_ms,draws' header.", "Incompatible CSV", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }
                var item = new CsvItem { FilePath = dlg.FileName, FileName = Path.GetFileName(dlg.FileName) };
                CmbCsvLogs.Items.Insert(0, item);
                CmbCsvLogs.SelectedIndex = 0;
            }
        }

        private void CmbCsvLogs_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_isInitialized || _isLoadingUi) return;
            LoadSelectedCsvStats();
        }

        private void ChkExcludeWarmup_Changed(object sender, RoutedEventArgs e)
        {
            if (!_isInitialized || _isLoadingUi) return;
            LoadSelectedCsvStats();
        }

        private void LoadSelectedCsvStats()
        {
            if (!_isInitialized || CmbCsvLogs == null) return;
            var item = CmbCsvLogs.SelectedItem as CsvItem;
            if (item == null || !File.Exists(item.FilePath))
            {
                ClearFrameStatsUi();
                return;
            }

            try
            {
                bool excludeWarmup = ChkExcludeWarmup.IsChecked == true;
                _currentStats = FrameStatsService.Compute(item.FilePath, excludeWarmup);
                TxtStatMeanFps.Text = _currentStats.RetainedRows > 0 ? $"{_currentStats.MeanFps:0.00} FPS" : "-";
                TxtStatOnePercentLow.Text = _currentStats.RetainedRows > 0 ? $"{_currentStats.OnePercentLowFps:0.00} FPS" : "-";
                TxtStatPercentiles.Text = _currentStats.RetainedRows > 0
                    ? $"{_currentStats.MedianMs:0.0} / {_currentStats.P95Ms:0.0} / {_currentStats.P99Ms:0.0}"
                    : "-";
                TxtStatHitches.Text = _currentStats.RetainedRows > 0
                    ? $"{_currentStats.HitchCountOver100Ms} ({_currentStats.HitchesPerMinute:0.0}/min)"
                    : "-";
                TxtStatRows.Text = $"{_currentStats.RetainedRows} / {_currentStats.TotalRows}";
                TxtStatDuration.Text = $"{_currentStats.DurationSeconds:0.0} s";
                TxtStatWorst.Text = _currentStats.RetainedRows > 0 ? $"{_currentStats.WorstMs:0.0} ms" : "-";
                TxtStatDraws.Text = _currentStats.RetainedRows > 0 ? $"{_currentStats.MeanDrawsPerFrame:0}" : "-";
                RefreshSanitizedPreview();
            }
            catch (Exception ex)
            {
                ClearFrameStatsUi();
                TxtFooterMessage.Text = "CSV rejected: " + ex.Message;
                TxtFooterMessage.Foreground = (Brush)FindResource("StatusWarnTextBrush");
            }
        }

        private void ClearFrameStatsUi()
        {
            _currentStats = null;
            if (TxtStatMeanFps == null) return;
            TxtStatMeanFps.Text = "-";
            TxtStatOnePercentLow.Text = "-";
            TxtStatPercentiles.Text = "-";
            TxtStatHitches.Text = "-";
            TxtStatRows.Text = "-";
            TxtStatDuration.Text = "-";
            TxtStatWorst.Text = "-";
            TxtStatDraws.Text = "-";
        }

        private void ChkIncludeLogExcerpt_Changed(object sender, RoutedEventArgs e)
        {
            if (!_isInitialized || _isLoadingUi) return;
            RefreshSanitizedPreview();
        }

        private void RefreshSanitizedPreview()
        {
            if (TxtSanitizedPreview == null) return;
            bool includeExcerpt = ChkIncludeLogExcerpt != null && ChkIncludeLogExcerpt.IsChecked == true;
            TxtSanitizedPreview.Text = DiagnosticsService.BuildSanitizedReport(_hardware, _runtime, _settings, _currentStats, includeExcerpt);
        }

        private void BtnRefreshReportPreview_Click(object sender, RoutedEventArgs e)
        {
            RefreshSanitizedPreview();
        }

        private void BtnExportReport_Click(object sender, RoutedEventArgs e)
        {
            bool includeExcerpt = ChkIncludeLogExcerpt != null && ChkIncludeLogExcerpt.IsChecked == true;
            string report = DiagnosticsService.BuildSanitizedReport(_hardware, _runtime, _settings, _currentStats, includeExcerpt);
            TxtSanitizedPreview.Text = report;

            if (includeExcerpt)
            {
                var confirm = MessageBox.Show(
                    "You enabled the optional sanitized raw log excerpt.\n\n" +
                    "Confirm you have reviewed the preview and verified no sensitive application or system details remain before exporting.",
                    "Confirm Log Excerpt Review",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning,
                    MessageBoxResult.No);
                if (confirm != MessageBoxResult.Yes)
                    return;
            }

            string reportsDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "reports");
            var dlg = new SaveFileDialog
            {
                Title = "Export Sanitized Diagnostics Report",
                Filter = "JSON diagnostics (*.json)|*.json|Text report (*.txt)|*.txt",
                FileName = $"c0zy_xen_diagnostics_{DateTime.UtcNow:yyyyMMdd_HHmmss}.json",
                InitialDirectory = Directory.Exists(reportsDir) ? reportsDir : Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
            };

            if (dlg.ShowDialog() == true)
            {
                File.WriteAllText(dlg.FileName, report, new UTF8Encoding(false));
                TxtFooterMessage.Text = "Sanitized diagnostics report exported.";
                TxtFooterMessage.Foreground = (Brush)FindResource("StatusOkTextBrush");
            }
        }

        // ==================== HELPERS ====================

        private static void SelectComboByTag(ComboBox combo, string tag)
        {
            if (combo == null) return;
            foreach (var obj in combo.Items)
            {
                var item = obj as ComboBoxItem;
                if (item != null && string.Equals(item.Tag as string ?? string.Empty, tag ?? string.Empty, StringComparison.OrdinalIgnoreCase))
                {
                    combo.SelectedItem = item;
                    return;
                }
            }
            if (combo.Items.Count > 0) combo.SelectedIndex = 0;
        }

        private static string GetSelectedTag(ComboBox combo, string fallback)
        {
            var item = combo?.SelectedItem as ComboBoxItem;
            return item?.Tag as string ?? fallback;
        }

        private void SetResolutionControls(string resolution)
        {
            if (string.IsNullOrWhiteSpace(resolution))
            {
                SelectComboByTag(CmbResolutionPreset, string.Empty);
                TxtCustomResolution.Text = string.Empty;
                TxtCustomResolution.Visibility = Visibility.Collapsed;
                return;
            }

            foreach (var obj in CmbResolutionPreset.Items)
            {
                var item = obj as ComboBoxItem;
                string tag = item?.Tag as string ?? string.Empty;
                if (!string.IsNullOrEmpty(tag) && tag != "custom" &&
                    string.Equals(tag, resolution.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    CmbResolutionPreset.SelectedItem = item;
                    TxtCustomResolution.Visibility = Visibility.Collapsed;
                    return;
                }
            }

            SelectComboByTag(CmbResolutionPreset, "custom");
            TxtCustomResolution.Text = resolution.Trim();
            TxtCustomResolution.Visibility = Visibility.Visible;
        }
    }
}