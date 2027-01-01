using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;
using EnglishLearningApp.Domain.Memorization;
using Microsoft.Extensions.Logging;

namespace EnglishLearningApp.Application.Services.Learning;

/// <summary>
/// Generates exercises in rounds. Each exercise must pass the domain rules and a second, independent check by the model.
/// </summary>
public sealed partial class ExerciseGenerator(StructuredGenerator generator, ILogger<ExerciseGenerator> logger)
{
    // More exercises do not fit the context window together, and small models lose quality.
    private const int BatchSize = 5;

    private const int MaximumEmptyRounds = 3;
    private const int MaximumInvalidResponses = 2;

    // A word or tense with this many rejections, and more rejected than accepted exercises, gets at most one place
    // in a batch.
    private const int FailingRejections = 3;
    private static readonly string[] LeadingWords = ["to ", "a ", "an ", "the "];

    public async Task<ExerciseGenerationResult> GenerateAsync(
        ExerciseGenerationRequest request,
        ExplanationLanguage language,
        CancellationToken cancellationToken,
        IProgress<int>? progress = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(request.Count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(request.Count, ExerciseGenerationRequest.MaximumCount);

        request = Prepare(request);

        var accepted = new List<Exercise>();
        var usedTexts = new List<string>();
        var attempts = new Dictionary<string, int>();
        var tenseAttempts = new Dictionary<GrammarTense, int>();
        var batches = (request.Count + BatchSize - 1) / BatchSize;
        var maximumRounds = (2 * batches) + 2;
        var emptyRounds = 0;
        var invalidResponses = 0;
        ExceptionDispatchInfo? firstError = null;
        ModelRuntimeError? stopError = null;
        for (var round = 1; round <= maximumRounds && accepted.Count < request.Count; round++)
        {
            var previousCount = accepted.Count;
            var previousAttempts = new Dictionary<string, int>(attempts);
            var previousTenseAttempts = new Dictionary<GrammarTense, int>(tenseAttempts);
            try
            {
                // A repeated form of a word is better than a smaller set: in the last rounds, and before a stop.
                var allowRepeatedForms = round > maximumRounds - batches || emptyRounds == MaximumEmptyRounds - 1;
                var candidates = await CreateCandidatesAsync(
                    request, accepted, usedTexts, attempts, tenseAttempts, allowRepeatedForms, language,
                    cancellationToken).ConfigureAwait(false);
                if (candidates.Count > 0)
                {
                    accepted.AddRange(await VerifyAsync(candidates, cancellationToken).ConfigureAwait(false));
                    progress?.Report(accepted.Count);
                }

                invalidResponses = 0;
            }
            catch (ModelRuntimeException exception)
            {
                var isInvalidResponse = exception.Error == ModelRuntimeError.InvalidResponse;
                if (!isInvalidResponse && accepted.Count == 0)
                {
                    throw;
                }

                logger.LogWarning(exception, "Generation round {Round} failed", round);
                firstError ??= ExceptionDispatchInfo.Capture(exception);
                if (!isInvalidResponse)
                {
                    stopError = exception.Error;
                    break;
                }

                // The model did not try these words or tenses.
                attempts = previousAttempts;
                tenseAttempts = previousTenseAttempts;
                if (++invalidResponses == MaximumInvalidResponses)
                {
                    break;
                }
            }

            logger.LogInformation("Generation round {Round}: {Accepted} of {Requested} exercises",
                round, accepted.Count, request.Count);
            emptyRounds = accepted.Count > previousCount ? 0 : emptyRounds + 1;
            if (emptyRounds == MaximumEmptyRounds)
            {
                break;
            }
        }

        if (accepted.Count > 0)
        {
            return new ExerciseGenerationResult(accepted, request.Count, stopError);
        }

        firstError?.Throw();
        throw new ModelRuntimeException(ModelRuntimeError.InvalidResponse, "No exercise passed the validation.");
    }

    /// <summary>Checks the words. A type that needs words gets them in random order and the vocabulary topic.</summary>
    private static ExerciseGenerationRequest Prepare(ExerciseGenerationRequest request)
    {
        if (request.Tenses.Except(request.Topic.SupportedTenses).Any())
        {
            throw new ArgumentException($"The topic {request.Topic.Id} does not support a tense.", nameof(request));
        }

        if (!ExerciseDefinition.Get(request.Type).RequiresWords)
        {
            var tenses = request.Tenses.Distinct().ToArray();
            Random.Shared.Shuffle(tenses);
            return request.Words.Count == 0
                ? request with { Tenses = tenses }
                : throw new ArgumentException($"The type {request.Type} does not take words.", nameof(request));
        }

        if (request.Tenses.Count > 0)
        {
            throw new ArgumentException($"The type {request.Type} does not take tenses.", nameof(request));
        }

        var words = request.Words
            .Select(word => word.Trim())
            .DistinctBy(WordText.Normalize)
            .ToArray();
        if (words.Length is 0 or > ExerciseGenerationRequest.MaximumWords || !words.All(WordText.IsValidEnglish))
        {
            throw new ArgumentException(
                $"The type {request.Type} needs 1 to {ExerciseGenerationRequest.MaximumWords} English words.",
                nameof(request));
        }

        Random.Shared.Shuffle(words);
        return request with { Topic = GrammarTopic.Vocabulary, Words = words };
    }

    /// <summary>
    /// Gives each exercise the word or tense with the fewest accepted exercises, then with the fewest attempts, so
    /// that one that the model cannot use does not keep the others out. One that fails often gets at most one place,
    /// and none in a batch of one, while others work.
    /// </summary>
    private static List<T> Assign<T>(
        IReadOnlyList<T> items, int count, IEnumerable<T> accepted, Dictionary<T, int> attempts)
        where T : notnull
    {
        var uses = items.ToDictionary(item => item, _ => 0);
        foreach (var item in accepted)
        {
            uses[item]++;
        }

        var failing = items
            .Where(item => attempts.GetValueOrDefault(item) - uses[item] is var rejected
                && rejected >= FailingRejections && rejected > uses[item])
            .ToHashSet();
        var hasWorking = failing.Count < items.Count;

        var assigned = new List<T>();
        for (var index = 0; index < count; index++)
        {
            var candidates = hasWorking
                ? items.Where(item => !failing.Contains(item) || (count > 1 && !assigned.Contains(item)))
                : items;
            var next = candidates.MinBy(item => (uses[item], attempts.GetValueOrDefault(item)))!;
            uses[next]++;
            attempts[next] = attempts.GetValueOrDefault(next) + 1;
            assigned.Add(next);
        }

        return assigned;
    }

    private static string? GetWord(Exercise exercise) =>
        ExerciseDefinition.Get(exercise.Type).RequiresWords ? exercise.Tags[^1] : null;

    private static string? CheckWord(Exercise exercise, string word, IEnumerable<Exercise> others, bool allowRepeat)
    {
        if (ExerciseDefinition.GetBaseWord(exercise.Question) is not { } baseWord
            || GetComparedWord(baseWord) != GetComparedWord(word))
        {
            return $"The exercise must use the word \"{word}\".";
        }

        if (!WordForms.IsFormOf(exercise.ExpectedAnswer, word))
        {
            return $"The answer is not a form of \"{word}\".";
        }

        return !allowRepeat && others.Any(other => GetWord(other) == word
                && AnswerText.AreEqual(other.ExpectedAnswer, exercise.ExpectedAnswer))
            ? $"The form of \"{word}\" is repeated."
            : null;
    }

    /// <summary>The model can add or leave out "to" or an article.</summary>
    private static string GetComparedWord(string word)
    {
        var normalized = WordText.Normalize(word);
        var start = LeadingWords.FirstOrDefault(item => normalized.StartsWith(item, StringComparison.Ordinal));
        return normalized[(start?.Length ?? 0)..];
    }

    private async Task<List<Exercise>> CreateCandidatesAsync(
        ExerciseGenerationRequest request,
        List<Exercise> accepted,
        List<string> usedTexts,
        Dictionary<string, int> attempts,
        Dictionary<GrammarTense, int> tenseAttempts,
        bool allowRepeatedForms,
        ExplanationLanguage language,
        CancellationToken cancellationToken)
    {
        var count = Math.Min(BatchSize, request.Count - accepted.Count);
        var words = request.Words.Count > 0
            ? Assign(request.Words, count, accepted.Select(exercise => GetWord(exercise)!), attempts)
            : null;
        var tenses = request.Tenses.Count > 0
            ? Assign(request.Tenses, count, accepted.Select(exercise => exercise.Tense!), tenseAttempts)
            : null;
        var modelRequest = words is null
            ? ExercisePrompts.CreateGeneration(request, count, tenses, usedTexts, language)
            : ExercisePrompts.CreateWordGeneration(
                request,
                words,
                accepted.ToLookup(exercise => GetWord(exercise)!, exercise => exercise.ExpectedAnswer),
                usedTexts,
                language);
        var draft = await generator.GenerateAsync<ItemList<ExerciseDraft>>(modelRequest, _ => null, cancellationToken)
            .ConfigureAwait(false);

        var candidates = new List<Exercise>();
        foreach (var (index, item) in draft.Items.Take(words?.Count ?? tenses?.Count ?? int.MaxValue).Index())
        {
            var exercise = CreateExercise(request, item, words?[index], tenses?[index]);
            var problems = ExerciseValidator.Validate(exercise, language);
            if (words is not null
                && CheckWord(exercise, words[index], accepted.Concat(candidates), allowRepeatedForms) is { } wordProblem)
            {
                problems = [.. problems, wordProblem];
            }

            if (problems.Count == 0 && CheckTense(exercise) is { } tenseProblem)
            {
                problems = [tenseProblem];
            }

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

    /// <summary>The tense checks that need no model. The second check does the others.</summary>
    private static string? CheckTense(Exercise exercise) => exercise.Tense switch
    {
        null => null,
        { } tense when exercise.Type == ExerciseType.SelectCorrectTense =>
            AnswerText.AreEqual(exercise.ExpectedAnswer, tense.Name) ? null : $"The answer is not {tense.Name}.",
        { } tense when IsCheckedByRules(exercise) =>
            VerbFormRules.CanBe(exercise.Topic, tense, exercise.Question, exercise.ExpectedAnswer)
                ? null
                : $"The answer is not the verb in {tense.Name}.",
        _ => null
    };

    private static bool IsCheckedByRules(Exercise exercise) =>
        VerbFormRules.IsChecked(exercise.Topic)
        && exercise.Type is ExerciseType.MultipleChoice or ExerciseType.FillInTheBlank;

    private static bool NeedsTenseFromModel(Exercise exercise) =>
        exercise.Tense is not null && exercise.Type != ExerciseType.SelectCorrectTense && !IsCheckedByRules(exercise);

    private static bool HasExpectedTense(Exercise exercise, string? tense) =>
        !NeedsTenseFromModel(exercise) || tense == exercise.Tense!.Name;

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
            ExercisePrompts.CreateChoiceCheck(candidates, NeedsTenseFromModel(candidates[0])), value => CheckCount(value, candidates), cancellationToken)
            .ConfigureAwait(false);

        return candidates
            .Where((exercise, index) => check.Items[index].CorrectOptions.Distinct().ToList() is [var option]
                && option == ExercisePrompts.GetLetter(exercise.Choices.ToList().IndexOf(exercise.ExpectedAnswer))
                && HasExpectedTense(exercise, check.Items[index].Tense))
            .ToList();
    }

    private async Task<List<Exercise>> VerifyAnswersAsync(List<Exercise> candidates, CancellationToken cancellationToken)
    {
        var check = await generator.GenerateAsync<ItemList<AnswerReview>>(
            ExercisePrompts.CreateAnswerCheck(candidates, NeedsTenseFromModel(candidates[0])), value => CheckCount(value, candidates), cancellationToken)
            .ConfigureAwait(false);

        return candidates
            .Where((exercise, index) => check.Items[index] is { IsQuestionValid: true, IsAnswerCorrect: true }
                && HasExpectedTense(exercise, check.Items[index].Tense))
            .ToList();
    }

    private static string? CheckCount<T>(ItemList<T> list, List<Exercise> candidates) =>
        list.Items.Count == candidates.Count ? null : $"It must have {candidates.Count} items.";

    private static Exercise CreateExercise(
        ExerciseGenerationRequest request, ExerciseDraft draft, string? word, GrammarTense? tense)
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
            // The word of a type that needs words is the last tag. Such a type has no tense.
            Tags = [request.Topic.Id, request.Type.ToString(), .. new[] { word ?? tense?.Id }.OfType<string>()],
            Tense = tense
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
        public string? Tense { get; init; }
    }

    private sealed record AnswerReview
    {
        public required bool IsQuestionValid { get; init; }
        public required bool IsAnswerCorrect { get; init; }
        public string? Tense { get; init; }
    }
}
