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

    /// <summary>True when a character asset actually loaded (else the pet is a bare card).</summary>
    public bool HasContent { get; private set; }
    private readonly DispatcherTimer timer = new();
    private BitmapSource[] currentFrames = [];
    private double[]? gifDelays;
    private int frameIndex;
    private string? currentAction;
    private string? root;
    private string? rootOverride;
    private Dictionary<string, List<CharacterAction>>? actions;
    private List<CharacterAction> currentCandidates = [];
    private int currentCandidateIndex;
    private int loopsSinceSwitch;
    private const int LoopsPerAutoSwitch = 10;

    private static readonly Dictionary<string, string[]> ActionFallbacks = new(StringComparer.OrdinalIgnoreCase)
    {
        ["responding"] = ["working", "idle"],
        ["thinking-working"] = ["thinking", "working", "idle"],
        ["question"] = ["waiting", "idle"],
        ["disconnected"] = ["error", "idle"],
        ["error"] = ["idle"],
    };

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
                var parsed = ParseActions(File.ReadAllText(manifestPath));
                if (parsed.Count > 0)
                {
                    actions = parsed;
                    SetAction("idle");
                    return;
                }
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
        if (actions is null || root is null) return;
        if (!TryGetCandidates(action, out var candidates, out var effective)) return;
        if (candidates.Count == 0) return;
        if (string.Equals(currentAction, effective, StringComparison.OrdinalIgnoreCase)
            && currentFrames.Length > 0)
        {
            return;
        }

        try
        {
            var index = candidates.Count == 1
                ? 0
                : Random.Shared.Next(candidates.Count);
            currentCandidates = candidates;
            currentCandidateIndex = index;
            loopsSinceSwitch = 0;
            LoadClip(effective, candidates[index]);
        }
        catch
        {
            ShowPlaceholder();
        }
    }

    /// <summary>Switch to the next candidate of the current state (click).</summary>
    public void CycleNext()
    {
        if (currentCandidates.Count <= 1 || currentAction is null) return;
        currentCandidateIndex = (currentCandidateIndex + 1) % currentCandidates.Count;
        LoadClip(currentAction, currentCandidates[currentCandidateIndex]);
        loopsSinceSwitch = 0;
    }

    private void AutoSwitch()
    {
        if (currentCandidates.Count <= 1 || currentAction is null) return;
        var next = currentCandidateIndex;
        while (next == currentCandidateIndex && currentCandidates.Count > 1)
        {
            next = Random.Shared.Next(currentCandidates.Count);
        }
        currentCandidateIndex = next;
        LoadClip(currentAction, currentCandidates[next]);
        loopsSinceSwitch = 0;
    }

    private bool TryGetCandidates(
        string action,
        out List<CharacterAction> candidates,
        out string effective)
    {
        if (actions!.TryGetValue(action, out candidates!))
        {
            effective = action;
            return true;
        }

        if (ActionFallbacks.TryGetValue(action, out var fallbacks))
        {
            foreach (var fallback in fallbacks)
            {
                if (actions.TryGetValue(fallback, out candidates!))
                {
                    effective = fallback;
                    return true;
                }
            }
        }

        if (actions.TryGetValue("idle", out candidates!))
        {
            effective = "idle";
            return true;
        }

        effective = action;
        candidates = [];
        return false;
    }

    public void SetRoot(string? path)
    {
        rootOverride = string.IsNullOrWhiteSpace(path) ? null : path;
        Reload();
    }

    public void Reload()
    {
        timer.Stop();
        actions = null;
        root = null;
        currentAction = null;
        currentFrames = [];
        gifDelays = null;
        frameIndex = 0;
        currentCandidates = [];
        currentCandidateIndex = 0;
        loopsSinceSwitch = 0;
        image.Source = null;
        Load();
    }

    public void Dispose()
    {
        timer.Stop();
    }

    private string? ResolveRoot()
    {
        if (!string.IsNullOrWhiteSpace(rootOverride)) return rootOverride;
        var configured = Environment.GetEnvironmentVariable("DSH_PETMATE_CHARACTER_DIR");
        if (!string.IsNullOrWhiteSpace(configured)) return configured;
        // Same data-directory override MainWindow uses, so the loaded default
        // character always matches the one shown in settings.
        var dataDirectory = Environment.GetEnvironmentVariable("DSH_PETMATE_DATA_DIR");
        if (!string.IsNullOrWhiteSpace(dataDirectory))
        {
            return Path.Combine(dataDirectory, "character");
        }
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
        HasContent = true;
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
        currentCandidates = [];
        currentCandidateIndex = 0;
        loopsSinceSwitch = 0;
        image.Source = currentFrames[0];
        image.Visibility = Visibility.Visible;
        placeholder.Visibility = Visibility.Collapsed;
        HasContent = true;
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
            bitmap.UriSource = new Uri(path);
            bitmap.EndInit();
            bitmap.Freeze();
            return (BitmapSource)bitmap;
        }).ToArray();

        currentFrames = frames;
        currentAction = null;
        gifDelays = null;
        frameIndex = 0;
        currentCandidates = [];
        currentCandidateIndex = 0;
        loopsSinceSwitch = 0;
        image.Source = currentFrames[0];
        image.Visibility = Visibility.Visible;
        placeholder.Visibility = Visibility.Collapsed;
        HasContent = true;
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
        currentCandidates = [];
        currentCandidateIndex = 0;
        loopsSinceSwitch = 0;
        image.Visibility = Visibility.Collapsed;
        placeholder.Visibility = Visibility.Visible;
        HasContent = false;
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
        if (frameIndex == 0)
        {
            loopsSinceSwitch++;
            if (loopsSinceSwitch >= LoopsPerAutoSwitch && currentCandidates.Count > 1)
            {
                AutoSwitch();
            }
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

    private static Dictionary<string, List<CharacterAction>> ParseActions(string json)
    {
        var result = new Dictionary<string, List<CharacterAction>>(StringComparer.OrdinalIgnoreCase);
        using var document = JsonDocument.Parse(json);
        var rootElement = document.RootElement;
        if (rootElement.ValueKind != JsonValueKind.Object) return result;

        var shared = new Dictionary<string, CharacterAction>(StringComparer.OrdinalIgnoreCase);
        if (rootElement.TryGetProperty("shared", out var sharedElement)
            && sharedElement.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in sharedElement.EnumerateObject())
            {
                var clip = ReadClip(property.Value);
                if (clip is not null) shared[property.Name] = clip;
            }
        }

        if (rootElement.TryGetProperty("actions", out var actionsElement)
            && actionsElement.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in actionsElement.EnumerateObject())
            {
                var clips = ReadClips(property.Value, shared);
                if (clips.Count > 0) result[property.Name] = clips;
            }
        }

        // Optional: "variants": { "idle": ["sharedName", {frames...}] }.
        if (rootElement.TryGetProperty("variants", out var variantsElement)
            && variantsElement.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in variantsElement.EnumerateObject())
            {
                var clips = ReadClips(property.Value, shared);
                if (clips.Count == 0) continue;
                if (result.TryGetValue(property.Name, out var existing))
                    result[property.Name] = [.. existing, .. clips];
                else
                    result[property.Name] = clips;
            }
        }

        return result;
    }

    private static List<CharacterAction> ReadClips(
        JsonElement element,
        Dictionary<string, CharacterAction> shared)
    {
        var clips = new List<CharacterAction>();
        if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                var clip = ReadClipOrShared(item, shared);
                if (clip is not null) clips.Add(clip);
            }
        }
        else
        {
            var clip = ReadClipOrShared(element, shared);
            if (clip is not null) clips.Add(clip);
        }
        return clips;
    }

    private static CharacterAction? ReadClipOrShared(
        JsonElement element,
        Dictionary<string, CharacterAction> shared)
    {
        if (element.ValueKind == JsonValueKind.String)
        {
            var name = element.GetString();
            return name is not null && shared.TryGetValue(name, out var clip) ? clip : null;
        }
        return element.ValueKind == JsonValueKind.Object ? ReadClip(element) : null;
    }

    private static CharacterAction? ReadClip(JsonElement element)
    {
        if (!element.TryGetProperty("frames", out var framesElement)
            || framesElement.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        var frames = framesElement.EnumerateArray()
            .Where(static value => value.ValueKind == JsonValueKind.String)
            .Select(static value => value.GetString()!)
            .Where(static value => value.Length > 0)
            .ToArray();
        if (frames.Length == 0) return null;

        var duration = 83;
        if (element.TryGetProperty("frameDurationMs", out var durationElement)
            && durationElement.TryGetInt32(out var parsed)
            && parsed > 0)
        {
            duration = parsed;
        }

        return new CharacterAction { Frames = frames, FrameDurationMs = duration };
    }

    private sealed class CharacterAction
    {
        public string[]? Frames { get; set; }
        public int FrameDurationMs { get; set; } = 83;
    }
}

