using EnglishLearningApp.Domain.Memorization;
using EnglishLearningApp.Presentation.ViewModels;
using Microsoft.UI.Xaml.Controls;

namespace EnglishLearningApp.Presentation.Views;

public sealed partial class WordsInUseView : UserControl
{
    public WordsInUseViewModel ViewModel { get; }
    public WordListEditorViewModel Editor { get; }
    public WordListLibrary Library { get; }

    public WordsInUseView(WordsInUseViewModel viewModel, WordListEditorViewModel editor, WordListLibrary library)
    {
        ViewModel = viewModel;
        Editor = editor;
        Library = library;
        InitializeComponent();
        SetHost.Content = new ExerciseSetView(viewModel.Set);
    }

    public static bool HasList(WordList? list) => list is not null;
}
