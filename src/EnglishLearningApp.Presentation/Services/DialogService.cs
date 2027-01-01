using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

namespace EnglishLearningApp.Presentation.Services;

public sealed class DialogService : IDialogService
{
    private FrameworkElement? _root;
    private bool _isOpen;

    /// <summary>Sets the window content that hosts the dialogs.</summary>
    public void Initialize(FrameworkElement root) => _root = root;

    public Task<bool> ConfirmAsync(string title, string message, string primaryButtonText) =>
        ShowAsync(title, CreateText(message), primaryButtonText);

    public async Task<string?> ConfirmWithFolderAsync(
        string title, string message, string folder, string primaryButtonText)
    {
        var folderText = CreateText(folder);
        AutomationProperties.SetAutomationId(folderText, "SelectedFolder");
        var changeButton = new Button { Content = "Change folder" };
        changeButton.Click += async (_, _) =>
        {
            changeButton.IsEnabled = false;
            try
            {
                folderText.Text = await PickFolderAsync() ?? folderText.Text;
            }
            finally
            {
                changeButton.IsEnabled = true;
            }
        };

        var content = new StackPanel { Spacing = 8 };
        content.Children.Add(CreateText(message));
        content.Children.Add(CreateText("Save to:"));
        content.Children.Add(folderText);
        content.Children.Add(changeButton);
        return await ShowAsync(title, content, primaryButtonText) ? folderText.Text : null;
    }

    public async Task<string?> PickSaveFileAsync(string suggestedFileName, string fileTypeName, string extension)
    {
        if (_root?.XamlRoot is null)
        {
            return null;
        }

        var picker = new FileSavePicker(_root.XamlRoot.ContentIslandEnvironment.AppWindowId)
        {
            SuggestedFileName = suggestedFileName,
            DefaultFileExtension = extension
        };
        picker.FileTypeChoices.Add(fileTypeName, [extension]);
        var result = await picker.PickSaveFileAsync();
        return result?.Path;
    }

    private async Task<string?> PickFolderAsync()
    {
        var windowId = _root!.XamlRoot.ContentIslandEnvironment.AppWindowId;
        var result = await new FolderPicker(windowId).PickSingleFolderAsync();
        return result?.Path;
    }

    private async Task<bool> ShowAsync(string title, UIElement content, string primaryButtonText)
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
                // A dialog does not get the theme of the window content by itself.
                RequestedTheme = _root.RequestedTheme,
                Title = title,
                Content = content,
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

    private static TextBlock CreateText(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap };
}
