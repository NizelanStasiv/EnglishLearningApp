using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using EnglishLearningApp.Presentation;
using EnglishLearningApp.Presentation.Services;

namespace EnglishLearningApp.Desktop;

/// <summary>
/// Main application window. Contains the NavigationView shell and content frame.
/// </summary>
public sealed partial class MainWindow : Window
{
    // Effective pixels. The pages are laid out for at least this size.
    private const int MinimumWidth = 500;
    private const int MinimumHeight = 500;

    private readonly INavigationService _navigationService;

    public MainWindow(INavigationService navigationService, DialogService dialogService, ThemeService themeService)
    {
        InitializeComponent();

        _navigationService = navigationService;
        dialogService.Initialize(RootGrid);
        themeService.Initialize(this, RootGrid);
        RootGrid.Loaded += OnRootLoaded;
        _navigationService.Navigated += OnNavigated;

        if (_navigationService is NavigationService navService)
        {
            navService.Initialize(ContentFrame);
        }

        NavigationViewControl.SelectedItem = DashboardItem;
        _navigationService.NavigateTo(PageKeys.Dashboard);
    }

    private void OnRootLoaded(object sender, RoutedEventArgs e)
    {
        RootGrid.Loaded -= OnRootLoaded;
        SetMinimumSize();
        // The scale changes when the window moves to another screen.
        RootGrid.XamlRoot.Changed += (_, _) => SetMinimumSize();
    }

    private void SetMinimumSize()
    {
        if (AppWindow.Presenter is OverlappedPresenter presenter && RootGrid.XamlRoot is { } root)
        {
            // The presenter uses physical pixels.
            presenter.PreferredMinimumWidth = (int)(MinimumWidth * root.RasterizationScale);
            presenter.PreferredMinimumHeight = (int)(MinimumHeight * root.RasterizationScale);
        }
    }

    // A page can also open from code, so the menu must follow.
    private void OnNavigated(object? sender, string pageKey)
    {
        var item = NavigationViewControl.MenuItems.Concat(NavigationViewControl.FooterMenuItems)
            .OfType<NavigationViewItem>()
            .FirstOrDefault(menuItem => pageKey.Equals(menuItem.Tag));
        if (item is not null && !ReferenceEquals(NavigationViewControl.SelectedItem, item))
        {
            // The selection event navigates to the current page, which does nothing.
            NavigationViewControl.SelectedItem = item;

            // A selection in the menu is already set here, so this page opened from code.
            if (ContentFrame.Content is FrameworkElement page)
            {
                page.Loaded += OnPageOpenedFromCode;
            }
        }
    }

    // The control that opened the page is gone, and the focus would go to the menu button.
    private void OnPageOpenedFromCode(object sender, RoutedEventArgs e)
    {
        var page = (FrameworkElement)sender;
        page.Loaded -= OnPageOpenedFromCode;

        // Low priority lets the page focus an input first.
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            if (ReferenceEquals(ContentFrame.Content, page)
                && !IsInside(FocusManager.GetFocusedElement(page.XamlRoot) as DependencyObject, page)
                && FocusManager.FindFirstFocusableElement(page) is UIElement first)
            {
                first.Focus(FocusState.Programmatic);
            }
        });
    }

    private static bool IsInside(DependencyObject? element, DependencyObject parent)
    {
        while (element is not null && !ReferenceEquals(element, parent))
        {
            element = VisualTreeHelper.GetParent(element);
        }

        return element is not null;
    }

    private void NavigationView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.SelectedItem is NavigationViewItem item && item.Tag is string pageKey)
        {
            _navigationService.NavigateTo(pageKey);
        }
    }
}
