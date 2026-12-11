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
        // Test hook: start with the pet hidden so the hidden-notification path
        // can be exercised without a tray click. Inert unless set.
        if (Environment.GetEnvironmentVariable("DSH_PETMATE_START_HIDDEN") != "1") window.Show();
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
