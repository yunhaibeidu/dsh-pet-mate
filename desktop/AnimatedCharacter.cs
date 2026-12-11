using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using WpfImage = System.Windows.Controls.Image;

namespace DshPetMate.Desktop;

/// <summary>
/// Loads a user-provided character from
/// %LOCALAPPDATA%\dsh-pet-mate\character: a single character.gif, or a frames
/// directory of sorted PNG files. No character art is bundled with the plugin.
/// </summary>
public sealed class AnimatedCharacter : IDisposable
{
    private readonly WpfImage image;
    private readonly UIElement placeholder;
    private readonly DispatcherTimer timer = new();
    private BitmapSource[] frames = [];
    private int frameIndex;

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
            var configured = Environment.GetEnvironmentVariable("DSH_PETMATE_CHARACTER_DIR");
            var root = string.IsNullOrWhiteSpace(configured)
                ? Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "dsh-pet-mate",
                    "character")
                : configured;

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

    public void Dispose()
    {
        timer.Stop();
    }

    private void LoadGif(string path)
    {
        var decoder = new GifBitmapDecoder(
            new Uri(path),
            BitmapCreateOptions.PreservePixelFormat,
            BitmapCacheOption.OnLoad);
        frames = decoder.Frames.Cast<BitmapSource>().ToArray();
        if (frames.Length == 0)
        {
            ShowPlaceholder();
            return;
        }

        var delays = frames.Select(ReadGifDelay).ToArray();
        ShowFrames(TimeSpan.FromMilliseconds(Math.Max(40, delays[0])));
        timer.Tick += (_, _) => timer.Interval = TimeSpan.FromMilliseconds(Math.Max(40, delays[frameIndex]));
        timer.Start();
    }

    private void LoadFrames(string[] files)
    {
        frames = files.Select(static path =>
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri(path);
            bitmap.EndInit();
            bitmap.Freeze();
            return (BitmapSource)bitmap;
        }).ToArray();

        ShowFrames(TimeSpan.FromMilliseconds(100));
        timer.Start();
    }

    private void ShowFrames(TimeSpan interval)
    {
        frameIndex = 0;
        image.Source = frames[0];
        image.Visibility = Visibility.Visible;
        placeholder.Visibility = Visibility.Collapsed;
        timer.Interval = interval;
    }

    private void ShowPlaceholder()
    {
        timer.Stop();
        frames = [];
        image.Visibility = Visibility.Collapsed;
        placeholder.Visibility = Visibility.Visible;
    }

    private void Advance()
    {
        if (frames.Length == 0) return;
        frameIndex = (frameIndex + 1) % frames.Length;
        image.Source = frames[frameIndex];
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
}

