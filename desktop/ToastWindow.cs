using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using MediaBrushes = System.Windows.Media.Brushes;
using MediaColor = System.Windows.Media.Color;

namespace DshPetMate.Desktop;

/// <summary>
/// A small borderless notification bubble shown near the tray while the pet is
/// hidden. One bubble at a time: a newer notification replaces the text and
/// restarts its lifetime. It carries only a short status line — never tool
/// arguments, paths, or reasons.
/// </summary>
public sealed class ToastWindow : Window
{
    private const double WidthPixels = 300;
    private static readonly TimeSpan Lifetime = TimeSpan.FromMilliseconds(4600);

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
        Opacity = 0;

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
            Margin = new Thickness(0, 4, 0, 0),
        };

        var stack = new StackPanel();
        stack.Children.Add(titleText);
        stack.Children.Add(bodyText);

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

        timer = new DispatcherTimer { Interval = Lifetime };
        timer.Tick += (_, _) => BeginFadeOut();
        Loaded += (_, _) =>
        {
            PlaceNearTray();
            Animate(0, 1, 160);
        };
        Closed += (_, _) =>
        {
            timer.Stop();
            if (ReferenceEquals(current, this)) current = null;
        };
    }

    /// <summary>Show or refresh the single toast bubble.</summary>
    public static void Present(string title, string body, Action? onClick)
    {
        if (current is { } existing)
        {
            existing.Update(title, body, onClick);
            return;
        }
        current = new ToastWindow();
        current.Update(title, body, onClick);
        current.Show();
    }

    private void Update(string title, string body, Action? onClick)
    {
        titleText.Text = title;
        bodyText.Text = body;
        this.onClick = onClick;
        timer.Stop();
        timer.Start();
        if (!IsLoaded) return;
        Opacity = 1;
        PlaceNearTray();
    }

    private void PlaceNearTray()
    {
        UpdateLayout();
        var area = SystemParameters.WorkArea;
        Left = Math.Max(area.Left, area.Right - ActualWidth - 16);
        Top = Math.Max(area.Top, area.Bottom - ActualHeight - 16);
    }

    private void OnClick(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        var action = onClick;
        Close();
        action?.Invoke();
    }

    private void BeginFadeOut()
    {
        timer.Stop();
        Animate(Opacity, 0, 220, Close);
    }

    private void Animate(double from, double to, int milliseconds, Action? completed = null)
    {
        var animation = new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(milliseconds));
        if (completed is not null) animation.Completed += (_, _) => completed();
        BeginAnimation(OpacityProperty, animation);
    }
}

