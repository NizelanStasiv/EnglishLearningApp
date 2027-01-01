using EnglishLearningApp.Domain.Learning.Reference;

namespace EnglishLearningApp.Domain.Memorization.Lists;

/// <summary>Lists that the application contains. A key of an item never changes, because progress uses it.</summary>
public static partial class BuiltInLists
{
    private static readonly Lazy<IReadOnlyList<MemorizationList>> Lists = new(() =>
    [
        IrregularVerbs(),
        RegularVerbs(),
        VerbPatterns(),
        DependentPrepositions(),
        IrregularPlurals(),
        IrregularComparatives()
    ]);

    public static IReadOnlyList<MemorizationList> All => Lists.Value;

    public static MemorizationList? Find(string id) => All.FirstOrDefault(list => list.Id == id);

    private static MemorizationList CreateList(
        string id, string title, string ukrainian, string english, IEnumerable<MemorizationItem> items) =>
        new(id, title, new LocalizedText(ukrainian, english), items.ToList());

    /// <summary>Splits rows of "a|b|c" lines.</summary>
    private static IEnumerable<string[]> Rows(string table) => table
        .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(line => line.Split('|'));

    /// <summary>A cell can hold alternatives: "got/gotten".</summary>
    private static AnswerPart Part(string label, string cell, params string[] alsoAccepted) =>
        new(label, cell.Split('/')) { AlsoAccepted = alsoAccepted };
}
