using System.Windows;
using SafeSweep.App.Services;

namespace SafeSweep.App;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        ThemeManager.Load();
        ThemeManager.WatchSystem();
        base.OnStartup(e);
    }
}
