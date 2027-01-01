namespace EnglishLearningApp.Infrastructure;

internal static class ApplicationDataDirectory
{
    public static string GetPath(string name) => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EnglishLearningApp", name);
}
