using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Infrastructure.ModelManagement;

/// <summary>
/// Downloads a model to a partial file. It keeps the partial file after a cancellation or a network
/// failure and continues from it on the next call.
/// </summary>
internal sealed class ModelDownloader(IHttpClientFactory httpClientFactory, ModelStorageOptions options)
{
    public const string HttpClientName = "ModelDownloads";

    private const string TrustedHost = "huggingface.co";
    private const int BufferSize = 1024 * 1024;
    private static readonly TimeSpan ProgressInterval = TimeSpan.FromMilliseconds(200);

    public async Task DownloadAsync(
        ModelMetadata model, string partialPath, IProgress<DownloadProgress> progress, CancellationToken cancellationToken)
    {
        var source = GetTrustedSource(model);
        var existing = GetResumableLength(partialPath, model.DownloadSizeBytes);
        EnsureDiskSpace(model.DownloadSizeBytes - existing);
        if (existing == model.DownloadSizeBytes)
        {
            return;
        }

        // Each received block restarts the timer, so only a stalled connection reaches the timeout.
        using var stall = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        stall.CancelAfter(options.StallTimeout);
        try
        {
            await TransferAsync(model, source, partialPath, existing, progress, stall).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw Interrupted("The server stopped sending data.", exception);
        }
        catch (HttpRequestException exception)
        {
            throw Interrupted("The model server could not be reached.", exception);
        }
        catch (IOException exception) when (exception is HttpIOException || exception.InnerException is System.Net.Sockets.SocketException)
        {
            throw Interrupted("The connection was lost.", exception);
        }
    }

    private async Task TransferAsync(
        ModelMetadata model, Uri source, string partialPath, long existing,
        IProgress<DownloadProgress> progress, CancellationTokenSource stall)
    {
        using var client = httpClientFactory.CreateClient(HttpClientName);
        using var request = new HttpRequestMessage(HttpMethod.Get, source);
        if (existing > 0)
        {
            request.Headers.Range = new RangeHeaderValue(existing, null);
        }

        using var response = await client
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, stall.Token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();

        // A server that ignores the range sends the whole file again.
        var resumes = response.StatusCode == HttpStatusCode.PartialContent
            && response.Content.Headers.ContentRange?.From == existing;
        if (response.StatusCode == HttpStatusCode.PartialContent && !resumes)
        {
            throw Interrupted("The server returned an unexpected part of the file.");
        }

        var received = resumes ? existing : 0;
        await using var input = await response.Content.ReadAsStreamAsync(stall.Token).ConfigureAwait(false);
        await using var output = new FileStream(
            partialPath, resumes ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None,
            bufferSize: 0, FileOptions.Asynchronous);

        void Report() => progress.Report(new DownloadProgress
        {
            TotalBytes = model.DownloadSizeBytes,
            DownloadedBytes = received
        });

        Report();
        var buffer = new byte[BufferSize];
        var sinceReport = Stopwatch.StartNew();
        int count;
        while ((count = await input.ReadAsync(buffer, stall.Token).ConfigureAwait(false)) > 0)
        {
            stall.CancelAfter(options.StallTimeout);
            received += count;
            if (received > model.DownloadSizeBytes)
            {
                throw new ModelManagementException(
                    ModelManagementError.InvalidModelFile, "The server sent more data than the catalog expects.");
            }

            await output.WriteAsync(buffer.AsMemory(0, count), stall.Token).ConfigureAwait(false);
            if (sinceReport.Elapsed >= ProgressInterval)
            {
                Report();
                sinceReport.Restart();
            }
        }

        if (received < model.DownloadSizeBytes)
        {
            throw Interrupted("The connection closed before the file was complete.");
        }

        Report();
    }

    private static Uri GetTrustedSource(ModelMetadata model)
    {
        if (Uri.TryCreate(model.DownloadUrl, UriKind.Absolute, out var source)
            && source.Scheme == Uri.UriSchemeHttps
            && source.Host == TrustedHost
            && source.AbsolutePath.EndsWith(".gguf", StringComparison.OrdinalIgnoreCase))
        {
            return source;
        }

        throw new ModelManagementException(
            ModelManagementError.UntrustedSource, "The model address is not a GGUF file on a trusted server.");
    }

    private static long GetResumableLength(string partialPath, long expectedLength)
    {
        var file = new FileInfo(partialPath);
        if (!file.Exists)
        {
            return 0;
        }

        if (file.Length <= expectedLength)
        {
            return file.Length;
        }

        file.Delete();
        return 0;
    }

    private void EnsureDiskSpace(long remainingBytes)
    {
        if (options.GetFreeDiskBytes(options.Directory) < remainingBytes + options.ReservedDiskBytes)
        {
            throw new ModelManagementException(
                ModelManagementError.InsufficientDiskSpace, "The drive does not have enough free space.");
        }
    }

    private static ModelManagementException Interrupted(string message, Exception? innerException = null) =>
        new(ModelManagementError.DownloadInterrupted, message, innerException);
}
