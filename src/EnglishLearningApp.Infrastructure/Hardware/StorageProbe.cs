namespace EnglishLearningApp.Infrastructure.Hardware;

/// <summary>Reads the drive that holds the user's local application data.</summary>
internal sealed class StorageProbe : IStorageProbe
{
    public StorageReading Read()
    {
        var dataPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var root = Path.GetPathRoot(dataPath);
        if (string.IsNullOrEmpty(root))
        {
            throw new InvalidOperationException("The local application data folder has no drive.");
        }

        var drive = new DriveInfo(root);
        return new StorageReading(drive.Name, drive.TotalSize, drive.AvailableFreeSpace);
    }
}
