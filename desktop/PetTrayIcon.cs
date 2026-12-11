using System.Drawing;
using WinForms = System.Windows.Forms;

namespace DshPetMate.Desktop;

/// <summary>
/// Minimal tray icon: double-click toggles the pet, the menu can hide or quit.
/// </summary>
public sealed class PetTrayIcon : IDisposable
{
    private readonly MainWindow window;
    private readonly WinForms.NotifyIcon icon;

    public PetTrayIcon(MainWindow window)
    {
        this.window = window;

        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add("显示/隐藏", null, (_, _) => Toggle());
        menu.Items.Add("退出", null, (_, _) => System.Windows.Application.Current.Shutdown());

        icon = new WinForms.NotifyIcon
        {
            Icon = SystemIcons.Application,
            Text = "dsh-pet-mate",
            Visible = true,
            ContextMenuStrip = menu,
        };
        icon.DoubleClick += (_, _) => Toggle();
    }

    public void Toggle()
    {
        if (window.IsVisible)
        {
            window.Hide();
            return;
        }
        window.Show();
        window.Activate();
    }

    public void Dispose()
    {
        icon.Visible = false;
        icon.Dispose();
    }
}
