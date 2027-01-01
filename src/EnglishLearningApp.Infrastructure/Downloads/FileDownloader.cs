using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using EnglishLearningApp.Application.Models;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Infrastructure.Downloads;

internal sealed record RemoteFile(string Url, long SizeBytes);

/// <summary>
/// Downloads a file from a trusted source to a partial file. It keeps the partial file after a cancellation or a network
/// failure, reconnects automatically, and continues from the partial file.
/// </summary>
internal sealed class FileDownloader(
    IHttpClientFactory httpClientFactory, DownloadOptions options, ILogger<FileDownloader> logger)
{
    public const string HttpClientName = "Downloads";

    private const int BufferSize = 1024 * 1024;
    // Models are data files. Executable code comes only from the official llama.cpp releases.
    private static readonly (string Host, string PathPrefix, string Extension)[] TrustedSources =
    [
        ("huggingface.co", "/", ".gguf"),
        ("github.com", "/ggml-org/llama.cpp/releases/download/", ".zip")
    ];

    private static readonly TimeSpan ProgressInterval = TimeSpan.FromMilliseconds(200);

    public async Task DownloadAsync(
        RemoteFile file, string partialPath, IProgress<DownloadProgress> progress, CancellationToken cancellationToken)
    {
        var source = GetTrustedSource(file);
        var existing = GetResumableLength(partialPath, file.SizeBytes);
        EnsureDiskSpace(partialPath, file.SizeBytes - existing);

        var retries = 0;
        while (existing < file.SizeBytes)
        {
            try
            {
                await DownloadOnceAsync(file, source, partialPath, existing, progress, cancellationToken).ConfigureAwait(false);
                return;
            }
            catch (ModelManagementException exception) when (CanRetry(exception))
            {
                var received = GetResumableLength(partialPath, file.SizeBytes);
                retries = received > existing ? 1 : retries + 1;
                existing = received;
                if (retries > options.MaximumRetries)
                {
                    throw;
                }

                logger.LogWarning(exception, "Download of {Url} stopped at {Bytes} bytes, retry {Retry}",
                    file.Url, existing, retries);
            }

            await Task.Delay(options.RetryDelay, cancellationToken).ConfigureAwait(false);
        }
    }

    private static bool CanRetry(ModelManagementException exception) =>
        exception.Error == ModelManagementError.DownloadInterrupted
        && exception.InnerException is not HttpRequestException { StatusCode: >= HttpStatusCode.BadRequest and < HttpStatusCode.InternalServerError };

    private async Task DownloadOnceAsync(
        RemoteFile file, Uri source, string partialPath, long existing,
        IProgress<DownloadProgress> progress, CancellationToken cancellationToken)
    {
        // Each received block restarts the timer, so only a stalled connection reaches the timeout.
        using var stall = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        stall.CancelAfter(options.StallTimeout);
        try
        {
            await TransferAsync(file, source, partialPath, existing, progress, stall).ConfigureAwait(false);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw Interrupted("The server stopped sending data.", exception);
        }
        catch (HttpRequestException exception)
        {
            throw Interrupted("The server could not be reached.", exception);
        }
        catch (IOException exception) when (exception is HttpIOException || exception.InnerException is System.Net.Sockets.SocketException)
        {
            throw Interrupted("The connection was lost.", exception);
        }
    }

    private async Task TransferAsync(
        RemoteFile file, Uri source, string partialPath, long existing,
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
            TotalBytes = file.SizeBytes,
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
            if (received > file.SizeBytes)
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

        if (received < file.SizeBytes)
        {
            throw Interrupted("The connection closed before the file was complete.");
        }

        Report();
    }

    private static Uri GetTrustedSource(RemoteFile file)
    {
        if (Uri.TryCreate(file.Url, UriKind.Absolute, out var source)
            && source.Scheme == Uri.UriSchemeHttps
            && TrustedSources.Any(trusted =>
                source.Host == trusted.Host
                && source.AbsolutePath.StartsWith(trusted.PathPrefix, StringComparison.Ordinal)
                && source.AbsolutePath.EndsWith(trusted.Extension, StringComparison.OrdinalIgnoreCase)))
        {
            return source;
        }

        throw new ModelManagementException(
            ModelManagementError.UntrustedSource, "The address is not a trusted download source.");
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

    private void EnsureDiskSpace(string path, long remainingBytes)
    {
        if (options.GetFreeDiskBytes(path) < remainingBytes + options.ReservedDiskBytes)
        {
            throw new ModelManagementException(
                ModelManagementError.InsufficientDiskSpace, "The drive does not have enough free space.");
        }
    }

    private static ModelManagementException Interrupted(string message, Exception? innerException = null) =>
        new(ModelManagementError.DownloadInterrupted, message, innerException);
}
