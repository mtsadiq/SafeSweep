using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SafeSweep.App.Services;
using SafeSweep.App.ViewModels;
using SafeSweep.Core.Models;

namespace SafeSweep.App
{
    public partial class MainWindow : Window
    {
        private readonly MainViewModel _vm;
        private CancellationTokenSource? _scanCts;

        public MainWindow()
        {
            InitializeComponent();
            _vm = new MainViewModel();
            DataContext = _vm;

            SourceInitialized += (_, _) => ThemeManager.ApplyWindowTitleBar(this);
            ThemeManager.ThemeChanged += OnThemeChanged;
            Closed += (_, _) => ThemeManager.ThemeChanged -= OnThemeChanged;

            UpdateThemeButtons();
            UpdateScanButtonState(false);
        }

        private void OnThemeChanged(object? sender, EventArgs e)
        {
            UpdateThemeButtons();
        }

        private void UpdateThemeButtons()
        {
            themeLight.Tag = ThemeManager.Current == ThemeMode.Light ? "Active" : null;
            themeDark.Tag = ThemeManager.Current == ThemeMode.Dark ? "Active" : null;
            themeSystem.Tag = ThemeManager.Current == ThemeMode.System ? "Active" : null;
        }

        private void UpdateScanButtonState(bool scanning)
        {
            scanBtnText.Text = scanning ? "Cancel" : (_vm.Items.Count > 0 ? "Rescan" : "Scan");
        }

        private void Exit_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private async void Scan_Click(object sender, RoutedEventArgs e)
        {
            await RunScanAsync();
        }

        private async void ScanOrCancel_Click(object sender, RoutedEventArgs e)
        {
            if (_scanCts != null)
            {
                _scanCts.Cancel();
                return;
            }
            await RunScanAsync();
        }

        private void CancelScan_Click(object sender, RoutedEventArgs e)
        {
            _scanCts?.Cancel();
        }

        private async void Clean_Click(object sender, RoutedEventArgs e)
        {
            var selected = _vm.GetSelected();
            if (selected.Count == 0)
                return;

            var confirm = new CleanConfirmDialog(selected)
            {
                Owner = this
            };
            if (confirm.ShowDialog() != true)
                return;

            await RunCleanAsync(selected);
        }

        private void RelaunchAdmin_Click(object sender, RoutedEventArgs e)
        {
            ElevationHelper.RelaunchElevated();
            Close();
        }

        private void ElevateRow_Click(object sender, RoutedEventArgs e)
        {
            ElevationHelper.RelaunchElevated();
            Close();
        }

        private async void CloseApp_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.DataContext is not ItemViewModel item)
                return;

