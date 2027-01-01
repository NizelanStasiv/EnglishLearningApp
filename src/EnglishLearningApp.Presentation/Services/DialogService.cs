using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EnglishLearningApp.Presentation.Services;

public sealed class DialogService : IDialogService
{
    private FrameworkElement? _root;
    private bool _isOpen;

    /// <summary>Sets the window content that hosts the dialogs.</summary>
    public void Initialize(FrameworkElement root) => _root = root;

    public async Task<bool> ConfirmAsync(string title, string message, string primaryButtonText)
    {
        // WinUI allows only one open ContentDialog for each window.
        if (_root?.XamlRoot is null || _isOpen)
        {
            return false;
        }

        _isOpen = true;
        try
        {
            var dialog = new ContentDialog
            {
                XamlRoot = _root.XamlRoot,
                Title = title,
                Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap },
                PrimaryButtonText = primaryButtonText,
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Close
            };
            return await dialog.ShowAsync() == ContentDialogResult.Primary;
        }
        finally
        {
            _isOpen = false;
        }
    }
}
