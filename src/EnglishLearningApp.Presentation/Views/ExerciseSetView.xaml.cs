using EnglishLearningApp.Presentation.ViewModels;
using Microsoft.UI.Xaml.Controls;

namespace EnglishLearningApp.Presentation.Views;

public sealed partial class ExerciseSetView : UserControl
{
    public ExerciseSetViewModel ViewModel { get; }

    public ExerciseSetView(ExerciseSetViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
    }
}
