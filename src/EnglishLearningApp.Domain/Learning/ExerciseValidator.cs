using EnglishLearningApp.Domain.Enums;

namespace EnglishLearningApp.Domain.Learning;

/// <summary>Finds problems in an exercise before the application shows it.</summary>
public static class ExerciseValidator
{
    public const int MinimumChoices = 3;
    public const int MaximumChoices = 5;

    private const int MaximumTextLength = 600;

    public static IReadOnlyList<string> Validate(
        Exercise exercise, ExplanationLanguage language = ExplanationLanguage.Ukrainian)
    {
        var definition = ExerciseDefinition.Get(exercise.Type);
        var problems = new List<string>();

        string[] texts = [exercise.Question, exercise.ExpectedAnswer, exercise.Explanation, .. exercise.Choices];
        if (texts.Any(string.IsNullOrWhiteSpace))
        {
            problems.Add("The question, answer, explanation and choices must not be empty.");
            return problems;
        }

        if (texts.Any(text => text.Length > MaximumTextLength))
        {
            problems.Add($"A text must not be longer than {MaximumTextLength} characters.");
        }

        if (texts.Any(AnswerText.HasRussianLetters))
        {
            problems.Add("Ukrainian text must not contain Russian letters.");
        }

        if (language == ExplanationLanguage.Ukrainian)
        {
            if (!AnswerText.HasCyrillic(exercise.Explanation))
            {
                problems.Add("The explanation must be in Ukrainian.");
            }
        }
        else if (!AnswerText.IsExplanation(exercise.Explanation, language)
            // The expected answer of an open-ended exercise is an explanation too.
            || (definition.IsOpenEnded && !AnswerText.IsExplanation(exercise.ExpectedAnswer, language)))
        {
            problems.Add("The explanation must be in English.");
        }

        if (definition.HasChoices)
        {
            ValidateChoices(exercise, problems);
        }
        else if (exercise.Choices.Count > 0)
        {
            problems.Add("This exercise type has no choices.");
        }

        if (definition.Validate(exercise) is { } problem)
        {
            problems.Add(problem);
        }

        return problems;
    }

    private static void ValidateChoices(Exercise exercise, List<string> problems)
    {
        if (exercise.Choices.Count is < MinimumChoices or > MaximumChoices)
        {
            problems.Add($"The exercise must have {MinimumChoices} to {MaximumChoices} choices.");
        }

        if (exercise.Choices.Select(Normalize).Distinct().Count() != exercise.Choices.Count)
        {
            problems.Add("The choices must be different.");
        }

        if (!exercise.Choices.Contains(exercise.ExpectedAnswer))
        {
            problems.Add("The answer must be one of the choices.");
        }
    }

    private static string Normalize(string choice) => string.Join(' ', AnswerText.GetWords(choice));
}
