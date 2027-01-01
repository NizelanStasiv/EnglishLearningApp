using EnglishLearningApp.Presentation.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace EnglishLearningApp.Presentation.Views;

public sealed partial class MemorizeView : UserControl
{
    public MemorizeViewModel ViewModel { get; }
    public WordListEditorViewModel Editor { get; }
    public WordListLibrary Library { get; }

    public MemorizeView(MemorizeViewModel viewModel, WordListEditorViewModel editor, WordListLibrary library)
    {
        ViewModel = viewModel;
        Editor = editor;
        Library = library;
        InitializeComponent();
    }

    // Each item has new inputs, so the focus goes to the first one of a new item.
    private void AnswerInput_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox { Tag: true } input)
        {
            input.Focus(FocusState.Programmatic);
        }
    }

    private void AnswerInput_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        // A held key must not go through several items.
        if (e.Key != VirtualKey.Enter || e.KeyStatus.WasKeyDown
            || sender is not TextBox input || ViewModel.Card is not { } card)
        {
            return;
        }

        e.Handled = true;
        if (!card.IsAnswered)
        {
            // Enter does not check a card with an empty input. It goes to that input.
            if (card.Answers.FirstOrDefault(answer => string.IsNullOrWhiteSpace(answer.Text)) is { } empty)
            {
                FindInput(this, empty.InputId)?.Focus(FocusState.Programmatic);
                return;
            }
        }

        ViewModel.ContinueCommand.Execute(null);
    }

    private static TextBox? FindInput(DependencyObject parent, string automationId)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
        {
            var child = VisualTreeHelper.GetChild(parent, index);
            var input = child is TextBox box && AutomationProperties.GetAutomationId(box) == automationId
                ? box
                : FindInput(child, automationId);
            if (input is not null)
            {
                return input;
            }
        }

        return null;
    }

    // The button keeps the focus, so Enter or Space goes to the next item.
    private void Continue_Click(object sender, RoutedEventArgs e) => ViewModel.ContinueCommand.Execute(null);
}
