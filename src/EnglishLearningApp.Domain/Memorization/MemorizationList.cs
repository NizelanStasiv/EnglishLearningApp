using EnglishLearningApp.Domain.Learning.Reference;

namespace EnglishLearningApp.Domain.Memorization;

/// <summary>A built-in list.</summary>
public sealed record MemorizationList(
    string Id, string Title, LocalizedText Description, IReadOnlyList<MemorizationItem> Items);
