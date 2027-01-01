using System.Text.Json;
using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Infrastructure.LlamaCpp;

/// <summary>Converts between application models and the OpenAI-compatible JSON of llama-server.</summary>
internal static class LlamaChatProtocol
{
    public static object CreateRequest(ModelRequest request, bool stream)
    {
        var messages = new List<object>();
        if (!string.IsNullOrWhiteSpace(request.SystemPrompt))
        {
            messages.Add(new { role = "system", content = request.SystemPrompt });
        }

        messages.Add(new { role = "user", content = request.Prompt });
        var body = new Dictionary<string, object>
        {
            ["messages"] = messages,
            ["max_tokens"] = request.MaxTokens,
            ["temperature"] = request.Temperature,
            ["stream"] = stream
        };
        if (request.JsonSchema is not null)
        {
            var schema = JsonSerializer.Deserialize<JsonElement>(request.JsonSchema);
            body["response_format"] = new { type = "json_schema", json_schema = new { name = "response", schema } };
        }

        return body;
    }

    public static (string Text, int Tokens) ParseResponse(string json) => Parse(json, root =>
    {
        var text = root.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString();
        var tokens = root.TryGetProperty("usage", out var usage)
            ? usage.GetProperty("completion_tokens").GetInt32()
            : 0;
        return (text ?? string.Empty, tokens);
    });

    /// <summary>Returns the text of one stream event. Role and usage events have no text.</summary>
    public static string ParseStreamEvent(string json) => Parse(json, root =>
    {
        if (root.TryGetProperty("error", out _))
        {
            throw CreateError(json);
        }

        var choices = root.GetProperty("choices");
        return choices.GetArrayLength() > 0
            && choices[0].GetProperty("delta").TryGetProperty("content", out var content)
            ? content.GetString() ?? string.Empty
            : string.Empty;
    });

    public static ModelRuntimeException CreateError(string body) =>
        body.Contains("exceed_context_size_error", StringComparison.Ordinal)
            ? new ModelRuntimeException(ModelRuntimeError.ContextTooLong, "The prompt is longer than the context.")
            : new ModelRuntimeException(ModelRuntimeError.InvalidResponse, $"llama-server returned an error: {body}");

    private static T Parse<T>(string json, Func<JsonElement, T> read)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return read(document.RootElement);
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException
            or InvalidOperationException or IndexOutOfRangeException)
        {
            throw new ModelRuntimeException(
                ModelRuntimeError.InvalidResponse, "llama-server returned an unexpected response.", exception);
        }
    }
}
