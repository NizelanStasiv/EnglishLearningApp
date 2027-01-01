namespace EnglishLearningApp.Domain.Learning;

public sealed record GrammarTopic(string Id, string Name)
{
    public static IReadOnlyList<GrammarTopic> All { get; } =
    [
        new("present-tenses", "Present tenses"),
        new("past-tenses", "Past tenses"),
        new("present-perfect-past-simple", "Present Perfect and Past Simple"),
        new("future-forms", "Future forms"),
        new("vocabulary", "Vocabulary"),
        new("sentence-structure", "Sentence structure"),
        new("articles", "Articles"),
        new("prepositions", "Prepositions"),
        new("modal-verbs", "Modal verbs"),
        new("conditionals", "Conditionals"),
        new("passive-voice", "Passive voice"),
        new("reported-speech", "Reported speech")
    ];
}
