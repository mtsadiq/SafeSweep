using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using SafeSweep.App.Services;
using SafeSweep.Core.Services;

namespace SafeSweep.App;

public partial class RunningAppDialog : Window
{
    private readonly IReadOnlyList<string> _processes;
    private readonly string _displayName;

    public RunningAppDialog(IReadOnlyList<string> runningProcesses)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => ThemeManager.ApplyWindowTitleBar(this);

        _processes = runningProcesses;
        _displayName = string.Join(", ", runningProcesses);
        var app = runningProcesses.Count == 1 ? runningProcesses[0] : _displayName;

        titleText.Text = $"{app} is running";
        subText.Text = $"SafeSweep can't clean this cache while {app} is open.";
        bodyText.Text = $"Close {app} yourself, or let SafeSweep force-close it now. " +
                        "We'll verify it has closed before enabling cleanup.";
        noteText.Text = $"Force closing may discard unsaved tabs or forms in {app}. " +
                        "Forcing is safe for this cache but does not respect open work.";
        forceBtn.Content = "Force close";
    }

    private bool AnyStillRunning() => ProcessChecker.Running(_processes).Count > 0;

    private async void Force_Click(object sender, RoutedEventArgs e)
    {
        forceBtn.IsEnabled = false;
        checkBtn.IsEnabled = false;
        cancelBtn.IsEnabled = false;
        forceBtn.Content = "Closing…";

        var stillRunning = await Task.Run(() =>
        {
            foreach (var process in _processes)
                ProcessChecker.ForceClose(process);
            return AnyStillRunning();
        });

        if (stillRunning)
        {
            ShowError("Still running. Close it manually and try again.");
            return;
        }

        DialogResult = true;
    }

    private async void Check_Click(object sender, RoutedEventArgs e)
    {
        forceBtn.IsEnabled = false;
        checkBtn.IsEnabled = false;
        cancelBtn.IsEnabled = false;
        checkBtn.Content = "Checking…";

        var stillRunning = await Task.Run(AnyStillRunning);
        if (stillRunning)
        {
            ShowError("Still running. Close it manually, then check again.");
            return;
        }

        DialogResult = true;
    }

    private void ShowError(string message)
    {
        errorText.Text = message;
        errorText.Visibility = Visibility.Visible;
        forceBtn.IsEnabled = true;
        checkBtn.IsEnabled = true;
        cancelBtn.IsEnabled = true;
        forceBtn.Content = "Force close";
        checkBtn.Content = "I closed it — check again";
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
