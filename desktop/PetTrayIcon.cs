using WinForms = System.Windows.Forms;

namespace DshPetMate.Desktop;

/// <summary>
/// Tray presence: a quick menu (chat, settings, show/hide, reload, quit), a
/// single left click that toggles the pet, and a tooltip that mirrors the
/// latest status. The icon can come from a user-chosen .ico file so a local
/// preference survives reinstalls.
/// </summary>
public sealed class PetTrayIcon : IDisposable
{
    private const int MaxTooltipLength = 63;
    private readonly MainWindow window;
    private readonly WinForms.NotifyIcon icon;
    private readonly WinForms.ToolStripMenuItem nameItem;
    private System.Drawing.Icon? customIcon;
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

        customIcon = LoadIcon(window.TrayIconPath);
        icon = new WinForms.NotifyIcon
        {
            Icon = customIcon ?? System.Drawing.SystemIcons.Application,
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

    /// <summary>Switch the tray image; falls back to the system icon if unusable.</summary>
    public void SetIcon(string path)
    {
        var next = LoadIcon(path);
        if (next is null && path.Length > 0)
        {
            // A bad custom file must not leave the tray without an icon.
            next = LoadIcon(window.TrayIconPath);
        }
        icon.Icon = next ?? System.Drawing.SystemIcons.Application;
        if (!ReferenceEquals(next, customIcon))
        {
            var old = customIcon;
            customIcon = next;
            if (old is not null && !ReferenceEquals(old, System.Drawing.SystemIcons.Application)) old.Dispose();
        }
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
        customIcon?.Dispose();
        customIcon = null;
    }

    private static System.Drawing.Icon? LoadIcon(string path)
    {
        try
        {
            return !string.IsNullOrWhiteSpace(path) && System.IO.File.Exists(path)
                ? new System.Drawing.Icon(path)
                : null;
        }
        catch
        {
            return null;
        }
    }

    private static string Trim(string value)
    {
        var text = value.Trim();
        return text.Length > MaxTooltipLength ? text[..MaxTooltipLength] : text;
    }
}
