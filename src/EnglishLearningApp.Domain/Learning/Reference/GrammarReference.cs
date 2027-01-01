namespace EnglishLearningApp.Domain.Learning.Reference;

/// <summary>The built-in grammar reference from A1 to C1. Each group of sections has its own file.</summary>
public static partial class GrammarReference
{
    private static readonly Lazy<IReadOnlyList<GrammarSection>> AllSections = new(() =>
    [
        .. TenseSections(),
        .. QuestionSections(),
        .. NounSections(),
        .. DescriptionSections(),
        .. ModalSections(),
        .. VoiceSections(),
        .. ClauseSections(),
        .. SentenceSections(),
        .. SpellingSections()
    ]);

    public static IReadOnlyList<GrammarSection> Sections => AllSections.Value;

    private static GrammarRule Rule(
        string id,
        string title,
        string ukrainian,
        string english,
        string[] forms,
        string[] examples,
        params (string Wrong, string Correct)[] mistakes) =>
        new(id, title, new LocalizedText(ukrainian, english), forms, examples,
            mistakes.Select(mistake => new GrammarCorrection(mistake.Wrong, mistake.Correct)).ToArray());
}
