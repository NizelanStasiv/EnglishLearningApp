using System.Text.Json;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Application.Services.Learning;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace EnglishLearningApp.Application.Tests;

/// <summary>A model that answers each request with a function of its prompt and records the requests.</summary>
internal sealed class FakeModel
{
    public List<ModelRequest> Requests { get; } = [];

    /// <summary>Returns an object to serialize, or a text as it is.</summary>
    public Func<ModelRequest, object> Respond { get; set; } = _ => "invalid";

    public StructuredGenerator CreateGenerator()
    {
        var runtime = new Mock<IModelRuntimeManager>();
        runtime.Setup(mock => mock.GenerateAsync(It.IsAny<ModelRequest>(), It.IsAny<CancellationToken>()))
            .Returns((ModelRequest request, CancellationToken token) =>
            {
                token.ThrowIfCancellationRequested();
                Requests.Add(request);
                var value = Respond(request);
                var text = value as string
                    ?? JsonSerializer.Serialize(value, new JsonSerializerOptions(JsonSerializerDefaults.Web));
                return Task.FromResult(new ModelResponse { Text = text });
            });
        return new StructuredGenerator(runtime.Object, NullLogger<StructuredGenerator>.Instance);
    }
}
