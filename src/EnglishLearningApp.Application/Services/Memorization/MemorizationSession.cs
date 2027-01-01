using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Memorization;

namespace EnglishLearningApp.Application.Services.Memorization;

/// <summary>
/// The queue of one session. An item with a wrong answer comes again after some other items, until the answer is
/// correct. It is not thread-safe.
/// </summary>
public sealed class MemorizationSession
{
    private const int RepeatDistance = 3;

    private readonly List<MemorizationItem> _queue;
    private readonly Dictionary<string, ItemProgress> _progress;
    private readonly TimeProvider _timeProvider;

    public MemorizationSession(
        IReadOnlyList<MemorizationItem> items,
        IReadOnlyDictionary<string, ItemProgress> progress,
        TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(progress);

        _queue = [.. items];
        _progress = new Dictionary<string, ItemProgress>(progress);
        _timeProvider = timeProvider;
        TotalCount = _queue.Count;
    }

    /// <summary>Null when the session is finished.</summary>
    public MemorizationItem? Current => _queue.Count > 0 ? _queue[0] : null;

    public int TotalCount { get; }

    /// <summary>Items that got a correct answer.</summary>
    public int CompletedCount => TotalCount - _queue.Count;

    public int WrongAnswerCount { get; private set; }

    /// <summary>Checks the answers for <see cref="Current"/> and moves to the next item.</summary>
    public MemorizationAnswerResult Answer(IReadOnlyList<string> answers)
    {
        var item = Current ?? throw new InvalidOperationException("The session is finished.");
        var check = MemorizationAnswer.Check(item, answers);
        var progress = ReviewSchedule.Apply(
            _progress.GetValueOrDefault(item.Key),
            item.Key,
            check.IsCorrect,
            _timeProvider.GetUtcNow(),
            _timeProvider.LocalTimeZone);
        _progress[item.Key] = progress;

        _queue.RemoveAt(0);
        if (!check.IsCorrect)
        {
            WrongAnswerCount++;
            _queue.Insert(Math.Min(RepeatDistance, _queue.Count), item);
        }

        return new MemorizationAnswerResult(item, check, progress);
    }
}
