using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace DshPetMate.Desktop;

public sealed record AiChatMessage(string Role, string Content);

/// <summary>
/// Minimal local-model client for Ollama's HTTP API. It only ever sends the
/// pet's own short chit-chat: no DSH session text, tool output, or credentials
/// leave the machine (the endpoint is a local address by default).
/// </summary>
public static class AiChat
{
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var handler = new HttpClientHandler { UseProxy = false };
        return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(25) };
    }

    public static async Task<string?> AskAsync(
        string endpoint,
        string model,
        string systemPrompt,
        IReadOnlyList<AiChatMessage> history,
        string userText,
        CancellationToken token = default)
    {
        try
        {
            var messages = new List<object> { new { role = "system", content = systemPrompt } };
            foreach (var entry in history)
            {
                messages.Add(new { role = entry.Role, content = entry.Content });
            }
            messages.Add(new { role = "user", content = userText });

            var body = new
            {
                model,
                messages,
                stream = false,
                options = new { num_predict = 120, temperature = 0.7 },
            };

            using var content = new StringContent(
                JsonSerializer.Serialize(body),
                Encoding.UTF8,
                "application/json");
            using var response = await Http.PostAsync($"{Normalize(endpoint)}/api/chat", content, token);
            if (!response.IsSuccessStatusCode) return null;

            using var stream = await response.Content.ReadAsStreamAsync(token);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: token);
            if (document.RootElement.TryGetProperty("message", out var message)
                && message.TryGetProperty("content", out var text))
            {
                var value = text.GetString()?.Trim();
                return string.IsNullOrWhiteSpace(value) ? null : value;
            }
            return null;
        }
        catch
        {
            // Any failure falls back to the built-in lines.
            return null;
        }
    }

    /// <summary>Installed model names, for the picker; empty when unreachable.</summary>
    public static async Task<IReadOnlyList<string>> ListModelsAsync(
        string endpoint,
        CancellationToken token = default)
    {
        try
        {
            using var response = await Http.GetAsync($"{Normalize(endpoint)}/api/tags", token);
            if (!response.IsSuccessStatusCode) return Array.Empty<string>();

            using var stream = await response.Content.ReadAsStreamAsync(token);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: token);
            if (!document.RootElement.TryGetProperty("models", out var models)
                || models.ValueKind != JsonValueKind.Array)
            {
                return Array.Empty<string>();
            }
            return models.EnumerateArray()
                .Select((model) => model.TryGetProperty("name", out var name) ? name.GetString() : null)
                .Where((name) => !string.IsNullOrWhiteSpace(name))
                .Select((name) => name!)
                .ToList();
        }
        catch
        {
            return Array.Empty<string>();
        }
    }

    private static string Normalize(string endpoint)
    {
        var value = endpoint.Trim();
        return value.Length == 0 ? "http://127.0.0.1:11434" : value.TrimEnd('/');
    }
}

