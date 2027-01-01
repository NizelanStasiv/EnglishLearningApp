using System.Security.Cryptography;
using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Infrastructure.ModelManagement;

internal static class GgufFileValidator
{
    private const int BufferSize = 1024 * 1024;

    /// <summary>Checks the GGUF signature, and the size and SHA-256 when the catalog knows the file.</summary>
    public static async Task ValidateAsync(
        string path, ModelMetadata? metadata, CancellationToken cancellationToken)
    {
        if (!File.Exists(path))
        {
            throw new ModelManagementException(ModelManagementError.ModelNotFound, "The model file does not exist.");
        }

        await using var stream = new FileStream(
            path, FileMode.Open, FileAccess.Read, FileShare.Read, BufferSize,
            FileOptions.Asynchronous | FileOptions.SequentialScan);

        var signature = new byte[4];
        var read = await stream.ReadAtLeastAsync(signature, signature.Length, throwOnEndOfStream: false, cancellationToken)
            .ConfigureAwait(false);
        if (read < signature.Length || !signature.AsSpan().SequenceEqual("GGUF"u8))
        {
            throw Invalid("The file is not a GGUF model.");
        }

        if (metadata is null)
        {
            return;
        }

        if (stream.Length != metadata.DownloadSizeBytes)
        {
            throw Invalid($"The file has {stream.Length} bytes, expected {metadata.DownloadSizeBytes}.");
        }

        stream.Position = 0;
        var hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        if (!string.Equals(Convert.ToHexString(hash), metadata.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            throw Invalid("The file checksum does not match the catalog.");
        }
    }

    private static ModelManagementException Invalid(string message) =>
        new(ModelManagementError.InvalidModelFile, message);
}
