using System.Text.Json;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Infrastructure.ModelManagement;

/// <summary>Loads the model catalog that ships inside this assembly.</summary>
internal sealed class EmbeddedModelCatalog : IModelCatalog
{
    private const string ResourceName = "EnglishLearningApp.Infrastructure.ModelManagement.model-catalog.json";
    private static readonly JsonSerializerOptions SerializerOptions = new(JsonSerializerDefaults.Web);

    private readonly Lazy<IReadOnlyList<ModelMetadata>> _models = new(Load);

    public Task<IReadOnlyList<ModelMetadata>> GetModelsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_models.Value);
    }

    private static IReadOnlyList<ModelMetadata> Load()
    {
        using var stream = typeof(EmbeddedModelCatalog).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new InvalidOperationException("The model catalog resource is missing.");
        return JsonSerializer.Deserialize<List<ModelMetadata>>(stream, SerializerOptions)
            ?? throw new InvalidOperationException("The model catalog is empty.");
    }
}
