using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Infrastructure.ModelManagement;
using Xunit;

namespace EnglishLearningApp.Infrastructure.Tests.ModelManagement;

public class EmbeddedModelCatalogTests
{
    [Fact]
    public async Task Catalog_HasCompleteAndUniqueEntries()
    {
        var models = await new EmbeddedModelCatalog().GetModelsAsync();

        Assert.NotEmpty(models);
        Assert.Equal(models.Count, models.Select(model => model.ModelId).Distinct().Count());
        Assert.Equal(models.Count, models.Select(model => model.GgufFileName).Distinct().Count());
        Assert.Equal(models.Count, models.Select(model => model.QualityRank).Distinct().Count());
        Assert.All(models, model =>
        {
            Assert.NotEmpty(model.DisplayName);
            Assert.NotEmpty(model.ModelFamily);
            Assert.NotEmpty(model.Quantization);
            Assert.NotEmpty(model.License);
            Assert.NotEmpty(model.Capabilities);
            Assert.Matches("^[0-9a-f]{64}$", model.Sha256);
            Assert.InRange(model.ActiveParameterCount, 1, model.ParameterCount);
            Assert.True(model.DownloadSizeBytes > 0);
            Assert.True(model.RecommendedContextLength > 0);
            Assert.True(model.KvCacheBytesPerToken > 0);
            Assert.Contains(InferenceBackends.Cpu, model.SupportedBackends);

            // A commit hash in the address keeps the file identical to the catalog checksum.
            Assert.Matches("^https://huggingface.co/.+/resolve/[0-9a-f]{40}/", model.DownloadUrl);
            Assert.EndsWith("/" + model.GgufFileName, model.DownloadUrl);
            Assert.StartsWith(model.SourceUrl, model.DownloadUrl);
        });
    }
}
