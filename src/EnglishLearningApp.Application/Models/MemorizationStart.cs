using EnglishLearningApp.Application.Services.Memorization;
using EnglishLearningApp.Domain.Memorization;

namespace EnglishLearningApp.Application.Models;

/// <param name="Session">Null when there is nothing to do. Then <see cref="Status"/> tells the next due time.</param>
public sealed record MemorizationStart(MemorizationSession? Session, MemorizationStatus Status);
