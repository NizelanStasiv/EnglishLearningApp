namespace EnglishLearningApp.Presentation.Services;

public interface IDialogService
{
    /// <summary>Returns true only when the user selects the primary button.</summary>
    Task<bool> ConfirmAsync(string title, string message, string primaryButtonText);
}
