using EnglishLearningApp.Presentation.ViewModels;
using Microsoft.UI.Xaml.Controls;

namespace EnglishLearningApp.Presentation.Views;

public sealed partial class SelectionTranslationView : UserControl
{
    public SelectionTranslationViewModel ViewModel { get; }

    public SelectionTranslationView(SelectionTranslationViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }

    /// <summary>The view model lives longer than this view.</summary>
    public void Detach() => Bindings.StopTracking();
}
