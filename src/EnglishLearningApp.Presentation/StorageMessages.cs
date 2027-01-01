using EnglishLearningApp.Application.Models;

namespace EnglishLearningApp.Presentation;

internal static class StorageMessages
{
    public const string ExercisesNotSaved = "The exercises could not be saved.";
    public const string ProfileNotSaved = "Your exercise settings could not be saved.";
    public const string ProfileNotLoaded = "Your exercise settings could not be loaded.";
    public const string StatisticsNotLoaded = "Your learning data could not be loaded. Open this page again to retry.";

    public static string GetAnswerError(StorageError error) => error switch
    {
        StorageError.ExerciseNotStored => "Your answer could not be saved, because its exercise is not saved.",
        _ => "Your answer could not be saved."
    };
}
