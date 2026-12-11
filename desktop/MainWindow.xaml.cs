using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace DshPetMate.Desktop;

public partial class MainWindow : Window
{
    private const double MinCharacterSize = 80;
    private const double MaxCharacterSize = 360;
    private readonly AnimatedCharacter character;
    private double characterSize = 120;
    private long? pendingApprovalId;

    public MainWindow()
    {
        InitializeComponent();
        character = new AnimatedCharacter(CharacterImage, Placeholder);
        character.Load();
        LoadSettings();
        ApplyCharacterSize();
        Closed += (_, _) => character.Dispose();
    }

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
            if (document.RootElement.TryGetProperty("characterSize", out var element)
                && element.TryGetDouble(out var value))
            {
                characterSize = Math.Clamp(value, MinCharacterSize, MaxCharacterSize);
            }
        }
        catch
        {
            // A malformed local setting falls back to the default size.
        }
    }

    private void SaveSettings()
    {
        try
        {
            var directory = Path.GetDirectoryName(SettingsPath);
            if (directory is not null) Directory.CreateDirectory(directory);
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(new { characterSize }));
        }
        catch
        {
            // Resizing is best effort; never take the pet down.
        }
    }

    private void ApplyCharacterSize()
    {
        CharacterHost.Width = characterSize;
        CharacterHost.Height = characterSize;
        Width = Math.Max(240, characterSize + 32);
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

    public void SetState(string state, string? text)
    {
        StatusText.Text = string.IsNullOrWhiteSpace(text) ? state : text;
        StatusText.Foreground = state switch
        {
            "waiting" => System.Windows.Media.Brushes.Khaki,
            "error" => System.Windows.Media.Brushes.LightCoral,
            "working" or "thinking" => System.Windows.Media.Brushes.LightSkyBlue,
            _ => System.Windows.Media.Brushes.LightGray,
        };
        character.SetAction(CharacterActionFor(state, text));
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
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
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
