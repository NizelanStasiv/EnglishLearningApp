using System.Globalization;
using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Infrastructure.LlamaCpp;

internal static class LlamaServerArguments
{
    public static IReadOnlyList<string> Build(ModelRuntimeConfiguration configuration, int port)
    {
        static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

        List<string> arguments =
        [
            "--model", configuration.ModelPath,
            "--host", "127.0.0.1",
            "--port", Number(port),
            "--ctx-size", Number(configuration.ContextLength),

            // The memory estimate assumes one sequence and no prompt cache in RAM.
            "--parallel", "1",
            "--cache-ram", "0",
            "--gpu-layers", configuration.GpuLayers == ModelRuntimeConfiguration.AutomaticGpuLayers
                ? "auto"
                : Number(configuration.GpuLayers),
            "--reasoning", "off",
            "--offline",
            "--no-ui",
            "--log-colors", "off"
        ];

        if (configuration.ThreadCount > 0)
        {
            arguments.AddRange(["--threads", Number(configuration.ThreadCount)]);
        }

        if (configuration.GpuLayers == 0)
        {
            arguments.AddRange(["--device", "none"]);
        }

        return arguments;
    }
}
