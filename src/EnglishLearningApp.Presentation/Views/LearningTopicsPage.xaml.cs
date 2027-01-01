using EnglishLearningApp.Presentation.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace EnglishLearningApp.Presentation.Views;

public sealed partial class LearningTopicsPage : Page
{
    public LearningTopicsViewModel ViewModel { get; }

    public LearningTopicsPage(LearningTopicsViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        Loaded += (_, _) => ViewModel.LoadCommand.Execute(null);
    }

    // The items of a menu flyout cannot be bound to a list in XAML.
    private void PracticeButton_Loaded(object sender, RoutedEventArgs e)
    {
        if (sender is not DropDownButton { Tag: string topicId, Flyout: null } button)
        {
            return;
        }

        var menu = new MenuFlyout { Placement = FlyoutPlacementMode.BottomEdgeAlignedRight };
        foreach (var type in ViewModel.Types)
        {
            var item = new MenuFlyoutItem
            {
                Text = type.Name,
                Command = ViewModel.PracticeCommand,
                CommandParameter = new PracticeRequest(topicId, type.Type)
            };
            AutomationProperties.SetAutomationId(item, $"Practice-{topicId}-{type.Type}");
            menu.Items.Add(item);
        }

        button.Flyout = menu;
    }
}
