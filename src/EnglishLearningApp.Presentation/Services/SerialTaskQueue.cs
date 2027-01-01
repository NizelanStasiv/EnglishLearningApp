namespace EnglishLearningApp.Presentation.Services;

/// <summary>
/// Runs operations one after another in the order of the calls, so the last change of a setting is saved last.
/// </summary>
public sealed class SerialTaskQueue
{
    private readonly Lock _sync = new();
    private Task _last = Task.CompletedTask;

    /// <summary>
    /// The operation must not need the UI thread, which is blocked while the window closes.
    /// </summary>
    public Task RunAsync(Func<Task> operation)
    {
        lock (_sync)
        {
            var next = RunAfterAsync(_last, operation);
            _last = next;
            return next;
        }
    }

    private static async Task RunAfterAsync(Task previous, Func<Task> operation)
    {
        // The caller of the previous operation handles its failure.
        await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await operation().ConfigureAwait(false);
    }
}
