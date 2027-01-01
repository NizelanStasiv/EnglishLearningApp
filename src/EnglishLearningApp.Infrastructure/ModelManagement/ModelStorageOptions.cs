namespace EnglishLearningApp.Infrastructure.ModelManagement;

internal sealed record ModelStorageOptions
{
    private const string SolutionFileName = "EnglishLearningApp.sln";
    private const string FolderName = "models";

    public required string DefaultFolder { get; init; }

    /// <summary>Used when the default folder is read-only. It is always searched for models.</summary>
    public required string FallbackFolder { get; init; }

    /// <summary>File that stores the folders selected by the user.</summary>
    public required string FolderListPath { get; init; }

    public static ModelStorageOptions Create()
    {
        var fallback = ApplicationDataDirectory.GetPath(FolderName);
        return new ModelStorageOptions
        {
            DefaultFolder = FindDefaultFolder(AppContext.BaseDirectory, fallback),
            FallbackFolder = fallback,
            FolderListPath = ApplicationDataDirectory.GetPath("model-folders.json")
        };
    }

    /// <summary>
    /// Returns "models" in the project folder when the application runs from the source tree,
    /// or "models" next to an installed application.
    /// </summary>
    internal static string FindDefaultFolder(string applicationFolder, string fallback)
    {
        for (var folder = new DirectoryInfo(applicationFolder); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, SolutionFileName)))
            {
                return Path.Combine(folder.FullName, FolderName);
            }
        }

        // A folder such as Program Files does not allow the application to write.
        return CanWrite(applicationFolder) ? Path.Combine(applicationFolder, FolderName) : fallback;
    }

    private static bool CanWrite(string folder)
    {
        try
        {
            using var file = new FileStream(
                Path.Combine(folder, Path.GetRandomFileName()), FileMode.CreateNew, FileAccess.Write, FileShare.None,
                bufferSize: 1, FileOptions.DeleteOnClose);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