            var dialog = new RunningAppDialog(item.RunningProcesses)
            {
                Owner = this
            };
            if (dialog.ShowDialog() == true)
            {
                item.MarkClosed();
                await _vm.RefreshItemAsync(item);
            }
        }

        private void SafeTier_Click(object sender, RoutedEventArgs e) => _vm.SetActiveTier(CleanupTier.Safe);
        private void ModerateTier_Click(object sender, RoutedEventArgs e) => _vm.SetActiveTier(CleanupTier.Moderate);
        private void RiskTier_Click(object sender, RoutedEventArgs e) => _vm.SetActiveTier(CleanupTier.Risk);

        private void SizeSort_Click(object sender, RoutedEventArgs e) => _vm.ToggleSizeSort();

        private void ClearSearch_Click(object sender, RoutedEventArgs e) => _vm.ClearSearch();

        private void ShowEmptyQuick_Click(object sender, RoutedEventArgs e) => _vm.ShowEmptyItems = true;

        private void SafetyGuide_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show(this,
                "SafeSweep only cleans locations defined in its catalog.\n\n" +
                "Safe items are selected by default and can be cleaned with one confirmation.\n" +
                "Moderate items may be slower to rebuild or re-download.\n" +
                "Risk items require typing CLEAN before confirmation.\n\n" +
                "All deletions are validated against allowed roots, and protected system locations are never removed.",
                "Safety Guide", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void About_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show(this,
                "SafeSweep\n" +
                "Guided, catalog-driven disk cleanup for Windows.\n\n" +
                $"Version: {_vm.VersionText}\n" +
                "Catalog-driven: locations come from embedded rules.",
                "About SafeSweep", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private async void CheckUpdates_Click(object sender, RoutedEventArgs e)
        {
            updateLink.IsEnabled = false;
            var old = updateLink.Content;
            updateLink.Content = "Checking…";
            try
            {
                var update = await UpdateService.CheckForUpdateAsync();
                if (update == null)
                {
                    ShowBanner($"You are running the latest version ({_vm.VersionText}).", isSuccess: false, showLog: false);
                    return;
                }

                var msg = $"A new version is available.\n\nCurrent: v{update.CurrentVersion}\nLatest:  v{update.LatestVersion}\n\n" +
                          (string.IsNullOrEmpty(update.DownloadUrl)
                              ? "No downloadable asset was found. Open the release page instead?"
                              : "Download and install the update now? SafeSweep will restart.");
                var result = MessageBox.Show(this, msg, "Update available",
                    MessageBoxButton.YesNo, MessageBoxImage.Information);
                if (result != MessageBoxResult.Yes)
                    return;

                if (string.IsNullOrEmpty(update.DownloadUrl))
                {
                    Process.Start(new ProcessStartInfo(update.ReleaseUrl) { UseShellExecute = true });
                    return;
                }

                updateLink.Content = "Downloading…";
                var newExe = await UpdateService.DownloadUpdateAsync(update);
                UpdateService.LaunchUpdaterAndExit(newExe);
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Update check failed:\n{ex.Message}", "SafeSweep",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            finally
            {
                updateLink.Content = old;
                updateLink.IsEnabled = true;
            }
        }

        private void ThemeLight_Click(object sender, RoutedEventArgs e)
        {
            ThemeManager.Apply(ThemeMode.Light);
            ThemeManager.Save(ThemeMode.Light);
        }

        private void ThemeDark_Click(object sender, RoutedEventArgs e)
        {
            ThemeManager.Apply(ThemeMode.Dark);
            ThemeManager.Save(ThemeMode.Dark);
        }

        private void ThemeSystem_Click(object sender, RoutedEventArgs e)
        {
            ThemeManager.Apply(ThemeMode.System);
            ThemeManager.Save(ThemeMode.System);
        }

        private void ViewLogButton_Click(object sender, RoutedEventArgs e) => OpenLogFile();

        private void ViewLogMenu_Click(object sender, RoutedEventArgs e) => OpenLogFile();

        private void OpenLogFile()
        {
            var path = _vm.LogPath;
            try
            {
                if (!System.IO.File.Exists(path))
                {
                    ShowBanner("No activity log yet. Clean at least one item to generate a log.", isSuccess: false, showLog: false);
                    return;
                }

                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"Could not open log:\n{ex.Message}", "SafeSweep",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ShowBanner(string message, bool isSuccess, bool showLog)
        {
            feedbackText.Text = message;
            bannerLogBtn.Visibility = showLog ? Visibility.Visible : Visibility.Collapsed;
            feedbackBanner.SetResourceReference(Border.BackgroundProperty, isSuccess ? "SafeBg" : "SelectedBg");
            feedbackBanner.SetResourceReference(Border.BorderBrushProperty, isSuccess ? "SafeBorder" : "ChipSelectedBorder");
            feedbackBanner.Visibility = Visibility.Visible;
        }

        private void DismissBanner_Click(object sender, RoutedEventArgs e)
        {
            feedbackBanner.Visibility = Visibility.Collapsed;
        }

        private async Task RunScanAsync()
        {
            if (_scanCts != null)
                return;

            _scanCts = new CancellationTokenSource();
            SetBusy(true, isScan: true);
            try
            {
                await _vm.ScanAsync(_scanCts.Token);
            }
            catch (OperationCanceledException)
            {
                _vm.StatusText = "Scan cancelled";
                _vm.ProgressValue = 0;
            }
            catch (Exception ex)
            {
                _vm.StatusText = "Scan failed";
                MessageBox.Show(this, $"Scan failed:\n{ex.Message}", "SafeSweep",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _scanCts.Dispose();
                _scanCts = null;
                SetBusy(false, isScan: false);
            }
        }

        private async Task RunCleanAsync(System.Collections.Generic.IReadOnlyList<ItemViewModel> selected)
        {
            if (_scanCts != null)
                return;

            _scanCts = new CancellationTokenSource();
            SetBusy(true, isScan: false);
            try
            {
                var summary = await _vm.CleanAsync(selected, _scanCts.Token);
                var freedText = ItemViewModel.FormatSize(summary.FreedBytes);
                if (summary.Errors.Count == 0)
                {
                    ShowBanner(
                        $"Reclaimed {freedText} across {summary.Cleaned} item{(summary.Cleaned == 1 ? "" : "s")}" +
                        (summary.Skipped > 0 ? $" ({summary.Skipped} skipped)" : "") + ".",
                        isSuccess: true,
                        showLog: true);
                }
                else
                {
                    var errors = string.Join("\n", summary.Errors.Take(8));
                    if (summary.Errors.Count > 8)
                        errors += $"\n... and {summary.Errors.Count - 8} more";

                    ShowBanner($"Reclaimed {freedText} ({summary.Cleaned} cleaned, {summary.Errors.Count} warning(s)).",
                        isSuccess: true, showLog: true);

                    MessageBox.Show(this,
                        $"Freed: {freedText}\nCleaned: {summary.Cleaned}\nSkipped: {summary.Skipped}\n\nErrors:\n{errors}",
                        "Cleanup completed with warnings",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }
            }
            catch (OperationCanceledException)
            {
                _vm.StatusText = "Cleanup cancelled";
                _vm.ProgressValue = 0;
            }
            catch (Exception ex)
            {
                _vm.StatusText = "Cleanup failed";
                MessageBox.Show(this, $"Cleanup failed:\n{ex.Message}", "SafeSweep",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _scanCts.Dispose();
                _scanCts = null;
                SetBusy(false, isScan: false);
            }
        }

        private void SetBusy(bool busy, bool isScan)
        {
            UpdateScanButtonState(busy && isScan);
            scanBtn.IsEnabled = !busy || isScan;
        }
    }
}
