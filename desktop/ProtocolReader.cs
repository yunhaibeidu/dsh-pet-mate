using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;

namespace DshPetMate.Desktop;

/// <summary>
/// Reads host messages from stdin and writes helper answers to stdout.
/// The helper is a child process; no socket or HTTP server is involved.
/// </summary>
internal static class ProtocolReader
{
    private const int Version = 1;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly UTF8Encoding Utf8NoBom = new(false);
    private static StreamWriter? output;
    private static bool started;

    private static StreamWriter Output =>
        output ??= new StreamWriter(Console.OpenStandardOutput(), Utf8NoBom) { AutoFlush = true };

    public static void Start(MainWindow window)
    {
        if (started) return;
        started = true;

        if (!Console.IsInputRedirected)
        {
            window.SetState("idle", "独立模式（未连接 DSH）");
            return;
        }

        Write(new { v = Version, kind = "ready" });

        _ = Task.Run(async () =>
        {
            try
            {
                using var input = new StreamReader(Console.OpenStandardInput(), Encoding.UTF8);
                while (await input.ReadLineAsync() is { } line)
                {
                    if (string.IsNullOrWhiteSpace(line)) continue;
                    Handle(window, line);
                }
            }
            catch
            {
                // A closed pipe is a normal shutdown path.
            }
            finally
            {
                await window.Dispatcher.InvokeAsync(() => System.Windows.Application.Current.Shutdown());
            }
        });
    }

    public static void Answer(long requestId, string outcome)
    {
        Write(new { v = Version, kind = "approval-answer", requestId, outcome });
    }

    public static void SendInput(long requestId, string text, string? sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
            Write(new { v = Version, kind = "input", requestId, text });
        else
            Write(new { v = Version, kind = "input", requestId, text, sessionId });
    }

    /// <summary>Ask the host to stop the turn started from this chat bubble.</summary>
    public static void Cancel(long requestId)
    {
        Write(new { v = Version, kind = "cancel", requestId });
    }

    /// <summary>Tell the host which session the pet should follow (null = latest).</summary>
    public static void Pin(string? sessionId)
    {
        Write(new { v = Version, kind = "pin", sessionId });
    }

    public static void RequestSessions(long requestId)
    {
        Write(new { v = Version, kind = "sessions-open", requestId });
    }

    public static void RequestChatContext(long requestId)
    {
        Write(new { v = Version, kind = "chat-context", requestId });
    }

    public static void Closed()
    {
        try
        {
            Write(new { v = Version, kind = "closed" });
        }
        catch
        {
            // The host may already be gone.
        }
    }

