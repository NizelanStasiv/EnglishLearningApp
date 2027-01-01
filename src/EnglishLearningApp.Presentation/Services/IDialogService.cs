namespace EnglishLearningApp.Presentation.Services;

public interface IDialogService
{
    /// <summary>Returns true only when the user selects the primary button.</summary>
    Task<bool> ConfirmAsync(string title, string message, string primaryButtonText);

    /// <summary>Asks for confirmation and a folder. Returns null when the user cancels.</summary>
    Task<string?> ConfirmWithFolderAsync(string title, string message, string folder, string primaryButtonText);

    /// <summary>Asks where to save a file. Returns null when the user cancels.</summary>
    Task<string?> PickSaveFileAsync(string suggestedFileName, string fileTypeName, string extension);
}
