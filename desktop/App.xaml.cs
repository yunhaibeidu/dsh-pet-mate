using System.Windows;

namespace DshPetMate.Desktop;

public partial class App : System.Windows.Application
{
    private PetTrayIcon? tray;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var window = new MainWindow();
        MainWindow = window;
        window.Show();
        tray = new PetTrayIcon(window);
        window.AttachTray(tray);
        ProtocolReader.Start(window);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        tray?.Dispose();
        ProtocolReader.Closed();
        base.OnExit(e);
    }
}