    private static List<string> ReadOptions(JsonElement root)
    {
        var list = new List<string>();
        if (!root.TryGetProperty("options", out var options) || options.ValueKind != JsonValueKind.Array) return list;
        foreach (var item in options.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Object
                && item.TryGetProperty("label", out var label)
                && label.GetString() is { Length: > 0 } value)
            {
                list.Add(value);
            }
        }
        return list;
    }

    private static void Handle(MainWindow window, string line)
    {
        using var doc = JsonDocument.Parse(line);
        var root = doc.RootElement;
        if (!root.TryGetProperty("kind", out var kindElement)) return;
        if (!root.TryGetProperty("v", out var versionElement) || versionElement.GetInt32() != Version) return;

        switch (kindElement.GetString())
        {
            case "hello":
                // The handshake always comes first; state the stored pin and
                // play the optional greeting clip.
                window.Dispatcher.Invoke(() =>
                {
                    window.SendPinState();
                    window.PlayGreeting();
                });
                break;
            case "state":
            {
                var state = root.TryGetProperty("state", out var stateElement)
                    ? stateElement.GetString() ?? "idle"
                    : "idle";
                var text = root.TryGetProperty("text", out var textElement)
                    ? textElement.GetString()
                    : null;
                var notificationEvent = root.TryGetProperty("event", out var eventElement)
                    ? eventElement.GetString()
                    : null;
                var session = root.TryGetProperty("session", out var sessionElement)
                    ? sessionElement.GetString()
                    : null;
                window.Dispatcher.Invoke(() => window.SetState(state, text, notificationEvent, session));
                break;
            }
            case "question":
            {
                var text = root.TryGetProperty("text", out var questionElement)
                    ? questionElement.GetString()
                    : null;
                var options = ReadOptions(root);
                window.Dispatcher.Invoke(() => window.ShowQuestion(text, options));
                break;
            }
            case "approval-request":
            {
                var requestId = root.TryGetProperty("requestId", out var idElement)
                    ? idElement.GetInt64()
                    : 0;
                var action = root.TryGetProperty("action", out var actionElement)
                    ? actionElement.GetString() ?? "需要审批"
                    : "需要审批";
                var detail = root.TryGetProperty("detail", out var detailElement)
                    ? detailElement.GetString()
                    : null;
                var pending = root.TryGetProperty("pending", out var pendingElement)
                    && pendingElement.ValueKind == JsonValueKind.Number
                    ? pendingElement.GetInt32()
                    : 1;
                var source = root.TryGetProperty("session", out var sourceElement)
                    ? sourceElement.GetString()
                    : null;
                window.Dispatcher.Invoke(() => window.ShowApproval(requestId, action, detail, pending, source));
                break;
            }
            case "approval-resolved":
            {
                var requestId = root.TryGetProperty("requestId", out var idElement)
                    ? idElement.GetInt64()
                    : 0;
                window.Dispatcher.Invoke(() => window.ResolveApproval(requestId));
                break;
            }
            case "input-status":
            {
                var requestId = root.TryGetProperty("requestId", out var idElement)
                    ? idElement.GetInt64()
                    : 0;
                var status = root.TryGetProperty("status", out var statusElement)
                    ? statusElement.GetString() ?? "rejected"
                    : "rejected";
                var text = root.TryGetProperty("text", out var textElement)
                    ? textElement.GetString()
                    : null;
                window.Dispatcher.Invoke(() => window.ShowInputStatus(requestId, status, text));
                break;
            }
            case "chat-context":
            {
                var requestId = root.TryGetProperty("requestId", out var idElement)
                    ? idElement.GetInt64()
                    : 0;
                var text = root.TryGetProperty("text", out var textElement)
                    ? textElement.GetString()
                    : null;
                window.Dispatcher.Invoke(() => window.ShowChatContext(requestId, text));
                break;
            }
            case "sessions":
            {
                var requestId = root.TryGetProperty("requestId", out var idElement)
                    ? idElement.GetInt64()
                    : 0;
                var options = new List<ChatSessionOption>();
                if (root.TryGetProperty("items", out var itemsElement)
                    && itemsElement.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in itemsElement.EnumerateArray())
                    {
                        if (item.ValueKind != JsonValueKind.Object) continue;
                        var id = item.TryGetProperty("id", out var idProp) ? idProp.GetString() : null;
                        var title = item.TryGetProperty("title", out var titleProp) ? titleProp.GetString() : null;
                        if (!string.IsNullOrWhiteSpace(id))
                            options.Add(new ChatSessionOption(id!, title ?? id!));
                    }
                }
                window.Dispatcher.Invoke(() => window.ShowSessions(requestId, options));
                break;
            }
            case "chat-reply":
            {
                var requestId = root.TryGetProperty("requestId", out var idElement)
                    ? idElement.GetInt64()
                    : 0;
                var text = root.TryGetProperty("text", out var textElement)
                    ? textElement.GetString() ?? string.Empty
                    : string.Empty;
                var completed = false;
                if (root.TryGetProperty("completed", out var completedElement)
                    && completedElement.ValueKind is JsonValueKind.True or JsonValueKind.False)
                {
                    completed = completedElement.GetBoolean();
                }
                window.Dispatcher.Invoke(() => window.ShowChatReply(requestId, text, completed));
                break;
            }
            case "shutdown":
                window.Dispatcher.Invoke(() => System.Windows.Application.Current.Shutdown());
                break;
        }
    }

    private static void Write(object message)
    {
        var json = JsonSerializer.Serialize(message, JsonOptions);
        var writer = Output;
        writer.WriteLine(json);
        writer.Flush();
    }
}


