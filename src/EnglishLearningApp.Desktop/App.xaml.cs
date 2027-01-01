using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using EnglishLearningApp.Application.Extensions;
using EnglishLearningApp.Infrastructure.Extensions;
using EnglishLearningApp.Presentation;
using EnglishLearningApp.Presentation.Extensions;
using EnglishLearningApp.Presentation.Services;
using EnglishLearningApp.Presentation.Views;

namespace EnglishLearningApp.Desktop;

/// <summary>
/// Application entry point. Configures the DI container and starts the main window.
/// The service provider stays private: other classes get dependencies through constructors.
/// </summary>
public partial class App : Microsoft.UI.Xaml.Application
{
    private readonly IHost _host;

    public App()
    {
        InitializeComponent();

        _host = Host.CreateDefaultBuilder()
            .ConfigureServices((context, services) =>
            {
                services.AddApplicationServices();
                services.AddInfrastructureServices();
                services.AddPresentationServices();

                // Pages (registered here — Desktop is the composition root)
                services.AddTransient<DashboardPage>();
                services.AddTransient<ExercisePage>();
                services.AddTransient<LearningTopicsPage>();
                services.AddTransient<AIModelsPage>();
                services.AddTransient<SettingsPage>();
                services.AddTransient<HardwarePage>();

                services.AddSingleton<MainWindow>();
            })
            .ConfigureLogging(logging =>
            {
                logging.ClearProviders();
                logging.AddDebug();
                logging.SetMinimumLevel(LogLevel.Debug);
                logging.AddFilter("Microsoft.EntityFrameworkCore", LogLevel.Warning);
            })
            .Build();

        UnhandledException += OnUnhandledException;
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        ConfigureNavigation();

        var mainWindow = _host.Services.GetRequiredService<MainWindow>();

        // Disposing the host ends the AI engine process.
        mainWindow.Closed += (_, _) => _host.Dispose();
        mainWindow.Activate();
    }

    private void ConfigureNavigation()
    {
        var pageService = _host.Services.GetRequiredService<PageService>();
        pageService.RegisterPage<DashboardPage>(PageKeys.Dashboard);
        pageService.RegisterPage<ExercisePage>(PageKeys.Exercise);
        pageService.RegisterPage<LearningTopicsPage>(PageKeys.LearningTopics);
        pageService.RegisterPage<AIModelsPage>(PageKeys.AIModels);
        pageService.RegisterPage<SettingsPage>(PageKeys.Settings);
        pageService.RegisterPage<HardwarePage>(PageKeys.Hardware);
    }

    private void OnUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        var logger = _host.Services.GetService<ILoggerFactory>()?.CreateLogger<App>();
        logger?.LogCritical(e.Exception, "Unhandled application exception");
        e.Handled = true;
    }
}
