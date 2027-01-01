namespace EnglishLearningApp.Domain.Learning;

/// <summary>Evaluates an answer without AI.</summary>
public static class AnswerRules
{
    public static AnswerCheck Check(Exercise exercise, string answer)
    {
        var definition = ExerciseDefinition.Get(exercise.Type);
        var words = AnswerText.GetWords(answer);
        if (words.Count == 0)
        {
            return new AnswerCheck(AnswerVerdict.Incorrect, [], IsConclusive: true);
        }

        if (IsExpectedAnswer(exercise, words))
        {
            return new AnswerCheck(AnswerVerdict.Correct, [], IsConclusive: true);
        }

        if (definition.HasChoices)
        {
            var mistake = new AnswerMistake(MistakeKind.WrongChoice, answer, exercise.ExpectedAnswer);
            return new AnswerCheck(AnswerVerdict.Incorrect, [mistake], IsConclusive: true);
        }

        if (definition.IsOpenEnded)
        {
            return new AnswerCheck(AnswerVerdict.Incorrect, [], IsConclusive: false);
        }

        return definition.CheckAnswer(exercise, words)
            ?? WordComparison.Compare(AnswerText.GetWords(exercise.ExpectedAnswer), words);
    }

    private static bool IsExpectedAnswer(Exercise exercise, IReadOnlyList<string> words)
    {
        var question = ExerciseDefinition.Get(exercise.Type).RequiresWords
            ? ExerciseDefinition.RemoveBaseWord(exercise.Question)
            : exercise.Question;
        return words.SequenceEqual(AnswerText.GetWords(exercise.ExpectedAnswer))
            // The user can type the full sentence instead of the missing words.
            || (question.Contains(ExerciseDefinition.Blank)
                && words.SequenceEqual(AnswerText.GetWords(
                    question.Replace(ExerciseDefinition.Blank, exercise.ExpectedAnswer))));
    }
}
