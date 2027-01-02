using CommunityToolkit.Mvvm.ComponentModel;
using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Presentation.ViewModels;

/// <summary>
/// Translation of the selected text. One instance serves all pages, because the model runs one request at a time.
/// Call it on the UI thread.
/// </summary>
public partial class SelectionTranslationViewModel(
    ITextTranslator translator, ILogger<SelectionTranslationViewModel> logger) : ObservableObject
{
    private CancellationTokenSource? _cancellation; // Of the newest request, until it ends.
    private Task _last = Task.CompletedTask; // Ends when every started request has ended. It never fails.

    [ObservableProperty]
    public partial string SourceText { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTranslation))]
    public partial string Translation { get; private set; } = string.Empty;

    public bool HasTranslation => Translation.Length > 0;

    [ObservableProperty]
    public partial bool IsTranslating { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    public partial string Message { get; private set; } = string.Empty;

    public bool HasMessage => Message.Length > 0;

    /// <summary>
    /// Cancels the previous request, waits until it has ended and then translates. It handles every error, so the
    /// caller does not have to wait for it.
    /// </summary>
    public async Task TranslateAsync(string text)
    {
        Cancel();
        SourceText = text.Trim();
        Translation = string.Empty;
        Message = string.Empty;
        if (SourceText.Length > ITextTranslator.MaximumLength)
        {
            Message = $"The selected text is too long. Select at most {ITextTranslator.MaximumLength} characters.";
            return;
        }

        var source = SourceText;
        using var cancellation = new CancellationTokenSource();
        var token = cancellation.Token;
        var previous = _last;
        var ended = new TaskCompletionSource();
        _last = ended.Task;
        _cancellation = cancellation;
        IsTranslating = true;
        try
        {
            // The runtime rejects a request while the cancelled one still runs.
            await previous;
            token.ThrowIfCancellationRequested();
            var translation = await translator.TranslateAsync(source, token);
            if (!token.IsCancellationRequested)
            {
                Translation = translation;
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // A newer selection or a closed popup needs no message.
        }
        catch (Exception exception)
        {
            // No running model and a busy model are normal states.
            var level = exception is ModelRuntimeException
            {
                Error: ModelRuntimeError.NotReady or ModelRuntimeError.Busy
            }
                ? LogLevel.Information
                : LogLevel.Error;
            logger.Log(level, exception, "The selected text could not be translated");
            if (!token.IsCancellationRequested)
            {
                Message = GetMessage(exception);
            }
        }
        finally
        {
            if (_cancellation == cancellation)
            {
                _cancellation = null;
                IsTranslating = false;
            }

            ended.SetResult();
        }
    }

    public void Cancel()
    {
        var cancellation = _cancellation;
        _cancellation = null;
        IsTranslating = false;
        cancellation?.Cancel();
    }

    private static string GetMessage(Exception exception) => exception switch
    {
        ModelRuntimeException { Error: ModelRuntimeError.NotReady } =>
            "To translate, run a model on the AI Models page.",
        ModelRuntimeException failure => RuntimeMessages.GetError(failure.Error),
        _ => "The text could not be translated. Try again."
    };
}
