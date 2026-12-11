using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using MediaColor = System.Windows.Media.Color;

namespace DshPetMate.Desktop;

public partial class MainWindow : Window
{
    private const double MinCharacterSize = 80;
    private const double MaxCharacterSize = 360;
    private const string DefaultPetName = "dsh-pet-mate";
    private const int MaxPetNameLength = 32;
    private readonly AnimatedCharacter character;
    private double characterSize = 120;
    private double backgroundOpacity;
    private string backgroundColorHex = "#1F2937";
    private string? characterDirectory;
    private string petName = DefaultPetName;
    private bool showTitle = true;
    private bool showStatus = true;
    private bool notificationSound;
    private bool autoShowOnApproval = true;
    private PetTrayIcon? tray;
    private string lastStatusText = "就绪";
    private string lastState = "idle";
    private SettingsWindow? settingsWindow;
    private long? pendingApprovalId;
    private long nextChatRequestId;
    private long activeChatRequestId;
    private long nextChatContextRequestId;
    private long activeChatContextRequestId;
    private long nextSessionsRequestId;
    private long activeSessionsRequestId;

    public MainWindow()
    {
        InitializeComponent();
        character = new AnimatedCharacter(CharacterImage, Placeholder);
        LoadSettings();
        character.SetRoot(characterDirectory);
        ApplyCharacterSize();
        ApplyBackground();
        Closed += (_, _) => character.Dispose();
    }

    public double CharacterSize => characterSize;
    public double BackgroundOpacity => backgroundOpacity;
    public string BackgroundColorHex => backgroundColorHex;
    public string CharacterDirectory => string.IsNullOrWhiteSpace(characterDirectory)
        ? DefaultCharacterDirectory
        : characterDirectory;
    public bool ShowTitle => showTitle;
    public bool ShowStatus => showStatus;
    public string PetName => petName;
    public bool NotificationSound => notificationSound;
    public bool AutoShowOnApproval => autoShowOnApproval;
    public string StatusSummary => lastStatusText;

