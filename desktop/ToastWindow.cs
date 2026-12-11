using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using MediaBrushes = System.Windows.Media.Brushes;
using MediaColor = System.Windows.Media.Color;

namespace DshPetMate.Desktop;

/// <summary>
/// The bubble that replaces the pet while it is hidden. It mirrors the current
/// status, stays visible while the agent is working, and disappears after a
/// terminal state. It carries only local status text — never tool arguments,
/// paths, or reasons.
///
/// One bubble at a time: a newer update replaces the text and restarts the
/// lifetime; a null lifetime keeps the bubble visible until the next update or
/// until the pet is shown again.
/// </summary>
public sealed class ToastWindow : Window
{
    private const double WidthPixels = 320;
    private static readonly IntPtr HwndTopmost = new(-1);
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoActivate = 0x0010;

    private static ToastWindow? current;

    private readonly TextBlock titleText;
    private readonly TextBlock bodyText;
    private readonly DispatcherTimer timer;
    private Action? onClick;

    private ToastWindow()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = MediaBrushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.Height;
        Width = WidthPixels;
        // Never start transparent: a missed Loaded/animation would leave the
        // window invisible while still swallowing clicks.
        Opacity = 1;

        titleText = new TextBlock
        {
            FontSize = 13,
            FontWeight = FontWeights.SemiBold,
            Foreground = MediaBrushes.White,
            TextWrapping = TextWrapping.Wrap,
        };
        bodyText = new TextBlock
        {
            FontSize = 11,
            Foreground = new SolidColorBrush(MediaColor.FromRgb(0xCB, 0xD5, 0xE1)),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 3, 0, 0),
        };
        var hintText = new TextBlock
        {
            Text = "单击气泡回到桌宠",
            FontSize = 9,
            Foreground = new SolidColorBrush(MediaColor.FromRgb(0x94, 0xA3, 0xB8)),
            Margin = new Thickness(0, 6, 0, 0),
        };

        var stack = new StackPanel();
        stack.Children.Add(titleText);
        stack.Children.Add(bodyText);
        stack.Children.Add(hintText);

        var border = new Border
        {
            Background = new SolidColorBrush(MediaColor.FromArgb(0xF2, 0x0B, 0x12, 0x20)),
            BorderBrush = new SolidColorBrush(MediaColor.FromRgb(0x33, 0x41, 0x55)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(14, 10, 14, 10),
            Child = stack,
        };
        border.MouseLeftButtonDown += OnClick;
        Content = border;

        timer = new DispatcherTimer();
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            Close();
        };
        Loaded += (_, _) => PlaceNearTray();
        ContentRendered += (_, _) => PlaceNearTray();
        Closed += (_, _) =>
        {
            timer.Stop();
            if (ReferenceEquals(current, this)) current = null;
        };
    }

    /// <summary>Show or refresh the single bubble.</summary>
    /// <param name="lifetime">How long to stay after the update; null keeps it.</param>
    public static void Present(string title, string body, Action? onClick, TimeSpan? lifetime)
    {
        if (current is { } existing)
        {
            existing.Update(title, body, onClick, lifetime);
            return;
        }
        current = new ToastWindow();
        current.Update(title, body, onClick, lifetime);
        current.Show();
    }

    /// <summary>Close the bubble, if any (for example when the pet returns).</summary>
    public static void CloseCurrent()
    {
        var window = current;
        current = null;
        window?.Close();
    }

    private void Update(string title, string body, Action? onClick, TimeSpan? lifetime)
    {
        titleText.Text = title;
        bodyText.Text = body;
        this.onClick = onClick;
        timer.Stop();
        if (lifetime is { } span)
        {
            timer.Interval = span;
            timer.Start();
        }
        if (!IsLoaded) return;
        PlaceNearTray();
    }

    /// <summary>
    /// Places the bubble in the tray corner using physical pixels. WPF mixes DIP
    /// and physical units on scaled displays, so SystemParameters.WorkArea is
    /// not reliable here; the window handle and the screen work area are.
    /// </summary>
    private void PlaceNearTray()
    {
        UpdateLayout();
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero) return;
        GetWindowRect(handle, out var rect);
        var screen = System.Windows.Forms.Screen.PrimaryScreen;
        var work = screen?.WorkingArea ?? new System.Drawing.Rectangle(0, 0, 1920, 1080);
        var width = rect.Right - rect.Left;
        var height = rect.Bottom - rect.Top;
        if (width <= 0 || height <= 0) return;
        var x = Math.Max(work.Left, work.Right - width - 16);
        var y = Math.Max(work.Top, work.Bottom - height - 16);
        SetWindowPos(handle, HwndTopmost, x, y, 0, 0, SwpNoSize | SwpNoActivate);
        Debug($"place work={work} rect={rect.Left},{rect.Top} {width}x{height} -> {x},{y} dpi={GetDpiForWindow(handle)}");
    }

    private void OnClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        var action = onClick;
        Close();
        action?.Invoke();
    }

    private static void Debug(string text)
    {
        if (Environment.GetEnvironmentVariable("DSH_PETMATE_DEBUG") != "1") return;
        try
        {
            var directory = Environment.GetEnvironmentVariable("DSH_PETMATE_LOG_DIR");
            var path = Path.Combine(
                string.IsNullOrWhiteSpace(directory) ? Path.GetTempPath() : directory,
                "dsh-pet-mate-bubble.log");
            File.AppendAllText(path, $"{DateTime.Now:HH:mm:ss.fff} {text}\n");
        }
        catch
        {
            // Diagnostics must never affect the UI.
        }
    }

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr hWnd);

    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}


