namespace EnglishLearningApp.Domain.Learning;

public enum TenseTime
{
    Present,
    Past,
    Future
}

/// <summary>One of the twelve English tenses. The id is stored, so it does not change.</summary>
public sealed record GrammarTense(string Id, string Name, TenseTime Time, bool IsPerfect, bool IsContinuous)
{
    public static GrammarTense PresentSimple { get; } = Create(TenseTime.Present, false, false);
    public static GrammarTense PresentContinuous { get; } = Create(TenseTime.Present, false, true);
    public static GrammarTense PresentPerfect { get; } = Create(TenseTime.Present, true, false);
    public static GrammarTense PresentPerfectContinuous { get; } = Create(TenseTime.Present, true, true);
    public static GrammarTense PastSimple { get; } = Create(TenseTime.Past, false, false);
    public static GrammarTense PastContinuous { get; } = Create(TenseTime.Past, false, true);
    public static GrammarTense PastPerfect { get; } = Create(TenseTime.Past, true, false);
    public static GrammarTense PastPerfectContinuous { get; } = Create(TenseTime.Past, true, true);
    public static GrammarTense FutureSimple { get; } = Create(TenseTime.Future, false, false);
    public static GrammarTense FutureContinuous { get; } = Create(TenseTime.Future, false, true);
    public static GrammarTense FuturePerfect { get; } = Create(TenseTime.Future, true, false);
    public static GrammarTense FuturePerfectContinuous { get; } = Create(TenseTime.Future, true, true);

    public static IReadOnlyList<GrammarTense> All { get; } =
    [
        PresentSimple, PresentContinuous, PresentPerfect, PresentPerfectContinuous,
        PastSimple, PastContinuous, PastPerfect, PastPerfectContinuous,
        FutureSimple, FutureContinuous, FuturePerfect, FuturePerfectContinuous
    ];

    private static GrammarTense Create(TenseTime time, bool isPerfect, bool isContinuous)
    {
        var aspect = (isPerfect, isContinuous) switch
        {
            (false, false) => "Simple",
            (false, true) => "Continuous",
            (true, false) => "Perfect",
            _ => "Perfect Continuous"
        };
        var name = $"{time} {aspect}";
        return new GrammarTense(
            name.ToLowerInvariant().Replace(' ', '-'), name, time, isPerfect, isContinuous);
    }
}
