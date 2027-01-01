using EnglishLearningApp.Presentation.ViewModels;
using Microsoft.UI.Xaml.Controls;

namespace EnglishLearningApp.Presentation.Views;

public sealed partial class GrammarExerciseView : UserControl
{
    public ExerciseViewModel ViewModel { get; }

    public GrammarExerciseView(ExerciseViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        SetHost.Content = new ExerciseSetView(viewModel.Set);
    }
}
