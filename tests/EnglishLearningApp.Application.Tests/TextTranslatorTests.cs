using EnglishLearningApp.Application.Interfaces;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Application.Services.Translation;
using Xunit;

namespace EnglishLearningApp.Application.Tests;

public class TextTranslatorTests
{
    private readonly FakeModel _model = new();

    private TextTranslator Translator => new(_model.CreateGenerator());

    [Theory]
    [InlineData("apple")]
    [InlineData("look forward to")]
    [InlineData("I was tired. I went home early.\nShe stayed.")]
    public async Task TranslateAsync_EnglishText_ReturnsTrimmedUkrainianTranslation(string text)
    {
        _model.Respond = _ => Translation("  переклад \n");

        var result = await Translator.TranslateAsync($"  {text}\n");

        Assert.Equal("переклад", result);
        var request = Assert.Single(_model.Requests);
        Assert.Contains("Ukrainian", request.Prompt);
        Assert.EndsWith($"Text:\n{text}", request.Prompt);
        Assert.Contains("\"translation\"", request.JsonSchema);
    }

    [Fact]
    public async Task TranslateAsync_WordAndPhrase_UseDifferentPrompts()
    {
        _model.Respond = _ => Translation("переклад");

        await Translator.TranslateAsync("  give  ");
        await Translator.TranslateAsync("give up");

        Assert.Contains("this word", _model.Requests[0].Prompt);
        Assert.Contains("meanings", _model.Requests[0].Prompt);
        Assert.Contains("the whole text", _model.Requests[1].Prompt);
        Assert.DoesNotContain("meanings", _model.Requests[1].Prompt);
    }

    [Theory]
    [InlineData("яблуко", true)]
    [InlineData("Я втомився. Я пішов додому.", true)]
    [InlineData("Слово \"apple\" означає фрукт", true)]
    [InlineData("I really like the word затишок", false)]
    // Exactly half Cyrillic letters is not a majority.
    [InlineData("ab яб", false)]
    public async Task TranslateAsync_MixedText_MajorityOfLettersSelectsTheLanguage(string text, bool toEnglish)
    {
        _model.Respond = _ => Translation(toEnglish ? "translation" : "переклад");

        var result = await Translator.TranslateAsync(text);

        Assert.Equal(toEnglish ? "translation" : "переклад", result);
        var prompt = Assert.Single(_model.Requests).Prompt;
        var task = prompt[..prompt.IndexOf("Text:", StringComparison.Ordinal)];
        Assert.Contains(toEnglish ? "English" : "Ukrainian", task);
        Assert.DoesNotContain(toEnglish ? "Ukrainian" : "English", task);
    }

    [Theory]
    [InlineData("apple", "{\"translation\":\"   \"}")]
    [InlineData("apple", "{\"translation\":\"ябълоко\"}")]
    [InlineData("apple", "{\"translation\":\"яблоко это\"}")]
    [InlineData("apple", "{\"translation\":\"apple\"}")]
    [InlineData("apple", "яблуко")]
    [InlineData("apple", "{\"translation\":null}")]
    [InlineData("apple", "{}")]
    [InlineData("яблуко", "{\"translation\":\"   \"}")]
    [InlineData("яблуко", "{\"translation\":\"яблуко\"}")]
    [InlineData("яблуко", "{\"translation\":\"an яблуко соковите\"}")]
    public async Task TranslateAsync_InvalidResponseThenValid_RetriesAndReturnsValid(string text, string invalid)
    {
        var valid = text == "apple" ? "яблуко" : "apple";
        _model.Respond = _ => _model.Requests.Count == 1 ? invalid : Translation(valid);

        var result = await Translator.TranslateAsync(text);

        Assert.Equal(valid, result);
        Assert.Equal(2, _model.Requests.Count);
        Assert.Contains("Your previous response was invalid", _model.Requests[1].Prompt);
    }

    [Theory]
    [InlineData("apple", "apple")]
    [InlineData("яблуко", "яблуко")]
    public async Task TranslateAsync_AlwaysInvalidResponse_ThrowsInvalidResponse(string text, string translation)
    {
        _model.Respond = _ => Translation(translation);

        var exception = await Assert.ThrowsAsync<ModelRuntimeException>(() => Translator.TranslateAsync(text));

        Assert.Equal(ModelRuntimeError.InvalidResponse, exception.Error);
        Assert.Equal(3, _model.Requests.Count);
    }

    [Theory]
    [InlineData("iPhone", "iPhone")]
    [InlineData("NASA", "nasa")]
    [InlineData("Wi-Fi", "Wi-Fi")]
    public async Task TranslateAsync_NameReturnedUnchanged_IsAcceptedAtOnce(string text, string translation)
    {
        _model.Respond = _ => Translation(translation);

        var result = await Translator.TranslateAsync(text);

        Assert.Equal(translation, result);
        Assert.Single(_model.Requests);
    }

