using System.ComponentModel;
using EnglishLearningApp.Presentation.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EnglishLearningApp.Presentation.Views;

public sealed partial class ExercisePage : Page
{
    private readonly PracticeModeState _state;
    private readonly ExerciseViewModel _grammar;
    private readonly MemorizeViewModel _memorize;
    private readonly WordsInUseViewModel _words;
    private readonly WordListEditorViewModel _editor;
    private readonly WordListLibrary _library;
    private readonly WordListEditorView _editorView;

    public ModelShortcutViewModel Model { get; }

    public ExercisePage(
        PracticeModeState state,
        ModelShortcutViewModel model,
        ExerciseViewModel grammar,
        MemorizeViewModel memorize,
        WordsInUseViewModel words,
        WordListEditorViewModel editor,
        WordListLibrary library,
        SelectionTranslationViewModel translation)
    {
        _state = state;
        Model = model;
        _grammar = grammar;
        _memorize = memorize;
        _words = words;
        _editor = editor;
        _library = library;
        InitializeComponent();
        SelectionTranslationPopup.Attach(this, translation);

        _editorView = new WordListEditorView(editor);
        EditorHost.Content = _editorView;
        ModeSelector.SelectedItem = ModeSelector.Items[(int)state.Mode];
        ShowMode();

        // The view models live longer than this page.
        Loaded += (_, _) =>
        {
            _editor.PropertyChanged += OnEditorChanged;
            _editor.ShowRequested += _editorView.Show;
            Model.PropertyChanged += OnModelChanged;
            Model.LoadCommand.Execute(null);
            _grammar.LoadCommand.Execute(null);
            ShowEditor();
            ShowModelNotice();
        };
        Unloaded += (_, _) =>
        {
            _editor.PropertyChanged -= OnEditorChanged;
            _editor.ShowRequested -= _editorView.Show;
            Model.PropertyChanged -= OnModelChanged;
        };
    }

    private void ModeSelector_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        var index = sender.Items.IndexOf(sender.SelectedItem);
        if (index >= 0 && _state.Mode != (ExerciseMode)index)
        {
            _state.Mode = (ExerciseMode)index;
            ShowMode();
        }
    }

    private void OnEditorChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(WordListEditorViewModel.IsOpen))
        {
            ShowEditor();
        }
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e) => ShowModelNotice();

    // Without a notice, the panel must not add its spacing above the card. Memorization needs no model.
    private void ShowModelNotice() => ModelNotice.Visibility =
        GetVisibility(_state.Mode != ExerciseMode.Memorize && (Model.NeedsModel || Model.HasMessage));

    /// <summary>Creates the content of a mode at its first use.</summary>
    private void ShowMode()
    {
        var mode = _state.Mode;
        switch (mode)
        {
            case ExerciseMode.Grammar:
                GrammarHost.Content ??= new GrammarExerciseView(_grammar);
                break;
            case ExerciseMode.Memorize:
                MemorizeHost.Content ??= new MemorizeView(_memorize, _editor, _library);
                _memorize.LoadCommand.Execute(null);
                break;
            default:
                WordsHost.Content ??= new WordsInUseView(_words, _editor, _library);
                _words.LoadCommand.Execute(null);
                break;
        }

        GrammarHost.Visibility = GetVisibility(mode == ExerciseMode.Grammar);
        MemorizeHost.Visibility = GetVisibility(mode == ExerciseMode.Memorize);
        WordsHost.Visibility = GetVisibility(mode == ExerciseMode.WordsInUse);
        ShowModelNotice();
        ShowEditor();
    }

    private void ShowEditor() =>
        EditorHost.Visibility = GetVisibility(_editor.IsOpen && _state.Mode != ExerciseMode.Grammar);

    private static Visibility GetVisibility(bool isVisible) => isVisible ? Visibility.Visible : Visibility.Collapsed;
}
