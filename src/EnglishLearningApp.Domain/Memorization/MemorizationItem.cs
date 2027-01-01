namespace EnglishLearningApp.Domain.Memorization;

/// <summary>One expected answer of a memorization item.</summary>
/// <param name="Label">What the user must type, for example "Past simple".</param>
/// <param name="Forms">Correct forms that the application shows. The first is the main one. Never empty.</param>
public sealed record AnswerPart(string Label, IReadOnlyList<string> Forms)
{
    /// <summary>Forms that are correct too, but that the application does not show.</summary>
    public IReadOnlyList<string> AlsoAccepted { get; init; } = [];

    public string DisplayText => string.Join(" / ", Forms);
}

/// <summary>One thing to memorize, from a built-in list or from a word list of the user.</summary>
/// <param name="Key">
/// Identifies the progress of the item. It never depends on the position of the item in its list.
/// </param>
public sealed record MemorizationItem(string Key, string Prompt, IReadOnlyList<AnswerPart> Parts)
{
    /// <summary>Ukrainian meaning of an English prompt, or null when the prompt is the translation.</summary>
    public string? Translation { get; init; }

    /// <summary>Heading inside a list, or null.</summary>
    public string? Group { get; init; }
}
