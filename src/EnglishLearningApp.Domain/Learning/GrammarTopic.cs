namespace EnglishLearningApp.Domain.Learning;

public sealed record GrammarTopic(string Id, string Name)
{
    public const string ToBeId = "to-be";
    public const string DoId = "do";

    // Declared before the topics, because the static initializers run in this order.
    private static readonly GrammarTense[] CommonTenses =
    [
        GrammarTense.PresentSimple, GrammarTense.PresentContinuous, GrammarTense.PresentPerfect,
        GrammarTense.PastSimple, GrammarTense.PastContinuous, GrammarTense.PastPerfect, GrammarTense.FutureSimple
    ];

    /// <summary>The topic of exercises that practise words of the user.</summary>
    public static GrammarTopic Vocabulary { get; } =
        new("vocabulary", "Vocabulary") { SupportedTenses = CommonTenses };

    public static IReadOnlyList<GrammarTopic> All { get; } =
    [
        new("present-tenses", "Present tenses") { SupportedTenses = GetTenses(TenseTime.Present) },
        new("past-tenses", "Past tenses") { SupportedTenses = GetTenses(TenseTime.Past) },
        new("present-perfect-past-simple", "Present Perfect and Past Simple")
        {
            SupportedTenses = [GrammarTense.PresentPerfect, GrammarTense.PastSimple]
        },
        new("future-forms", "Future forms") { SupportedTenses = GetTenses(TenseTime.Future) },
        Vocabulary,
        new("sentence-structure", "Sentence structure") { SupportedTenses = CommonTenses },
        new("articles", "Articles") { SupportedTenses = CommonTenses },
        new("prepositions", "Prepositions") { SupportedTenses = CommonTenses },
        // A free tense does not fit the rules of these topics.
        new("modal-verbs", "Modal verbs"),
        new("conditionals", "Conditionals"),
        new("passive-voice", "Passive voice") { SupportedTenses = CommonTenses },
        new("reported-speech", "Reported speech"),
        new(ToBeId, "Forms of \"to be\"")
        {
            SupportedTenses =
            [
                GrammarTense.PresentSimple, GrammarTense.PresentContinuous, GrammarTense.PresentPerfect,
                GrammarTense.PastSimple, GrammarTense.PastContinuous, GrammarTense.PastPerfect,
                GrammarTense.FutureSimple, GrammarTense.FuturePerfect
            ]
        },
        new(DoId, "Forms of \"do\"") { SupportedTenses = GrammarTense.All }
    ];

    /// <summary>The tenses that an exercise of this topic can have. Empty when the topic decides the tense.</summary>
    public IReadOnlyList<GrammarTense> SupportedTenses { get; private init; } = [];

    private static GrammarTense[] GetTenses(TenseTime time) =>
        GrammarTense.All.Where(tense => tense.Time == time).ToArray();
}
