using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using EnglishLearningApp.Presentation;
using EnglishLearningApp.Presentation.Services;

namespace EnglishLearningApp.Desktop;

/// <summary>
/// Main application window. Contains the NavigationView shell and content frame.
/// </summary>
public sealed partial class MainWindow : Window
{
    private readonly INavigationService _navigationService;

    public MainWindow(INavigationService navigationService, DialogService dialogService)
    {
        InitializeComponent();

        _navigationService = navigationService;
        dialogService.Initialize(RootGrid);

        if (_navigationService is NavigationService navService)
        {
            navService.Initialize(ContentFrame);
        }

        NavigationViewControl.SelectedItem = DashboardItem;
        _navigationService.NavigateTo(PageKeys.Dashboard);
    }

    private void NavigationView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is NavigationViewItem item && item.Tag is string pageKey)
        {
            _navigationService.NavigateTo(pageKey);
        }
    }
}
