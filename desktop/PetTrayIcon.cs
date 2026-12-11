using WinForms = System.Windows.Forms;

namespace DshPetMate.Desktop;

/// <summary>
/// Tray presence: a quick menu (chat, settings, show/hide, reload, quit), a
/// single left click that toggles the pet, and a tooltip that mirrors the
/// latest status so the pet can stay hidden while work continues.
/// </summary>
public sealed class PetTrayIcon : IDisposable
{
    private const int MaxTooltipLength = 63;
    private readonly MainWindow window;
    private readonly WinForms.NotifyIcon icon;
    private readonly WinForms.ToolStripMenuItem nameItem;
    private string petName;

    public PetTrayIcon(MainWindow window)
    {
        this.window = window;
        petName = window.PetName;

        var menu = new WinForms.ContextMenuStrip();
        nameItem = new WinForms.ToolStripMenuItem { Text = petName, Enabled = false };
        menu.Items.Add(nameItem);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("打开聊天", null, (_, _) => window.OpenChatFromTray());
        menu.Items.Add("设置…", null, (_, _) => window.OpenSettingsFromTray());
        menu.Items.Add("显示/隐藏", null, (_, _) => Toggle());
        menu.Items.Add("重新加载角色", null, (_, _) => window.ReloadCharacterFromTray());
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add("退出", null, (_, _) => System.Windows.Application.Current.Shutdown());

        icon = new WinForms.NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            Text = Trim(petName),
            Visible = true,
            ContextMenuStrip = menu,
        };
        icon.MouseClick += (_, e) =>
        {
            if (e.Button == WinForms.MouseButtons.Left) Toggle();
        };
    }

    public void SetName(string name)
    {
        petName = name;
        nameItem.Text = name;
        icon.Text = Trim($"{name} · {window.StatusSummary}");
    }

    public void SetStatus(string status)
    {
        icon.Text = Trim($"{petName} · {status}");
    }

    public void Toggle()
    {
        if (window.IsVisible) window.HidePet();
        else window.ShowPet();
    }

    public void Dispose()
    {
        icon.Visible = false;
        icon.Dispose();
    }

    private static string Trim(string value)
    {
        var text = value.Trim();
        return text.Length > MaxTooltipLength ? text[..MaxTooltipLength] : text;
    }
}
