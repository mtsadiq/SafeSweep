using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using SafeSweep.App.Services;
using SafeSweep.App.ViewModels;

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

            ConfigureGrid(safeGrid);
            ConfigureGrid(moderateGrid);
            ConfigureGrid(riskGrid);
        }

        private void ConfigureGrid(DataGrid grid)
        {
            grid.Columns.Clear();

            var check = new DataGridTemplateColumn
            {
                Width = new DataGridLength(40),
                CellTemplate = (DataTemplate)FindResource("CheckTemplate")
            };

            var name = new DataGridTextColumn
            {
                Header = "Name",
                Width = new DataGridLength(1.3, DataGridLengthUnitType.Star),
                Binding = new System.Windows.Data.Binding("Name"),
                ElementStyle = (Style)FindResource("CellName"),
                IsReadOnly = true
            };

            var category = new DataGridTemplateColumn
            {
                Header = "Category",
                Width = new DataGridLength(118),
                CellTemplate = (DataTemplate)FindResource("CategoryTemplate")
            };

            var location = new DataGridTemplateColumn
            {
                Header = "Location",
                Width = new DataGridLength(1.7, DataGridLengthUnitType.Star),
                CellTemplate = (DataTemplate)FindResource("PathCellTemplate")
            };

            var size = new DataGridTextColumn
            {
                Header = "Size",
                Width = new DataGridLength(84),
                Binding = new System.Windows.Data.Binding("SizeText"),
                ElementStyle = (Style)FindResource("CellSize"),
                IsReadOnly = true
            };

            var regenerates = new DataGridTextColumn
            {
                Header = "Regenerates",
                Width = new DataGridLength(96),
                Binding = new System.Windows.Data.Binding("RegeneratesText"),
                ElementStyle = (Style)FindResource("CellMuted"),
                IsReadOnly = true
            };

            var why = new DataGridTemplateColumn
            {
                Header = "Why it's safe",
                Width = new DataGridLength(1.3, DataGridLengthUnitType.Star),
                CellTemplate = (DataTemplate)FindResource("WhyCellTemplate")
            };

            var status = new DataGridTemplateColumn
            {
                Header = "Status",
                Width = new DataGridLength(130),
                CellTemplate = (DataTemplate)FindResource("StatusTemplate")
            };

            grid.Columns.Add(check);
            grid.Columns.Add(name);
            grid.Columns.Add(category);
            grid.Columns.Add(location);
            grid.Columns.Add(size);
            grid.Columns.Add(regenerates);
            grid.Columns.Add(why);
            grid.Columns.Add(status);
        }

        private void Exit_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private async void Scan_Click(object sender, RoutedEventArgs e)
        {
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
            {
                MessageBox.Show(this, "Select one or more Ready items to clean.", "SafeSweep",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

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
            var old = updateLink.Text;
            updateLink.Text = "Checking...";
            try
            {
                var update = await UpdateService.CheckForUpdateAsync();
                if (update == null)
                {
                    MessageBox.Show(this, $"You are up to date ({_vm.VersionText}).", "SafeSweep",
                        MessageBoxButton.OK, MessageBoxImage.Information);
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

                updateLink.Text = "Downloading...";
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
                updateLink.Text = old;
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

        private async void CleanupGrid_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            var row = FindAncestor<DataGridRow>((DependencyObject)e.OriginalSource);
            if (row?.Item is not ItemViewModel item)
                return;
            if (item.StatusKey != "running")
                return;

            e.Handled = true;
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

        private void ViewLog_Click(object sender, MouseButtonEventArgs e)
        {
            var path = _vm.LogPath;
            try
            {
                if (!System.IO.File.Exists(path))
                {
                    MessageBox.Show(this, "No log file yet. Run a scan or clean first.", "SafeSweep",
                        MessageBoxButton.OK, MessageBoxImage.Information);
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

        private async Task RunScanAsync()
        {
            if (_scanCts != null)
                return;

            _scanCts = new CancellationTokenSource();
            SetBusy(true);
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
                SetBusy(false);
            }
        }

        private async Task RunCleanAsync(System.Collections.Generic.IReadOnlyList<ItemViewModel> selected)
        {
            if (_scanCts != null)
                return;

            _scanCts = new CancellationTokenSource();
            SetBusy(true);
            try
            {
                var summary = await _vm.CleanAsync(selected, _scanCts.Token);
                var message = $"Freed: {ItemViewModel.FormatSize(summary.FreedBytes)}\n" +
                              $"Cleaned: {summary.Cleaned}\n" +
                              $"Skipped: {summary.Skipped}";
                if (summary.Errors.Count > 0)
                {
                    var errors = string.Join("\n", summary.Errors.Take(8));
                    if (summary.Errors.Count > 8)
                        errors += $"\n... and {summary.Errors.Count - 8} more";
                    message += "\n\nErrors:\n" + errors;
                }

                MessageBox.Show(this, message, "Cleanup complete",
                    MessageBoxButton.OK,
                    summary.Errors.Count > 0 ? MessageBoxImage.Warning : MessageBoxImage.Information);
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
                SetBusy(false);
            }
        }

        private void SetBusy(bool busy)
        {
            scanBtn.IsEnabled = !busy;
            cleanBtn.IsEnabled = !busy;
            refreshBtn.IsEnabled = !busy;
        }

        private static T? FindAncestor<T>(DependencyObject? current) where T : DependencyObject
        {
            while (current != null)
            {
                if (current is T match)
                    return match;
                current = VisualTreeHelper.GetParent(current);
            }

            return null;
        }
    }
}
