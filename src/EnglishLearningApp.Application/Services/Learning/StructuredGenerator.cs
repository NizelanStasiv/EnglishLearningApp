using System.Text.Json;
using System.Text.Json.Serialization;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Application.Services.Learning;

/// <summary>Requests JSON from the model, validates it, and repeats the request when the response is invalid.</summary>
public sealed class StructuredGenerator(IModelRuntimeManager runtime, ILogger<StructuredGenerator> logger)
{
    private const int MaximumAttempts = 3;

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        RespectNullableAnnotations = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    /// <param name="request">Request with a JSON schema.</param>
    /// <param name="validate">Returns a problem, or null when the response is valid.</param>
    public async Task<T> GenerateAsync<T>(
        ModelRequest request, Func<T, string?> validate, CancellationToken cancellationToken)
        where T : class
    {
        var problem = string.Empty;
        for (var attempt = 1; attempt <= MaximumAttempts; attempt++)
        {
            var current = attempt == 1
                ? request
                : request with { Prompt = $"{request.Prompt}\n\nYour previous response was invalid: {problem}" };
            var response = await runtime.GenerateAsync(current, cancellationToken).ConfigureAwait(false);

            var value = Parse<T>(response.Text);
            problem = value is null ? "It was not complete JSON of the required structure." : validate(value);
            if (problem is null)
            {
                return value!;
            }

            logger.LogWarning("Invalid {Type}, attempt {Attempt}: {Problem}", typeof(T).Name, attempt, problem);
        }

        throw new ModelRuntimeException(ModelRuntimeError.InvalidResponse, $"The model gave no valid {typeof(T).Name}.");
    }

    private static T? Parse<T>(string text)
        where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(text, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
