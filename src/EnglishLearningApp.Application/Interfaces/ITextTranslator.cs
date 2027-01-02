namespace EnglishLearningApp.Application.Interfaces;

public interface ITextTranslator
{
    public const int MaximumLength = 1000;

    /// <summary>A text without letters has nothing to translate.</summary>
    static bool IsTranslatable(string text) => text.Any(char.IsLetter);

    /// <summary>
    /// Translates a word, a phrase or sentences with the running model: a mostly Cyrillic text into English, other
    /// text into Ukrainian. A blank text, a text without letters or longer than <see cref="MaximumLength"/> throws
    /// <see cref="ArgumentException"/>. An expected runtime failure throws
    /// <see cref="Models.ModelRuntimeException"/>.
    /// </summary>
    Task<string> TranslateAsync(string text, CancellationToken cancellationToken = default);
}