    [Theory]
    [InlineData("cat")]
    [InlineData("London")]
    [InlineData("NASA rocks")]
    public async Task TranslateAsync_OrdinaryTextReturnedUnchanged_ThrowsInvalidResponse(string text)
    {
        _model.Respond = _ => Translation(text);

        var exception = await Assert.ThrowsAsync<ModelRuntimeException>(() => Translator.TranslateAsync(text));

        Assert.Equal(ModelRuntimeError.InvalidResponse, exception.Error);
        Assert.Equal(3, _model.Requests.Count);
    }

    [Theory]
    [InlineData("rain", "дощ, muґa (як іменник)")]
    [InlineData("rain", "дощ, rain")]
    [InlineData("rain", "дощ (іменник)")]
    [InlineData("London", "Лондон, London")]
    public async Task TranslateAsync_WordResponseWithNotes_RetriesAndReturnsValid(string text, string invalid)
    {
        _model.Respond = _ => Translation(_model.Requests.Count == 1 ? invalid : "переклад");

        var result = await Translator.TranslateAsync(text);

        Assert.Equal("переклад", result);
        Assert.Equal(2, _model.Requests.Count);
        Assert.Contains("no Latin letters", _model.Requests[1].Prompt);
    }

    [Theory]
    [InlineData("open the app", "відкрий app (застосунок)")]
    [InlineData("Wi-Fi", "Wi-Fi, вайфай")]
    public async Task TranslateAsync_PhraseOrNameWithLatinLetters_IsAccepted(string text, string translation)
    {
        _model.Respond = _ => Translation(translation);

        var result = await Translator.TranslateAsync(text);

        Assert.Equal(translation, result);
        Assert.Single(_model.Requests);
    }

    [Fact]
    public async Task TranslateAsync_EnglishTranslationQuotesUkrainianWord_IsAccepted()
    {
        const string translation = "The word \"затишок\" means cosiness.";
        _model.Respond = _ => Translation(translation);

        var result = await Translator.TranslateAsync("Слово \"затишок\" означає комфорт.");

        Assert.Equal(translation, result);
        Assert.Single(_model.Requests);
    }

    [Fact]
    public async Task TranslateAsync_MaximumLengthWithSurroundingWhitespace_Translates()
    {
        _model.Respond = _ => Translation("переклад");
        var text = new string('a', ITextTranslator.MaximumLength);

        var result = await Translator.TranslateAsync($"   {text} \r\n ");

        Assert.Equal("переклад", result);
        Assert.EndsWith($"Text:\n{text}", Assert.Single(_model.Requests).Prompt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   \n\t")]
    [InlineData("123 ... !? 45%")]
    public async Task TranslateAsync_NothingToTranslate_ThrowsWithoutModelRequest(string text)
    {
        await Assert.ThrowsAsync<ArgumentException>(() => Translator.TranslateAsync(text));

        Assert.Empty(_model.Requests);
    }

    [Fact]
    public async Task TranslateAsync_LongerThanMaximum_ThrowsWithoutModelRequest()
    {
        var text = new string('a', ITextTranslator.MaximumLength + 1);

        await Assert.ThrowsAsync<ArgumentException>(() => Translator.TranslateAsync(text));

        Assert.Empty(_model.Requests);
    }

    [Fact]
    public async Task TranslateAsync_Null_ThrowsArgumentNullException() =>
        await Assert.ThrowsAsync<ArgumentNullException>(() => Translator.TranslateAsync(null!));

    [Fact]
    public async Task TranslateAsync_Cancelled_ThrowsOperationCanceledException()
    {
        using var source = new CancellationTokenSource();
        source.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Translator.TranslateAsync("apple", source.Token));

        Assert.Empty(_model.Requests);
    }

    [Theory]
    [InlineData(ModelRuntimeError.NotReady)]
    [InlineData(ModelRuntimeError.Busy)]
    public async Task TranslateAsync_RuntimeFailure_PropagatesWithoutRetry(ModelRuntimeError error)
    {
        _model.Respond = _ => throw new ModelRuntimeException(error, "failure");

        var exception = await Assert.ThrowsAsync<ModelRuntimeException>(() => Translator.TranslateAsync("apple"));

        Assert.Equal(error, exception.Error);
        Assert.Single(_model.Requests);
    }

    [Theory]
    [InlineData("a", true)]
    [InlineData("Ї", true)]
    [InlineData("42 cats", true)]
    [InlineData("", false)]
    [InlineData("  ", false)]
    [InlineData("12:30 - 45!", false)]
    public void IsTranslatable_Text_IsTrueOnlyWithLetters(string text, bool expected) =>
        Assert.Equal(expected, ITextTranslator.IsTranslatable(text));

    private static object Translation(string text) => new { translation = text };
}
