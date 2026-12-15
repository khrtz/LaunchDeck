using System.Threading;
using System.Windows;

namespace LaunchDeck;

public partial class App : Application
{
    private Mutex? instance;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        instance = new Mutex(false, @"Local\LaunchDeck-Installer", out var firstInstance);
        if (!firstInstance)
        {
            MessageBox.Show("LaunchDeck はすでに開いています。", "LaunchDeck", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
            return;
        }
        MainWindow = new MainWindow();
        MainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        instance?.Dispose();
        base.OnExit(e);
    }
}
