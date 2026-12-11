using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WpfImage = System.Windows.Controls.Image;

namespace DshPetMate.Desktop;

/// <summary>
/// Loads a user-provided character from
/// %LOCALAPPDATA%\dsh-pet-mate\character. Supports a character.json manifest
/// with per-state PNG sequences, a single character.gif, or frames\*.png.
/// No character art is bundled with the plugin.
/// </summary>
public sealed class AnimatedCharacter : IDisposable
{
    private readonly WpfImage image;
    private readonly UIElement placeholder;
    private readonly DispatcherTimer timer = new();
    private BitmapSource[] currentFrames = [];
    private double[]? gifDelays;
    private int frameIndex;
    private string? currentAction;
    private string? root;
    private CharacterManifest? manifest;

    public AnimatedCharacter(WpfImage image, UIElement placeholder)
    {
        this.image = image;
        this.placeholder = placeholder;
        timer.Tick += (_, _) => Advance();
    }

    public void Load()
    {
        try
        {
            root = ResolveRoot();
            if (root is null)
            {
                ShowPlaceholder();
                return;
            }

            var manifestPath = Path.Combine(root, "character.json");
            if (File.Exists(manifestPath))
            {
                var json = File.ReadAllText(manifestPath);
                manifest = JsonSerializer.Deserialize<CharacterManifest>(
                    json,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (manifest?.Actions is { Count: > 0 })
                {
                    SetAction("idle");
                    return;
                }
                manifest = null;
            }

            var gif = Path.Combine(root, "character.gif");
            if (File.Exists(gif))
            {
                LoadGif(gif);
                return;
            }

            var framesDirectory = Path.Combine(root, "frames");
            if (Directory.Exists(framesDirectory))
            {
                var files = Directory.GetFiles(framesDirectory, "*.png")
                    .OrderBy(static path => path, StringComparer.OrdinalIgnoreCase)
                    .ToArray();
                if (files.Length > 0)
                {
                    LoadFrames(files);
                    return;
                }
            }

            ShowPlaceholder();
        }
        catch
        {
            // A broken user asset must never take the pet down.
            ShowPlaceholder();
        }
    }

    public void SetAction(string action)
    {
        if (manifest?.Actions is null || root is null) return;
        if (!manifest.Actions.TryGetValue(action, out var clip)
            && !manifest.Actions.TryGetValue("idle", out clip))
        {
            return;
        }
        if (string.Equals(currentAction, action, StringComparison.OrdinalIgnoreCase)
            && currentFrames.Length > 0)
        {
            return;
        }

        try
        {
            LoadClip(action, clip);
        }
        catch
        {
            ShowPlaceholder();
        }
    }

    public void Dispose()
    {
        timer.Stop();
    }

    private static string? ResolveRoot()
    {
        var configured = Environment.GetEnvironmentVariable("DSH_PETMATE_CHARACTER_DIR");
        if (!string.IsNullOrWhiteSpace(configured)) return configured;
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return string.IsNullOrWhiteSpace(local)
            ? null
            : Path.Combine(local, "dsh-pet-mate", "character");
    }

    private void LoadClip(string action, CharacterAction clip)
    {
        if (root is null || clip.Frames is null || clip.Frames.Length == 0) return;
        var rootFull = Path.GetFullPath(root);
        var frames = new List<BitmapSource>(clip.Frames.Length);
        foreach (var relative in clip.Frames)
        {
            var full = Path.GetFullPath(Path.Combine(rootFull, relative));
            if (!full.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase)) continue;
            if (!File.Exists(full)) continue;
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bitmap.DecodePixelWidth = 240;
            bitmap.UriSource = new Uri(full);
            bitmap.EndInit();
            bitmap.Freeze();
            frames.Add(bitmap);
        }
        if (frames.Count == 0) return;

        currentFrames = [.. frames];
        currentAction = action;
        gifDelays = null;
        frameIndex = 0;
        image.Source = currentFrames[0];
        image.Visibility = Visibility.Visible;
        placeholder.Visibility = Visibility.Collapsed;
        timer.Interval = TimeSpan.FromMilliseconds(Math.Max(20, clip.FrameDurationMs));
        timer.Start();
    }

    private void LoadGif(string path)
    {
        var decoder = new GifBitmapDecoder(
            new Uri(path),
            BitmapCreateOptions.PreservePixelFormat,
            BitmapCacheOption.OnLoad);
        var frames = decoder.Frames.Cast<BitmapSource>().ToArray();
        if (frames.Length == 0)
        {
            ShowPlaceholder();
            return;
        }

        var delays = frames.Select(ReadGifDelay).ToArray();
        currentFrames = frames;
        currentAction = null;
        gifDelays = delays;
        frameIndex = 0;
        image.Source = currentFrames[0];
        image.Visibility = Visibility.Visible;
        placeholder.Visibility = Visibility.Collapsed;
        timer.Interval = TimeSpan.FromMilliseconds(Math.Max(40, delays[0]));
        timer.Start();
    }

    private void LoadFrames(string[] files)
    {
        var frames = files.Select(static path =>
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bitmap.DecodePixelWidth = 240;
            bitmap.UriSource = new Uri(path);
            bitmap.EndInit();
            bitmap.Freeze();
            return (BitmapSource)bitmap;
        }).ToArray();

        currentFrames = frames;
        currentAction = null;
        gifDelays = null;
        frameIndex = 0;
        image.Source = currentFrames[0];
        image.Visibility = Visibility.Visible;
        placeholder.Visibility = Visibility.Collapsed;
        timer.Interval = TimeSpan.FromMilliseconds(100);
        timer.Start();
    }

    private void ShowPlaceholder()
    {
        timer.Stop();
        currentFrames = [];
        gifDelays = null;
        frameIndex = 0;
        currentAction = null;
        image.Visibility = Visibility.Collapsed;
        placeholder.Visibility = Visibility.Visible;
    }

    private void Advance()
    {
        if (currentFrames.Length == 0) return;
        frameIndex = (frameIndex + 1) % currentFrames.Length;
        image.Source = currentFrames[frameIndex];
        if (gifDelays is { Length: > 0 })
        {
            timer.Interval = TimeSpan.FromMilliseconds(Math.Max(40, gifDelays[frameIndex]));
        }
    }

    private static double ReadGifDelay(BitmapSource frame)
    {
        try
        {
            if (frame.Metadata is BitmapMetadata metadata
                && metadata.GetQuery("/grctlext/Delay") is ushort delay
                && delay > 0)
            {
                return delay * 10d;
            }
        }
        catch
        {
            // Some GIFs omit the graphic control extension.
        }
        return 100d;
    }

    private sealed class CharacterManifest
    {
        public Dictionary<string, CharacterAction>? Actions { get; set; }
    }

    private sealed class CharacterAction
    {
        public string? Type { get; set; }
        public string[]? Frames { get; set; }
        public int FrameDurationMs { get; set; } = 83;
    }
}
