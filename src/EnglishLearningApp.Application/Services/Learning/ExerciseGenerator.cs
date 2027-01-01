using System.Text.RegularExpressions;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Application.Services.Learning;

/// <summary>
/// Generates exercises in rounds. Each exercise must pass the domain rules and a second, independent check by the model.
/// </summary>
public sealed partial class ExerciseGenerator(StructuredGenerator generator, ILogger<ExerciseGenerator> logger)
{
    private const int MaximumRounds = 4;

    public async Task<ExerciseGenerationResult> GenerateAsync(
        ExerciseGenerationRequest request, ExplanationLanguage language, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(request.Count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(request.Count, ExerciseGenerationRequest.MaximumCount);

        var accepted = new List<Exercise>();
        var usedTexts = new List<string>();
        for (var round = 1; round <= MaximumRounds && accepted.Count < request.Count; round++)
        {
            try
            {
                var candidates = await CreateCandidatesAsync(
                    request, request.Count - accepted.Count, usedTexts, language, cancellationToken)
                    .ConfigureAwait(false);
                if (candidates.Count > 0)
                {
                    accepted.AddRange(await VerifyAsync(candidates, cancellationToken).ConfigureAwait(false));
                }
            }
            catch (ModelRuntimeException exception) when (
                exception.Error == ModelRuntimeError.InvalidResponse && accepted.Count > 0)
            {
                logger.LogWarning(exception, "Generation stops with {Count} exercises", accepted.Count);
                break;
            }

            logger.LogInformation("Generation round {Round}: {Accepted} of {Requested} exercises",
                round, accepted.Count, request.Count);
        }

        return accepted.Count > 0
            ? new ExerciseGenerationResult(accepted, request.Count)
            : throw new ModelRuntimeException(ModelRuntimeError.InvalidResponse, "No exercise passed the validation.");
    }

    private async Task<List<Exercise>> CreateCandidatesAsync(
        ExerciseGenerationRequest request,
        int count,
        List<string> usedTexts,
        ExplanationLanguage language,
        CancellationToken cancellationToken)
    {
        var draft = await generator.GenerateAsync<ItemList<ExerciseDraft>>(
            ExercisePrompts.CreateGeneration(request, count, usedTexts, language), _ => null, cancellationToken)
            .ConfigureAwait(false);

        var candidates = new List<Exercise>();
        foreach (var item in draft.Items)
        {
            var exercise = CreateExercise(request, item);
            var problems = ExerciseValidator.Validate(exercise, language);
            var text = ExercisePrompts.HasGeneratedQuestion(request.Type) ? exercise.Question : exercise.ExpectedAnswer;
            if (usedTexts.Any(used => AnswerText.AreEqual(used, text)))
            {
                problems = [.. problems, "The exercise is a duplicate."];
            }
            else
            {
                // The next round must not repeat a rejected exercise too.
                usedTexts.Add(text);
            }

            if (problems.Count == 0)
            {
                candidates.Add(exercise);
            }
            else
            {
                logger.LogWarning("Exercise rejected: {Question}. {Problems}", text, string.Join(" ", problems));
            }
        }

        return candidates;
    }

    private async Task<IReadOnlyList<Exercise>> VerifyAsync(
        List<Exercise> candidates, CancellationToken cancellationToken)
    {
        var verified = ExerciseDefinition.Get(candidates[0].Type).HasChoices
            ? await VerifyChoicesAsync(candidates, cancellationToken).ConfigureAwait(false)
            : await VerifyAnswersAsync(candidates, cancellationToken).ConfigureAwait(false);

        foreach (var rejected in candidates.ExceptBy(verified.Select(exercise => exercise.Id), exercise => exercise.Id))
        {
            logger.LogWarning("Exercise failed the second check: {Question} -> {Answer}",
                rejected.Question, rejected.ExpectedAnswer);
        }

        return verified;
    }

    private async Task<List<Exercise>> VerifyChoicesAsync(List<Exercise> candidates, CancellationToken cancellationToken)
    {
        var check = await generator.GenerateAsync<ItemList<ChoiceCheck>>(
            ExercisePrompts.CreateChoiceCheck(candidates), value => CheckCount(value, candidates), cancellationToken)
            .ConfigureAwait(false);

        return candidates
            .Where((exercise, index) => check.Items[index].CorrectOptions.Distinct().ToList() is [var option]
                && option == ExercisePrompts.GetLetter(exercise.Choices.ToList().IndexOf(exercise.ExpectedAnswer)))
            .ToList();
    }

    private async Task<List<Exercise>> VerifyAnswersAsync(List<Exercise> candidates, CancellationToken cancellationToken)
    {
        var check = await generator.GenerateAsync<ItemList<AnswerReview>>(
            ExercisePrompts.CreateAnswerCheck(candidates), value => CheckCount(value, candidates), cancellationToken)
            .ConfigureAwait(false);

        return candidates
            .Where((_, index) => check.Items[index] is { IsQuestionValid: true, IsAnswerCorrect: true })
            .ToList();
    }

    private static string? CheckCount<T>(ItemList<T> list, List<Exercise> candidates) =>
        list.Items.Count == candidates.Count ? null : $"It must have {candidates.Count} items.";

    private static Exercise CreateExercise(ExerciseGenerationRequest request, ExerciseDraft draft)
    {
        var answer = draft.Answer.Trim();
        var choices = draft.Choices.Select(choice => choice.Trim()).ToArray();

        // Models put the correct option first too often.
        Random.Shared.Shuffle(choices);

        return new Exercise
        {
            Topic = request.Topic,
            Difficulty = request.Difficulty ?? request.Level,
            Type = request.Type,
            Question = ExercisePrompts.HasGeneratedQuestion(request.Type)
                ? BlankPattern().Replace(draft.Question.Trim(), ExerciseDefinition.Blank)
                : MixWords(answer),
            ExpectedAnswer = answer,
            Explanation = draft.Explanation.Trim(),
            Choices = choices,
            Tags = [request.Topic.Id, request.Type.ToString()]
        };
    }

    private static string MixWords(string sentence)
    {
        var words = sentence.TrimEnd('.', '!', '?').Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length == 0)
        {
            return string.Empty;
        }

        // A capital letter would show the first word.
        if (words[0] != "I" && !words[0].StartsWith("I'", StringComparison.Ordinal))
        {
            words[0] = words[0].ToLowerInvariant();
        }

        var mixed = words.ToArray();
        for (var attempt = 0; attempt < 10 && mixed.SequenceEqual(words); attempt++)
        {
            Random.Shared.Shuffle(mixed);
        }

        return string.Join(" / ", mixed);
    }

    [GeneratedRegex("_{2,}")]
    private static partial Regex BlankPattern();

    private sealed record ItemList<T>
    {
        public required IReadOnlyList<T> Items { get; init; }
    }

    private sealed record ExerciseDraft
    {
        public string Question { get; init; } = string.Empty;
        public IReadOnlyList<string> Choices { get; init; } = [];
        public required string Answer { get; init; }
        public required string Explanation { get; init; }
    }

    private sealed record ChoiceCheck
    {
        public required IReadOnlyList<string> CorrectOptions { get; init; }
    }

    private sealed record AnswerReview
    {
        public required bool IsQuestionValid { get; init; }
        public required bool IsAnswerCorrect { get; init; }
    }
}
