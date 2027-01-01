using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Domain.Enums;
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

    // The uninstaller looks for this mutex to see that the app runs. It does not limit the app to one instance.
    // Windows releases it when the process ends. The name is also in installer/EnglishLearningApp.iss.
    private readonly Mutex _runningMutex = new(false, "EnglishLearningApp.Desktop.Running");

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
                services.AddTransient<GrammarPage>();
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

        var closing = new CancellationTokenSource();

        // Disposing the host ends the AI engine process.
        mainWindow.Closed += (_, _) =>
        {
            closing.Cancel();
            _host.Dispose();
        };
        mainWindow.Activate();

        // It handles every error.
        _ = ApplyStartupSettingsAsync(closing.Token);
    }

    /// <summary>Applies the theme, then starts the selected model if the user asked for it.</summary>
    private async Task ApplyStartupSettingsAsync(CancellationToken cancellationToken)
    {
        var services = _host.Services;
        var logger = services.GetRequiredService<ILogger<App>>();
        try
        {
            var settings = await services.GetRequiredService<ISettingsStore>().GetUserSettingsAsync(cancellationToken);
            services.GetRequiredService<ThemeService>().Apply(settings.Theme);
            if (!settings.StartModelOnLaunch || settings.SelectedModelId is not { } modelId)
            {
                return;
            }

            var modelManager = services.GetRequiredService<IModelManager>();
            var runtimeManager = services.GetRequiredService<IModelRuntimeManager>();

            // A start can do long work before its first await.
            await Task.Run(
                async () =>
                {
                    // A model that the user started meanwhile stays.
                    if (await modelManager.IsModelInstalledAsync(modelId, cancellationToken)
                        && runtimeManager.Status.State == RuntimeState.NotInitialized)
                    {
                        await runtimeManager.StartAsync(modelId, cancellationToken);
                    }
                },
                cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // The window closed, or the user stopped the model.
        }
        catch (Exception exception)
        {
            // A failed start also shows in the runtime status.
            logger.LogError(exception, "The startup settings could not be applied");
        }
    }

    private void ConfigureNavigation()
    {
        var pageService = _host.Services.GetRequiredService<PageService>();
        pageService.RegisterPage<DashboardPage>(PageKeys.Dashboard);
        pageService.RegisterPage<ExercisePage>(PageKeys.Exercise);
        pageService.RegisterPage<GrammarPage>(PageKeys.Grammar);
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
