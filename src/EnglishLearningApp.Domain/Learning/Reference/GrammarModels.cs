using EnglishLearningApp.Domain.Enums;

namespace EnglishLearningApp.Domain.Learning.Reference;

public sealed record LocalizedText(string Ukrainian, string English)
{
    public string Get(ExplanationLanguage language) =>
        language == ExplanationLanguage.English ? English : Ukrainian;
}

public sealed record GrammarCorrection(string Wrong, string Correct);

/// <param name="Forms">Structure lines, for example "Subject + will + verb".</param>
public sealed record GrammarRule(
    string Id,
    string Title,
    LocalizedText Explanation,
    IReadOnlyList<string> Forms,
    IReadOnlyList<string> Examples,
    IReadOnlyList<GrammarCorrection> Mistakes);

/// <param name="TopicId">Id of the <see cref="GrammarTopic"/> that offers practice, or null.</param>
public sealed record GrammarSection(string Id, string Title, string? TopicId, IReadOnlyList<GrammarRule> Rules);
