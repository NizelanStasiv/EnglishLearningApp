using System.IO.Compression;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Infrastructure.Downloads;
using EnglishLearningApp.Infrastructure.LlamaCpp;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace EnglishLearningApp.Infrastructure.Tests.LlamaCpp;

public sealed class LlamaCppPackageManagerTests : IDisposable
{
    private readonly TestDirectory _directory = new();
    private readonly Dictionary<string, byte[]> _files = [];
    private readonly Progress<DownloadProgress> _progress = new();

    public void Dispose() => _directory.Dispose();

    [Fact]
    public void PinnedPackages_AreComplete()
    {
        Assert.Equal(LlamaCppPackages.All.Count, LlamaCppPackages.All.Select(package => package.Id).Distinct().Count());
        Assert.All(LlamaCppPackages.All, package =>
        {
            Assert.Contains(InferenceBackends.Cpu, package.Backends);
            Assert.NotEmpty(package.License);
            Assert.All(package.Archives, archive =>
            {
                Assert.Matches("^[0-9a-f]{64}$", archive.Sha256);
                Assert.True(archive.SizeBytes > 0);
                Assert.StartsWith("https://github.com/ggml-org/llama.cpp/releases/download/", LlamaCppPackages.GetUrl(archive));
            });
        });
    }

    [Fact]
    public async Task Install_ExtractsEveryArchiveAndDeletesDownloads()
    {
        var manager = CreateManager(
            CreateArchive("server.zip", ("llama-server.exe", "exe")), CreateArchive("libraries.zip", ("cuda.dll", "dll")));
        Assert.Null(manager.FindServer(InferenceBackends.Cpu));

        await manager.InstallAsync("test", _progress);

        var server = manager.FindServer(InferenceBackends.Cpu);
        Assert.NotNull(server);
        Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(server)!, "cuda.dll")));
        Assert.Single(Directory.GetFileSystemEntries(_directory.Path));
        Assert.True(Assert.Single(await manager.GetPackagesAsync()).IsInstalled);
    }

    [Fact]
    public async Task Install_WithWrongChecksum_InstallsNothing()
    {
        var archive = CreateArchive("server.zip", ("llama-server.exe", "exe")) with { Sha256 = new string('0', 64) };

        await AssertInstallFailsAsync(CreateManager(archive));

        Assert.Empty(Directory.GetFileSystemEntries(_directory.Path));
    }

    [Fact]
    public async Task Install_WithoutServer_IsRejected()
    {
        var manager = CreateManager(CreateArchive("server.zip", ("readme.txt", "text")));

        await AssertInstallFailsAsync(manager);

        Assert.Empty(Directory.GetDirectories(_directory.Path));
    }

    [Fact]
    public async Task Install_WithPathOutsideDirectory_IsRejected()
    {
        var manager = CreateManager(CreateArchive("server.zip", ("llama-server.exe", "exe"), ("../evil.exe", "evil")));

        await Assert.ThrowsAnyAsync<IOException>(() => manager.InstallAsync("test", _progress));

        Assert.Empty(Directory.GetFiles(_directory.Path, "evil.exe", SearchOption.AllDirectories));
        Assert.Null(manager.FindServer(InferenceBackends.Cpu));
    }

    [Fact]
    public async Task Uninstall_RemovesPackage()
    {
        var manager = CreateManager(CreateArchive("server.zip", ("llama-server.exe", "exe")));
        await manager.InstallAsync("test", _progress);

        await manager.UninstallAsync("test");

        Assert.Empty(Directory.GetFileSystemEntries(_directory.Path));
    }

    [Fact]
    public async Task Uninstall_WhileFileIsOpen_KeepsPackageComplete()
    {
        var manager = CreateManager(CreateArchive("server.zip", ("llama-server.exe", "exe"), ("a.dll", "dll")));
        await manager.InstallAsync("test", _progress);
        var server = manager.FindServer(InferenceBackends.Cpu)!;

        await using (File.Open(server, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            await Assert.ThrowsAnyAsync<IOException>(() => manager.UninstallAsync("test"));
        }

        Assert.True(File.Exists(server));
        Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(server)!, "a.dll")));
    }

    private async Task AssertInstallFailsAsync(LlamaCppPackageManager manager)
    {
        var error = await Assert.ThrowsAsync<ModelManagementException>(() => manager.InstallAsync("test", _progress));
        Assert.Equal(ModelManagementError.InvalidModelFile, error.Error);
        Assert.Null(manager.FindServer(InferenceBackends.Cpu));
    }

    private LlamaCppArchive CreateArchive(string name, params (string Name, string Content)[] entries)
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var entry in entries)
            {
                using var writer = new StreamWriter(zip.CreateEntry(entry.Name).Open());
                writer.Write(entry.Content);
            }
        }

        var bytes = stream.ToArray();
        _files[name] = bytes;
        return new LlamaCppArchive(name, bytes.Length, Convert.ToHexString(SHA256.HashData(bytes)));
    }

    private LlamaCppPackageManager CreateManager(params LlamaCppArchive[] archives)
    {
        var http = new StubHttp((request, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(_files[Path.GetFileName(request.RequestUri!.AbsolutePath)])
        }));
        var package = new LlamaCppPackage(
            "test", "Test", "", "MIT", RuntimeInformation.ProcessArchitecture, [InferenceBackends.Cpu], archives);
        return new LlamaCppPackageManager(
            new FileDownloader(http, new DownloadOptions { GetFreeDiskBytes = _ => long.MaxValue }, NullLogger<FileDownloader>.Instance),
            new LlamaCppOptions { Directory = _directory.Path },
            NullLogger<LlamaCppPackageManager>.Instance,
            [package]);
    }
}
