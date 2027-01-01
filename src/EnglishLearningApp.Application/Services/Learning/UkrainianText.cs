using EnglishLearningApp.Domain.Learning;

namespace EnglishLearningApp.Application.Services.Learning;

internal static class UkrainianText
{
    public static bool IsValid(string? text) =>
        text is not null && AnswerText.HasCyrillic(text) && !AnswerText.HasRussianLetters(text);
}