    private static string DefaultCharacterDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "dsh-pet-mate",
        "character");

    private static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "dsh-pet-mate",
        "settings.json");

    private void LoadSettings()
    {
        try
        {
            if (!File.Exists(SettingsPath)) return;
            using var document = JsonDocument.Parse(File.ReadAllText(SettingsPath));
            var root = document.RootElement;
            characterSize = ReadDouble(root, "characterSize", 120, MinCharacterSize, MaxCharacterSize);
            backgroundOpacity = ReadDouble(root, "backgroundOpacity", 0, 0, 1);
            backgroundColorHex = ReadString(root, "backgroundColor") ?? backgroundColorHex;
            characterDirectory = ReadString(root, "characterDirectory");
            petName = NormalizePetName(ReadString(root, "petName"));
            showTitle = ReadBool(root, "showTitle", true);
            showStatus = ReadBool(root, "showStatus", true);
            notificationSound = ReadBool(root, "notificationSound", false);
            autoShowOnApproval = ReadBool(root, "autoShowOnApproval", true);
        }
        catch
        {
            // A malformed local setting falls back to defaults.
        }
    }

    private static double ReadDouble(JsonElement root, string name, double fallback, double min, double max)
    {
        return root.TryGetProperty(name, out var element) && element.TryGetDouble(out var value)
            ? Math.Clamp(value, min, max)
            : fallback;
    }

    private static string? ReadString(JsonElement root, string name)
    {
        return root.TryGetProperty(name, out var element) && element.ValueKind == JsonValueKind.String
            ? element.GetString()
            : null;
    }

    private static bool ReadBool(JsonElement root, string name, bool fallback)
    {
        return root.TryGetProperty(name, out var element)
            && element.ValueKind is JsonValueKind.True or JsonValueKind.False
            ? element.GetBoolean()
            : fallback;
    }

    private void SaveSettings()
    {
        try
        {
            var directory = Path.GetDirectoryName(SettingsPath);
            if (directory is not null) Directory.CreateDirectory(directory);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(new
            {
                characterSize,
                backgroundOpacity,
                backgroundColor = backgroundColorHex,
                characterDirectory = characterDirectory ?? string.Empty,
                petName,
                showTitle,
                showStatus,
                notificationSound,
                autoShowOnApproval,
            }));
        }
        catch
        {
            // Settings are best effort; never take the pet down.
        }
    }

    private void ApplyCharacterSize()
    {
        CharacterHost.Width = characterSize;
        CharacterHost.Height = characterSize;
        Width = Math.Max(240, characterSize + 32);
    }

    private void ApplyBackground()
    {
        var color = ParseColor(backgroundColorHex);
        var alpha = (byte)Math.Round(Math.Clamp(backgroundOpacity, 0, 1) * 255);
        DragSurface.Background = new SolidColorBrush(MediaColor.FromArgb(alpha, color.R, color.G, color.B));
        TitleText.Text = petName;
        TitleText.Visibility = showTitle ? Visibility.Visible : Visibility.Collapsed;
        StatusBorder.Visibility = showStatus ? Visibility.Visible : Visibility.Collapsed;
    }

    private static MediaColor ParseColor(string value)
    {
        try
        {
            return (MediaColor)System.Windows.Media.ColorConverter.ConvertFromString(value);
        }
        catch
        {
            return MediaColor.FromRgb(31, 41, 55);
        }
    }

    public void SetCharacterSize(double value)
    {
        var next = Math.Clamp(value, MinCharacterSize, MaxCharacterSize);
        if (Math.Abs(next - characterSize) < 0.5) return;
        characterSize = next;
        ApplyCharacterSize();
        SaveSettings();
    }

    public void SetBackground(double opacity, string color)
    {
        backgroundOpacity = Math.Clamp(opacity, 0, 1);
        backgroundColorHex = color;
        ApplyBackground();
        SaveSettings();
    }

    public void SetChromeVisibility(bool title, bool status)
    {
        showTitle = title;
        showStatus = status;
        ApplyBackground();
        SaveSettings();
    }

    /// <summary>Rename the pet; an empty name falls back to the default.</summary>
    public void SetPetName(string? name)
    {
        var next = NormalizePetName(name);
        if (string.Equals(next, petName, StringComparison.Ordinal)) return;
        petName = next;
        TitleText.Text = petName;
        SaveSettings();
        tray?.SetName(petName);
    }

    public void SetNotificationSound(bool enabled)
    {
        if (enabled == notificationSound) return;
        notificationSound = enabled;
        SaveSettings();
    }

    public void SetAutoShowOnApproval(bool enabled)
    {
        if (enabled == autoShowOnApproval) return;
        autoShowOnApproval = enabled;
        SaveSettings();
    }

    public void AttachTray(PetTrayIcon trayIcon)
    {
        tray = trayIcon;
        tray.SetStatus(lastStatusText);
    }

    private static string NormalizePetName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name)) return DefaultPetName;
        var builder = new System.Text.StringBuilder(name.Length);
        foreach (var character in name.Trim())
        {
            if (!char.IsControl(character)) builder.Append(character);
        }
        var text = System.Text.RegularExpressions.Regex.Replace(builder.ToString(), "\\s+", " ");
        if (text.Length == 0) return DefaultPetName;
        return text.Length > MaxPetNameLength ? text[..MaxPetNameLength] : text;
    }

    public void SetCharacterDirectory(string path)
    {
        if (!Directory.Exists(path)) return;
        characterDirectory = path;
        SaveSettings();
        character.SetRoot(path);
        SetStatusLine("角色已切换");
    }

    public void ResetCharacterDirectory()
    {
        characterDirectory = null;
        SaveSettings();
        character.SetRoot(null);
        SetStatusLine("使用默认角色目录");
    }

    private void SetStatusLine(string text)
    {
        lastStatusText = text;
        StatusText.Text = text;
        tray?.SetStatus(text);
    }

    private void Window_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (ApprovalPanel.Visibility == Visibility.Visible) return;
        var next = Math.Clamp(
            characterSize + (e.Delta > 0 ? 24 : -24),
            MinCharacterSize,
            MaxCharacterSize);
        if (Math.Abs(next - characterSize) < 0.5) return;
        characterSize = next;
        ApplyCharacterSize();
        SaveSettings();
        e.Handled = true;
    }

    private void Settings_Click(object sender, RoutedEventArgs e) => OpenSettings();

    private void OpenSettings()
    {
        if (settingsWindow is { IsVisible: true })
        {
            settingsWindow.Activate();
            return;
        }
        settingsWindow = new SettingsWindow(this);
        settingsWindow.Closed += (_, _) => settingsWindow = null;
        settingsWindow.Show();
    }

    private void ReloadCharacter_Click(object sender, RoutedEventArgs e) => ReloadCharacter();

    private void ReloadCharacter()
    {
        character.Reload();
        lastStatusText = "角色已重新加载";
        StatusText.Text = lastStatusText;
        tray?.SetStatus(lastStatusText);
    }

    /// <summary>Tray entry points reveal the pet first so the action is visible.</summary>
    public void ShowPet()
    {
        ToastWindow.CloseCurrent();
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
    }

    /// <summary>
    /// Hide the pet into the tray and replace it with a small status bubble, so
    /// a hidden pet still reports what the agent is doing.
    /// </summary>
    public void HidePet()
    {
        Hide();
        UpdateHiddenStatus(lastState, null);
    }

    public void OpenChatFromTray()
    {
        ShowPet();
        OpenChat();
    }

    public void OpenSettingsFromTray()
    {
        ShowPet();
        OpenSettings();
    }

    public void ReloadCharacterFromTray()
    {
        ShowPet();
        ReloadCharacter();
    }

    public void SetState(string state, string? text, string? notificationEvent = null)
    {
        lastState = state;
        lastStatusText = string.IsNullOrWhiteSpace(text) ? state : text;
        StatusText.Text = lastStatusText;
        StatusText.Foreground = state switch
        {
            "waiting" => System.Windows.Media.Brushes.Khaki,
            "error" => System.Windows.Media.Brushes.LightCoral,
            "working" or "thinking" => System.Windows.Media.Brushes.LightSkyBlue,
            _ => System.Windows.Media.Brushes.LightGray,
        };
        character.SetAction(CharacterActionFor(state, text));
        tray?.SetStatus(lastStatusText);

        if (!IsVisible) UpdateHiddenStatus(state, notificationEvent);
    }

    /// <summary>
    /// The hidden pet is represented by a bubble in the tray corner: it stays
    /// while a turn is running and fades out after a terminal state. Sound only
    /// plays on completion/error and only when the user enabled it.
    /// </summary>
    private void UpdateHiddenStatus(string state, string? notificationEvent)
    {
        var sticky = state is "thinking" or "working" or "waiting";
        var lifetime = sticky
            ? (TimeSpan?)null
            : TimeSpan.FromSeconds(state == "error" ? 8 : 5);
        if (notificationSound && (notificationEvent is "completed" or "error"))
        {
            PlaySound(notificationEvent);
        }
        ToastWindow.Present(petName, lastStatusText, ShowPet, lifetime);
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool MessageBeep(uint type);

    private static void PlaySound(string kind)
    {
        // MB_ICONERROR / MB_ICONEXCLAMATION / MB_ICONASTERISK: the user's own
        // system sound scheme chooses the actual sound.
        var type = kind switch
        {
            "error" => 0x10u,
            "approval" => 0x30u,
            _ => 0x40u,
        };
        MessageBeep(type);
    }

    private static string CharacterActionFor(string state, string? text) => state switch
    {
        "thinking" => "thinking",
        "working" => text?.Contains("回复中", StringComparison.Ordinal) == true ? "responding" : "working",
        "waiting" => "waiting",
        "error" => "error",
        "idle" when text?.Contains("已完成", StringComparison.Ordinal) == true => "success",
        "idle" when text?.Contains("会话已关闭", StringComparison.Ordinal) == true => "disconnected",
        _ => "idle",
    };

    public void ShowApproval(long requestId, string action, string? detail = null)
    {
        pendingApprovalId = requestId;
        ApprovalActionText.Text = action;
        ApprovalDetailText.Text = detail ?? string.Empty;
        ApprovalDetailScroller.Visibility = string.IsNullOrWhiteSpace(detail)
            ? Visibility.Collapsed
            : Visibility.Visible;
        ApprovalPanel.Visibility = Visibility.Visible;
        if (!IsVisible)
        {
            // An approval blocks the agent, so it must be actionable: either the
            // pet reveals itself or a sticky bubble waits in the tray corner.
            if (autoShowOnApproval)
            {
                ShowPet();
            }
            else
            {
                if (notificationSound) PlaySound("approval");
                ToastWindow.Present(petName, $"需要审批：{action}", ShowPet, null);
            }
        }
        Activate();
    }

    public void ResolveApproval(long requestId)
    {
        if (pendingApprovalId != requestId) return;
        pendingApprovalId = null;
        ApprovalPanel.Visibility = Visibility.Collapsed;
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed) return;
        // While an approval is open, let its buttons and scrollbar handle input.
        if (ApprovalPanel.Visibility == Visibility.Visible) return;
        if (e.ClickCount >= 2)
        {
            OpenChat();
            e.Handled = true;
            return;
        }
        var start = PointToScreen(e.GetPosition(this));
        try
        {
            DragMove();
        }
        catch
        {
            // A released button between down and DragMove is not a drag.
        }
        var end = System.Windows.Forms.Cursor.Position;
        if (Math.Abs(end.X - start.X) < 4 && Math.Abs(end.Y - start.Y) < 4)
        {
            character.CycleNext();
        }
    }

    private void OpenChat()
    {
        ChatPanel.Visibility = Visibility.Visible;
        ChatTargetText.Text = "选择会话";
        ChatStatusText.Text = string.Empty;
        ChatContextText.Text = "读取最近回复…";
        ChatContextScroller.Visibility = Visibility.Visible;
        ChatSessionBox.Visibility = Visibility.Visible;
        ChatSessionBox.ItemsSource = new[] { new ChatSessionOption(string.Empty, "读取会话…") };
        ChatSessionBox.SelectedIndex = 0;
        activeSessionsRequestId = ++nextSessionsRequestId;
        ProtocolReader.RequestSessions(activeSessionsRequestId);
        activeChatContextRequestId = ++nextChatContextRequestId;
        ProtocolReader.RequestChatContext(activeChatContextRequestId);
        ChatInput.Focus();
        Keyboard.Focus(ChatInput);
    }

    private void CloseChat_Click(object sender, RoutedEventArgs e)
    {
        ChatPanel.Visibility = Visibility.Collapsed;
    }

    private void ChatInput_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) == 0)
        {
            SendChat();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            ChatPanel.Visibility = Visibility.Collapsed;
            e.Handled = true;
        }
    }

    private void SendChat_Click(object sender, RoutedEventArgs e) => SendChat();

    private void SendChat()
    {
        var text = ChatInput.Text.Trim();
        if (text.Length == 0) return;
        activeChatRequestId = ++nextChatRequestId;
        var selected = ChatSessionBox.SelectedItem as ChatSessionOption;
        var sessionId = string.IsNullOrWhiteSpace(selected?.Id) ? null : selected.Id;
        ProtocolReader.SendInput(activeChatRequestId, text, sessionId);
        ChatInput.Clear();
        ChatStatusText.Text = "发送中…";
    }

    public void ShowSessions(long requestId, IReadOnlyList<ChatSessionOption> sessions)
    {
        if (requestId != activeSessionsRequestId) return;
        ChatSessionBox.Visibility = Visibility.Visible;
        if (sessions.Count == 0)
        {
            ChatSessionBox.ItemsSource = new[] { new ChatSessionOption(string.Empty, "没有可选会话") };
            ChatSessionBox.SelectedIndex = 0;
            return;
        }
        ChatSessionBox.ItemsSource = sessions;
        ChatSessionBox.SelectedIndex = 0;
    }

    public void ShowChatReply(long requestId, string text, bool completed)
    {
        if (requestId != activeChatRequestId) return;
        ChatContextText.Text = text;
        ChatContextScroller.Visibility = Visibility.Visible;
        ChatStatusText.Text = completed ? "已完成" : "回复中…";
    }

    public void ShowInputStatus(long requestId, string status, string? text)
    {
        if (requestId != activeChatRequestId) return;
        ChatStatusText.Text = status switch
        {
            "sent" => "已发送",
            "queued" => "已排队（当前回合运行中）",
            "rejected" => "发送失败",
            "no-session" => "没有活动会话，先在 DSH 里打开一个会话",
            "session-unavailable" => "会话暂不可用，请稍后重试",
            _ => status,
        };
        if (!string.IsNullOrWhiteSpace(text))
        {
            ChatStatusText.Text += $"：{text}";
        }
    }

    public void ShowChatContext(long requestId, string? text)
    {
        if (requestId != activeChatContextRequestId) return;
        ChatContextText.Text = string.IsNullOrWhiteSpace(text) ? "暂无最近回复" : text;
        ChatContextScroller.Visibility = Visibility.Visible;
    }

    private void Allow_Click(object sender, RoutedEventArgs e) => Answer("allowed-once");

    private void Reject_Click(object sender, RoutedEventArgs e) => Answer("rejected");

    private void Answer(string outcome)
    {
        if (pendingApprovalId is not { } requestId) return;
        ProtocolReader.Answer(requestId, outcome);
        ResolveApproval(requestId);
    }

    private void Exit_Click(object sender, RoutedEventArgs e)
    {
        System.Windows.Application.Current.Shutdown();
    }
}
