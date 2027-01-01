using EnglishLearningApp.Presentation.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EnglishLearningApp.Presentation.Views;

public sealed partial class WordListEditorView : UserControl
{
    private bool _isShowPending;

    public WordListEditorViewModel ViewModel { get; }

    public WordListEditorView(WordListEditorViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        // At the first opening, the view is not in the visual tree or has no size yet.
        Loaded += (_, _) => QueueShow();
        SizeChanged += (_, _) => QueueShow();
    }

    /// <summary>Scrolls to the editor, which is below the mode content, and focuses the name.</summary>
    public void Show()
    {
        _isShowPending = true;
        QueueShow();
    }

    private void QueueShow()
    {
        if (_isShowPending)
        {
            DispatcherQueue.TryEnqueue(ShowPending);
        }
    }

    private void ShowPending()
    {
        if (!_isShowPending || !IsLoaded)
        {
            return;
        }

        UpdateLayout();
        if (NameBox.Focus(FocusState.Programmatic))
        {
            _isShowPending = false;
            StartBringIntoView(new BringIntoViewOptions { VerticalAlignmentRatio = 0 });
        }
    }
}
