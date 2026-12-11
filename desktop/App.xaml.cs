using System.Windows;

namespace DshPetMate.Desktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var window = new MainWindow();
        MainWindow = window;
        window.Show();
        ProtocolReader.Start(window);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        ProtocolReader.Closed();
        base.OnExit(e);
    }
}
