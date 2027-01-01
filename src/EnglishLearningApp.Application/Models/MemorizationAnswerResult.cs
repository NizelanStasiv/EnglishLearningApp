using EnglishLearningApp.Domain.Memorization;

namespace EnglishLearningApp.Application.Models;

/// <param name="Progress">The new state of the item, which the caller saves.</param>
public sealed record MemorizationAnswerResult(
    MemorizationItem Item, MemorizationCheck Check, ItemProgress Progress);
