using System.IO;
using System.Windows.Media;

namespace DshPetMate.Desktop;

/// <summary>
/// Local sound files for notification events. Nothing is bundled and nothing is
/// downloaded: the user drops wav / mp3 / wma files named greeting, completed,
/// error or approval into the folder. Missing files fall back to the Windows
/// system beep.
/// </summary>
public static class SoundBank
{
    public static readonly string[] Extensions = { ".wav", ".mp3", ".wma" };
    private static readonly List<MediaPlayer> Active = new();

    /// <summary>First matching audio file for an event name, or null.</summary>
    public static string? Find(string folder, string name)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) return null;
        foreach (var extension in Extensions)
        {
            var path = Path.Combine(folder, name + extension);
            if (File.Exists(path)) return path;
        }
        return null;
    }

    /// <summary>Play a local file with WPF's MediaPlayer; false when it cannot.</summary>
    public static bool TryPlay(string path)
    {
        try
        {
            var player = new MediaPlayer { Volume = 0.8 };
            player.MediaFailed += (_, _) =>
            {
                player.Close();
                Active.Remove(player);
            };
            player.MediaEnded += (_, _) =>
            {
                player.Close();
                Active.Remove(player);
            };
            Active.Add(player);
            player.Open(new Uri(path, UriKind.Absolute));
            player.Play();
            return true;
        }
        catch
        {
            return false;
        }
    }
}
