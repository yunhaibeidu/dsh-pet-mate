using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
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
    private string? soundDirectory;
    private string? trayIconPath;
    private string petName = DefaultPetName;
    private string? pinnedSessionId;
    private bool updatingPin;
    private bool rememberPosition = true;
    private double? savedLeft;
    private double? savedTop;
    private bool showApprovalSource = true;
    private string? lastNotifiedSession;
    private string? pendingChatSession;
    private bool aiEnabled;
    private string aiEndpoint = "http://127.0.0.1:11434";
    private string aiModel = "qwen2.5vl:3b";
    private readonly List<AiChatMessage> aiHistory = new();
    private bool aiBusy;
    private int aiRequestId;
    private bool showTitle = true;
    private bool showStatus = true;
    private bool notificationSound;
    private bool soundWhenVisible = true;
    private bool greetingSound = true;
    private bool autoShowOnApproval = true;
    private PetTrayIcon? tray;
    private string lastStatusText = "就绪";
    private string lastState = "idle";
    private SettingsWindow? settingsWindow;
    private readonly List<ApprovalItem> approvals = new();
    private readonly List<ChatHistoryItem> chatHistory = new();
    private bool chatBusy;
    private int clickStreak;
    private DateTime lastClickAt = DateTime.MinValue;
    private readonly DispatcherTimer clickTimer;
    private readonly DispatcherTimer chatTimer;
    private readonly DispatcherTimer quipTimer;
    private readonly List<string> interactionLines = new();
    private long nextChatRequestId;
    private long activeChatRequestId;
    private long nextChatContextRequestId;
    private long activeChatContextRequestId;
    private long nextSessionsRequestId;
    private long activeSessionsRequestId;

    private sealed record ApprovalItem(long Id, string Action, string? Detail, string? Session);

    /// <summary>One recent pet-chat exchange, kept in memory only.</summary>
    private sealed record ChatHistoryItem(string Role, string Text);

    public MainWindow()
    {
        InitializeComponent();
        character = new AnimatedCharacter(CharacterImage, Placeholder);
        LoadSettings();
        LoadInteractionLines();
        character.SetRoot(characterDirectory);
        UpdateCharacterVisibility();
        ApplyCharacterSize();
        ApplyBackground();
        ApplyWindowPosition();
        Closed += (_, _) => character.Dispose();

        // A click sequence resets after a short pause.
        clickTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
        clickTimer.Tick += (_, _) =>
        {
            clickTimer.Stop();
            clickStreak = 0;
        };
        // Double-click opens the chat, but a third click turns the gesture into
        // the random-line interaction, so opening waits briefly.
        chatTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
        chatTimer.Tick += (_, _) =>
        {
            chatTimer.Stop();
            OpenChat();
        };
        quipTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.5) };
        quipTimer.Tick += (_, _) =>
        {
            quipTimer.Stop();
            QuipBorder.Visibility = Visibility.Collapsed;
        };

        // Tell the host which session the pet should follow (null = latest) once
        // the host says hello, so the first line the host reads is still ready.
        Loaded += (_, _) =>
        {
            updatingPin = true;
            PinCheck.IsChecked = !string.IsNullOrWhiteSpace(pinnedSessionId);
            updatingPin = false;
        };

        // Test hook: open the chat bubble at startup so input handling can be
        // exercised without synthetic double-clicks. Inert unless set.
        if (Environment.GetEnvironmentVariable("DSH_PETMATE_OPEN_CHAT") == "1")
        {
            Loaded += (_, _) => OpenChat();
        }
        if (Environment.GetEnvironmentVariable("DSH_PETMATE_OPEN_SETTINGS") == "1")
        {
            Loaded += (_, _) => OpenSettings();
        }
    }

    public double CharacterSize => characterSize;
    public double BackgroundOpacity => backgroundOpacity;
    public string BackgroundColorHex => backgroundColorHex;
    public string CharacterDirectory => string.IsNullOrWhiteSpace(characterDirectory)
        ? DefaultCharacterDirectory
        : characterDirectory;
    /// <summary>Without character assets the pet is a bare dark card, not an empty box.</summary>
    private void UpdateCharacterVisibility()
    {
        CharacterHost.Visibility = character.HasContent ? Visibility.Visible : Visibility.Collapsed;
    }

    public string SoundDirectory => string.IsNullOrWhiteSpace(soundDirectory)
        ? Path.Combine(DataDirectory, "sounds")
        : soundDirectory;

    /// <summary>Custom tray icon, or the bundled one next to the helper.</summary>
    public string CustomTrayIconPath => trayIconPath ?? string.Empty;

    public string TrayIconPath => string.IsNullOrWhiteSpace(trayIconPath) || !File.Exists(trayIconPath)
        ? Path.Combine(AppContext.BaseDirectory, "icon.ico")
        : trayIconPath;

    public void SetTrayIconPath(string path)
    {
        if (!File.Exists(path)) return;
        trayIconPath = path;
        SaveSettings();
        tray?.SetIcon(TrayIconPath);
    }

    public void ResetTrayIconPath()
    {
        trayIconPath = null;
        SaveSettings();
        tray?.SetIcon(TrayIconPath);
    }
    public bool ShowTitle => showTitle;
    public bool ShowStatus => showStatus;
    public string PetName => petName;
    public bool NotificationSound => notificationSound;
    public bool AutoShowOnApproval => autoShowOnApproval;
    public string StatusSummary => lastStatusText;
    public bool AiEnabled => aiEnabled;
    public string AiEndpoint => aiEndpoint;
    public string AiModel => aiModel;

    /// <summary>
    /// Local data directory. `DSH_PETMATE_DATA_DIR` overrides it so tests (or a
    /// portable setup) never touch the real `%LOCALAPPDATA%\dsh-pet-mate`.
    /// </summary>
    private static string DataDirectory
    {
        get
        {
            var overridePath = Environment.GetEnvironmentVariable("DSH_PETMATE_DATA_DIR");
            return string.IsNullOrWhiteSpace(overridePath)
                ? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "dsh-pet-mate")
                : overridePath;
        }
    }

    private static string DefaultCharacterDirectory => Path.Combine(DataDirectory, "character");

    private static string SettingsPath => Path.Combine(DataDirectory, "settings.json");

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
            soundDirectory = ReadString(root, "soundDirectory");
            trayIconPath = ReadString(root, "trayIconPath");
            petName = NormalizePetName(ReadString(root, "petName"));
            pinnedSessionId = ReadString(root, "pinnedSessionId");
            rememberPosition = ReadBool(root, "rememberPosition", true);
            savedLeft = ReadNullableDouble(root, "windowLeft");
            savedTop = ReadNullableDouble(root, "windowTop");
            showApprovalSource = ReadBool(root, "showApprovalSource", true);
            aiEnabled = ReadBool(root, "aiEnabled", false);
            aiEndpoint = ReadString(root, "aiEndpoint") ?? aiEndpoint;
            aiModel = ReadString(root, "aiModel") ?? aiModel;
            showTitle = ReadBool(root, "showTitle", true);
            showStatus = ReadBool(root, "showStatus", true);
            notificationSound = ReadBool(root, "notificationSound", false);
            soundWhenVisible = ReadBool(root, "soundWhenVisible", true);
            greetingSound = ReadBool(root, "greetingSound", true);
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

    private static double? ReadNullableDouble(JsonElement root, string name)
    {
        return root.TryGetProperty(name, out var element) && element.TryGetDouble(out var value)
            ? value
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
                soundDirectory = soundDirectory ?? string.Empty,
                trayIconPath = trayIconPath ?? string.Empty,
                petName,
                pinnedSessionId = pinnedSessionId ?? string.Empty,
                rememberPosition,
                windowLeft = Left,
                windowTop = Top,
                showApprovalSource,
                aiEnabled,
                aiEndpoint,
                aiModel,
                showTitle,
                showStatus,
                notificationSound,
                soundWhenVisible,
                greetingSound,
                autoShowOnApproval,
            }));
        }
        catch
        {
            // Settings are best effort; never take the pet down.
        }
    }

    /// <summary>
    /// Random interaction lines live in a plain text file, one line each, so the
    /// user can edit them in the settings window or with any text editor.
    /// </summary>
    private static string LinesPath => Path.Combine(DataDirectory, "lines.txt");

    private static readonly string[] DefaultLines =
    {
        "今天也要加油哦～",
        "摸鱼被发现了…",
        "要不要先喝口水？",
        "我在这儿陪着你。",
        "再点就要害羞了…",
    };

    private void LoadInteractionLines()
    {
        interactionLines.Clear();
        try
        {
            if (File.Exists(LinesPath))
            {
                foreach (var raw in File.ReadAllLines(LinesPath))
                {
                    var trimmed = raw.Trim();
                    if (trimmed.Length == 0) continue;
                    interactionLines.Add(TrimLine(trimmed));
                    if (interactionLines.Count >= 200) break;
                }
            }
        }
        catch
        {
            // A broken lines file falls back to the defaults.
        }
        if (interactionLines.Count == 0) interactionLines.AddRange(DefaultLines);
    }

    private static string TrimLine(string line) => line.Length > 80 ? $"{line[..79]}…" : line;

    public string InteractionLinesText => string.Join("\n", interactionLines);

    public void SetInteractionLines(string text)
    {
        var lines = text.Split('\n')
            .Select((line) => line.Trim())
            .Where((line) => line.Length > 0)
            .Take(200)
            .Select(TrimLine)
            .ToList();
        interactionLines.Clear();
        if (lines.Count == 0) interactionLines.AddRange(DefaultLines);
        else interactionLines.AddRange(lines);
        try
        {
            var directory = Path.GetDirectoryName(LinesPath);
            if (directory is not null) Directory.CreateDirectory(directory);
            File.WriteAllLines(LinesPath, interactionLines);
        }
        catch
        {
            // Best effort; the in-memory list is already updated.
        }
    }

    /// <summary>Triple-click interaction: the pet says one random line.</summary>
    private void ShowRandomLine()
    {
        if (interactionLines.Count == 0) return;
        QuipText.Text = interactionLines[Random.Shared.Next(interactionLines.Count)];
        QuipBorder.Visibility = Visibility.Visible;
        quipTimer.Stop();
        quipTimer.Start();
    }

    private const string AiSystemPrompt =
        "你是桌面宠物 Lucia。用简体中文回答，语气可爱口语化，一句话，不超过 30 个字，不要用 markdown、列表或符号表情。";
    private const string AiClickPrompt = "（主人戳了戳你）";
    private const string AiClickRequest = "说一句现在想对主人说的话。";

    /// <summary>
    /// Triple-click interaction. With the local model enabled the pet asks it for
    /// one short line; any failure (or the setting off) falls back to the
    /// editable random lines.
    /// </summary>
    private async void ShowInteraction()
    {
        if (!aiEnabled)
        {
            ShowRandomLine();
            return;
        }
        if (aiBusy) return;

        aiBusy = true;
        var requestId = ++aiRequestId;
        QuipText.Text = "……";
        QuipBorder.Visibility = Visibility.Visible;
        quipTimer.Stop();
        try
        {
            var reply = await AiChat.AskAsync(aiEndpoint, aiModel, AiSystemPrompt, aiHistory, AiClickRequest);
            if (requestId != aiRequestId) return;
            if (reply is null)
            {
                ShowRandomLine();
                return;
            }
            aiHistory.Add(new AiChatMessage("user", AiClickPrompt));
            aiHistory.Add(new AiChatMessage("assistant", reply));
            while (aiHistory.Count > 4) aiHistory.RemoveAt(0);
            QuipText.Text = reply;
            quipTimer.Stop();
            quipTimer.Start();
        }
        finally
        {
            if (requestId == aiRequestId) aiBusy = false;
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

    public bool SoundWhenVisible => soundWhenVisible;

    public void SetSoundWhenVisible(bool enabled)
    {
        if (enabled == soundWhenVisible) return;
        soundWhenVisible = enabled;
        SaveSettings();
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

    /// <summary>Local-model settings: endpoint and model are user switchable.</summary>
    public void SetAi(bool enabled, string endpoint, string model)
    {
        aiEnabled = enabled;
        aiEndpoint = string.IsNullOrWhiteSpace(endpoint) ? "http://127.0.0.1:11434" : endpoint.Trim();
        aiModel = string.IsNullOrWhiteSpace(model) ? "qwen2.5vl:3b" : model.Trim();
        aiHistory.Clear();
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
        UpdateCharacterVisibility();
        SetStatusLine("角色已切换");
    }

    public void ResetCharacterDirectory()
    {
        characterDirectory = null;
        SaveSettings();
        character.SetRoot(null);
        UpdateCharacterVisibility();
        SetStatusLine("使用默认角色目录");
    }

    public void SetSoundDirectory(string path)
    {
        if (!Directory.Exists(path)) return;
        soundDirectory = path;
        SaveSettings();
    }

    public void ResetSoundDirectory()
    {
        soundDirectory = null;
        SaveSettings();
    }

    /// <summary>Play the first available event sound so the user can audition it.</summary>
    public bool PreviewSound()
    {
        foreach (var kind in new[] { "completed", "approval", "error", "greeting" })
        {
            var path = SoundBank.Find(SoundDirectory, kind);
            if (path is not null && SoundBank.TryPlay(path))
            {
                DebugSound($"preview file={Path.GetFileName(path)}");
                return true;
            }
        }
        DebugSound("preview none");
        return false;
    }

    /// <summary>
    /// Optional greeting clip when the pet connects to DSH. Independent from
    /// 通知声音 so the startup line can be muted while keeping other sounds.
    /// </summary>
    public void PlayGreeting()
    {
        if (!greetingSound) return;
        PlayEventSound("greeting");
    }

    public bool GreetingSound => greetingSound;

    public void SetGreetingSound(bool enabled)
    {
        if (enabled == greetingSound) return;
        greetingSound = enabled;
        SaveSettings();
    }

    /// <summary>Restore the saved pet position when it is still on screen.</summary>
    private void ApplyWindowPosition()
    {
        if (!rememberPosition || savedLeft is not { } left || savedTop is not { } top) return;
        var vLeft = SystemParameters.VirtualScreenLeft;
        var vTop = SystemParameters.VirtualScreenTop;
        var vWidth = SystemParameters.VirtualScreenWidth;
        var vHeight = SystemParameters.VirtualScreenHeight;
        const double margin = 80;
        if (left < vLeft - Width + margin || left > vLeft + vWidth - margin) return;
        if (top < vTop - margin || top > vTop + vHeight - margin) return;
        Left = left;
        Top = top;
    }

    private void SaveWindowPosition()
    {
        savedLeft = Left;
        savedTop = Top;
        SaveSettings();
    }

    public bool RememberPosition => rememberPosition;
    public bool ShowApprovalSource => showApprovalSource;

    public void SetRememberPosition(bool enabled)
    {
        if (enabled == rememberPosition) return;
        rememberPosition = enabled;
        SaveSettings();
    }

    public void SetShowApprovalSource(bool enabled)
    {
        if (enabled == showApprovalSource) return;
        showApprovalSource = enabled;
        SaveSettings();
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
        UpdateCharacterVisibility();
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

    public void SetState(string state, string? text, string? notificationEvent = null, string? session = null)
    {
        lastState = state;
        lastStatusText = string.IsNullOrWhiteSpace(text) ? state : text;
        StatusText.Text = lastStatusText;
        StatusText.Foreground = state switch
        {
            "waiting" => System.Windows.Media.Brushes.Khaki,
            "question" => System.Windows.Media.Brushes.Khaki,
            "error" => System.Windows.Media.Brushes.LightCoral,
            "working" or "thinking" => System.Windows.Media.Brushes.LightSkyBlue,
            _ => System.Windows.Media.Brushes.LightGray,
        };
        character.SetAction(CharacterActionFor(state, text));
        tray?.SetStatus(lastStatusText);

        if (!string.IsNullOrWhiteSpace(session) && notificationEvent is "completed" or "error")
        {
            lastNotifiedSession = session;
        }
        if (notificationSound && (soundWhenVisible || !IsVisible) && notificationEvent is "completed" or "error")
        {
            PlayEventSound(notificationEvent);
        }
        if (!IsVisible) UpdateHiddenStatus(state, notificationEvent);
    }

    /// <summary>
    /// The hidden pet is represented by a bubble in the tray corner: it stays
    /// while a turn is running and fades out after a terminal state. Sound only
    /// plays on completion/error and only when the user enabled it.
    /// </summary>
    private void UpdateHiddenStatus(string state, string? notificationEvent)
    {
        var sticky = state is "thinking" or "working" or "waiting" or "question";
        var lifetime = sticky
            ? (TimeSpan?)null
            : TimeSpan.FromSeconds(state == "error" ? 8 : 5);

        Action onClick = ShowPet;
        if (notificationEvent is "completed" or "error" && !string.IsNullOrWhiteSpace(lastNotifiedSession))
        {
            var sessionId = lastNotifiedSession;
            onClick = () => OpenChatForSession(sessionId);
        }
        ToastWindow.Present(petName, lastStatusText, onClick, lifetime);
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

    /// <summary>
    /// Prefer a local sound file (completed / error / approval) and fall back to
    /// the Windows system beep. Nothing is bundled, downloaded or uploaded.
    /// </summary>
    private void PlayEventSound(string kind)
    {
        var path = SoundBank.Find(SoundDirectory, kind);
        if (path is not null && SoundBank.TryPlay(path))
        {
            DebugSound($"file={Path.GetFileName(path)} kind={kind}");
            return;
        }
        DebugSound($"beep kind={kind}");
        PlaySound(kind);
    }

    private static void DebugSound(string text)
    {
        if (Environment.GetEnvironmentVariable("DSH_PETMATE_DEBUG") != "1") return;
        try
        {
            var directory = Environment.GetEnvironmentVariable("DSH_PETMATE_LOG_DIR");
            var path = Path.Combine(
                string.IsNullOrWhiteSpace(directory) ? Path.GetTempPath() : directory,
                "dsh-pet-mate-sound.log");
            File.AppendAllText(path, $"{DateTime.Now:HH:mm:ss.fff} {text}\n");
        }
        catch
        {
            // Diagnostics must never affect the UI.
        }
    }

    private static string CharacterActionFor(string state, string? text) => state switch
    {
        "thinking" => "thinking",
        "working" => text?.Contains("回复中", StringComparison.Ordinal) == true ? "responding" : "working",
        "waiting" => "waiting",
        "question" => "question",
        "error" => "error",
        "idle" when text?.Contains("已完成", StringComparison.Ordinal) == true => "success",
        "idle" when text?.Contains("会话已关闭", StringComparison.Ordinal) == true => "disconnected",
        _ => "idle",
    };

    /// <summary>Show a question the agent asked through ask_user_question.</summary>
    public void ShowQuestion(string? text, IReadOnlyList<string> options)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        var line = text.Trim();
        if (options.Count > 0) line += "\n选项：" + string.Join(" / ", options);
        AppendChatHistory("提问", line);
        ChatStatusText.Text = "在 DSH 里回答这个问题";
    }

    /// <summary>
    /// Queue one approval card. Cards are shown one at a time in arrival order;
    /// an approval that arrives while another is displayed only updates the
    /// "还有 N 个待审批" hint, so a second request cannot replace a card the
    /// user is currently deciding on.
    /// </summary>
    public void ShowApproval(long requestId, string action, string? detail = null, int pending = 1, string? session = null)
    {
        approvals.Add(new ApprovalItem(requestId, action, detail, session));
        if (approvals.Count == 1) ShowCurrentApproval();
        else UpdateApprovalQueueLabel();

        if (notificationSound && (soundWhenVisible || !IsVisible)) PlayEventSound("approval");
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
                var text = approvals.Count > 1 ? $"需要审批（{approvals.Count} 个）" : $"需要审批：{action}";
                ToastWindow.Present(petName, text, ShowPet, null);
            }
        }
        Activate();
    }

    private void ShowCurrentApproval()
    {
        var item = approvals[0];
        ApprovalActionText.Text = item.Action;
        ApprovalDetailText.Text = item.Detail ?? string.Empty;
        ApprovalDetailScroller.Visibility = string.IsNullOrWhiteSpace(item.Detail)
            ? Visibility.Collapsed
            : Visibility.Visible;
        ApprovalSourceText.Text = showApprovalSource && !string.IsNullOrWhiteSpace(item.Session)
            ? $"来自：{item.Session}"
            : string.Empty;
        ApprovalSourceText.Visibility = ApprovalSourceText.Text.Length > 0
            ? Visibility.Visible
            : Visibility.Collapsed;
        ApprovalPanel.Visibility = Visibility.Visible;
        UpdateApprovalQueueLabel();
    }

    private void UpdateApprovalQueueLabel()
    {
        var more = approvals.Count - 1;
        ApprovalQueueText.Text = more > 0 ? $"还有 {more} 个待审批" : string.Empty;
        ApprovalQueueText.Visibility = more > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    public void ResolveApproval(long requestId)
    {
        var index = approvals.FindIndex((item) => item.Id == requestId);
        if (index < 0) return;
        var wasCurrent = index == 0;
        approvals.RemoveAt(index);

        if (approvals.Count == 0)
        {
            ApprovalPanel.Visibility = Visibility.Collapsed;
            UpdateApprovalQueueLabel();
            return;
        }
        if (wasCurrent) ShowCurrentApproval();
        else UpdateApprovalQueueLabel();
    }

    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState != MouseButtonState.Pressed) return;
        // Interactive children (buttons, scrollbars, text boxes, combo boxes)
        // mark the mouse event handled, so reaching this handler means the
        // click landed on a non-interactive surface. Do not disable dragging
        // just because a card or the chat is open: the pet must stay movable.
        //
        // Gestures: 1 click cycles the character variant, 2 clicks open the
        // chat (after a short wait), 3 clicks show a random line. A drag never
        // counts as a click, so it stays reliable.
        if (clickStreak == 0)
        {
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
            if (Math.Abs(end.X - start.X) >= 4 || Math.Abs(end.Y - start.Y) >= 4)
            {
                SaveWindowPosition();
                return;
            }
        }

        var now = DateTime.UtcNow;
        if ((now - lastClickAt).TotalMilliseconds > 1200) clickStreak = 0;
        lastClickAt = now;
        clickTimer.Stop();
        clickTimer.Start();
        clickStreak++;

        if (clickStreak == 1)
        {
            character.CycleNext();
            return;
        }
        if (clickStreak == 2)
        {
            chatTimer.Stop();
            chatTimer.Start();
            return;
        }
        if (clickStreak == 3)
        {
            chatTimer.Stop();
            clickStreak = 0;
            ShowInteraction();
            return;
        }
        clickStreak = 0;
    }

    private void OpenChat()
    {
        ChatPanel.Visibility = Visibility.Visible;
        ChatTargetText.Text = string.IsNullOrWhiteSpace(pinnedSessionId) ? "选择会话" : "固定跟随此会话";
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

    /// <summary>
    /// Open the pet chat preselected to the session a notification came from.
    /// DSH's own view cannot be switched from a plugin, so this is the closest
    /// "go to the session" action available.
    /// </summary>
    private void OpenChatForSession(string sessionId)
    {
        pendingChatSession = sessionId;
        ShowPet();
        OpenChat();
    }

    private void CloseChat_Click(object sender, RoutedEventArgs e)
    {
        ChatPanel.Visibility = Visibility.Collapsed;
    }

    /// <summary>
    /// Enter sends and Shift+Enter inserts a newline. This runs on
    /// PreviewKeyDown because TextBox (AcceptsReturn=true) swallows Enter in
    /// its class handler before a bubbling KeyDown handler could see it. The
    /// IME can re-label Enter as ImeProcessedKey while a composition is active.
    /// </summary>
    private void ChatInput_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        var key = e.Key == Key.ImeProcessed ? e.ImeProcessedKey : e.Key;
        DebugKey($"key={e.Key} imeKey={e.ImeProcessedKey} resolved={key} mods={Keyboard.Modifiers}");
        if (key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Shift) == 0)
        {
            SendChat();
            e.Handled = true;
        }
        else if (key == Key.Escape)
        {
            ChatPanel.Visibility = Visibility.Collapsed;
            e.Handled = true;
        }
    }

    private static void DebugKey(string text)
    {
        if (Environment.GetEnvironmentVariable("DSH_PETMATE_DEBUG") != "1") return;
        try
        {
            var directory = Environment.GetEnvironmentVariable("DSH_PETMATE_LOG_DIR");
            var path = Path.Combine(
                string.IsNullOrWhiteSpace(directory) ? Path.GetTempPath() : directory,
                "dsh-pet-mate-keys.log");
            File.AppendAllText(path, $"{DateTime.Now:HH:mm:ss.fff} {text}\n");
        }
        catch
        {
            // Diagnostics must never affect input handling.
        }
    }

    private void SendChat_Click(object sender, RoutedEventArgs e) => SendChat();

    private void SendChat()
    {
        var text = ChatInput.Text.Trim();
        if (text.Length == 0) return;
        activeChatRequestId = ++nextChatRequestId;
        var selected = ChatSessionBox.SelectedItem as ChatSessionOption;
        var sessionId = !string.IsNullOrWhiteSpace(pinnedSessionId)
            ? pinnedSessionId
            : string.IsNullOrWhiteSpace(selected?.Id) ? null : selected.Id;
        ProtocolReader.SendInput(activeChatRequestId, text, sessionId);
        ChatInput.Clear();
        ChatStatusText.Text = "发送中…";
        SetChatBusy(true);
        AppendChatHistory("你", text);
    }

    private void StopChat_Click(object sender, RoutedEventArgs e)
    {
        if (!chatBusy) return;
        ProtocolReader.Cancel(activeChatRequestId);
        ChatStatusText.Text = "正在停止…";
        SetChatBusy(false);
    }

    private void SetChatBusy(bool busy)
    {
        chatBusy = busy;
        StopButton.IsEnabled = busy;
    }

    /// <summary>
    /// Keeps the last few exchanges for this chat bubble. Bounded (6 entries,
    /// 120 chars each) and memory-only: nothing is written to disk.
    /// </summary>
    private void AppendChatHistory(string role, string text)
    {
        var normalized = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
        if (normalized.Length == 0) return;
        if (normalized.Length > 120) normalized = $"{normalized[..119]}…";
        chatHistory.Add(new ChatHistoryItem(role, normalized));
        while (chatHistory.Count > 6) chatHistory.RemoveAt(0);
        ChatHistoryText.Text = string.Join("\n", chatHistory.Select((item) => $"{item.Role}：{item.Text}"));
        ChatHistoryScroller.Visibility = Visibility.Visible;
        ChatHistoryScroller.ScrollToEnd();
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

        updatingPin = true;
        ChatSessionBox.ItemsSource = sessions;

        var preferred = !string.IsNullOrWhiteSpace(pendingChatSession) ? pendingChatSession : pinnedSessionId;
        var found = -1;
        if (!string.IsNullOrWhiteSpace(preferred))
        {
            for (var i = 0; i < sessions.Count; i++)
            {
                if (string.Equals(sessions[i].Id, preferred, StringComparison.Ordinal))
                {
                    found = i;
                    break;
                }
            }
        }
        ChatSessionBox.SelectedIndex = found >= 0 ? found : 0;
        PinCheck.IsChecked = !string.IsNullOrWhiteSpace(pinnedSessionId);
        updatingPin = false;

        var fromNotification = !string.IsNullOrWhiteSpace(pendingChatSession);
        pendingChatSession = null;
        if (found < 0 && !fromNotification && !string.IsNullOrWhiteSpace(pinnedSessionId))
        {
            ClearPin("固定跟随的会话不存在，已取消固定");
        }
    }

    /// <summary>
    /// Pin the pet to one session so the status and the chat do not jump to
    /// whichever session was touched last. Stored in settings.json.
    /// </summary>
    private void PinCheck_Changed(object sender, RoutedEventArgs e)
    {
        if (updatingPin) return;
        if (PinCheck.IsChecked == true)
        {
            var selected = ChatSessionBox.SelectedItem as ChatSessionOption;
            SetPin(string.IsNullOrWhiteSpace(selected?.Id) ? null : selected.Id);
        }
        else
        {
            SetPin(null);
        }
    }

    private void ChatSessionBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (updatingPin || PinCheck.IsChecked != true) return;
        var selected = ChatSessionBox.SelectedItem as ChatSessionOption;
        if (selected is null || string.IsNullOrWhiteSpace(selected.Id)) return;
        if (string.Equals(selected.Id, pinnedSessionId, StringComparison.Ordinal)) return;
        SetPin(selected.Id);
    }

    /// <summary>Send the stored pin after the host's hello handshake.</summary>
    public void SendPinState()
    {
        ProtocolReader.Pin(pinnedSessionId);
    }

    private void SetPin(string? sessionId)
    {
        pinnedSessionId = string.IsNullOrWhiteSpace(sessionId) ? null : sessionId;
        SaveSettings();
        ProtocolReader.Pin(pinnedSessionId);
        ChatTargetText.Text = pinnedSessionId is null ? "选择会话" : "固定跟随此会话";
        ChatStatusText.Text = pinnedSessionId is null ? "不再固定，跟随最近会话" : "已固定跟随此会话";
    }

    private void ClearPin(string reason)
    {
        updatingPin = true;
        PinCheck.IsChecked = false;
        updatingPin = false;
        SetPin(null);
        ChatStatusText.Text = reason;
    }

    public void ShowChatReply(long requestId, string text, bool completed)
    {
        if (requestId != activeChatRequestId) return;
        ChatContextText.Text = text;
        ChatContextScroller.Visibility = Visibility.Visible;
        ChatStatusText.Text = completed ? "已完成" : "回复中…";
        if (completed)
        {
            SetChatBusy(false);
            AppendChatHistory("助手", text);
        }
    }

    public void ShowInputStatus(long requestId, string status, string? text)
    {
        if (requestId != activeChatRequestId) return;
        ChatStatusText.Text = status switch
        {
            "sent" => "已发送",
            "queued" => "已排队（当前回合运行中）",
            "rejected" => "发送失败",
            "cancelled" => "已停止",
            "no-session" => "没有活动会话，先在 DSH 里打开一个会话",
            "session-unavailable" => "会话暂不可用，请稍后重试",
            _ => status,
        };
        if (!string.IsNullOrWhiteSpace(text))
        {
            ChatStatusText.Text += $"：{text}";
        }
        if (status is "rejected" or "no-session" or "session-unavailable" or "cancelled")
        {
            SetChatBusy(false);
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
        if (approvals.Count == 0) return;
        var current = approvals[0];
        ProtocolReader.Answer(current.Id, outcome);
        ResolveApproval(current.Id);
    }

    private void Exit_Click(object sender, RoutedEventArgs e)
    {
        System.Windows.Application.Current.Shutdown();
    }
}




















