using System.Text;
using EnglishLearningApp.Application.Models;
using EnglishLearningApp.Domain.Enums;
using EnglishLearningApp.Domain.Learning;

namespace EnglishLearningApp.Application.Services.Learning;

/// <summary>Prompts and JSON schemas for exercise generation and verification.</summary>
internal static class ExercisePrompts
{
    public const string TeacherPrompt =
        "You are a careful English teacher for Ukrainian students. "
        + "Your English is natural and correct. Your explanations are in correct Ukrainian, never in Russian.";

    private const string EnglishTeacherPrompt =
        "You are a careful English teacher for Ukrainian students. "
        + "Your English is natural and correct. Your explanations are in simple English, not in Ukrainian or Russian.";

    /// <summary>Keeps an English explanation valid when it must name a Ukrainian word.</summary>
    public const string QuoteUkrainian = "Write Ukrainian words only inside quotation marks.";

    private const int ChoiceCount = 4;

    private static readonly Dictionary<ExerciseType, string> TypeInstructions = new()
    {
        [ExerciseType.MultipleChoice] =
            $"question: an English sentence with one blank written as {ExerciseDefinition.Blank}. "
            + $"choices: {ChoiceCount} different options for the blank. answer: the only correct option, copied from choices. "
            + "The sentence must have enough context (for example a time expression) to make every other option clearly wrong.",
        [ExerciseType.FillInTheBlank] =
            $"question: an English sentence with exactly one blank written as {ExerciseDefinition.Blank}. "
            + "Use the blank only once in the sentence, also when the topic has more places for it. "
            + "If the blank is a verb, put its base form in parentheses after the blank. "
            + "answer: only the missing words, not the full sentence. The context must allow only one answer.",
        [ExerciseType.SentenceCorrection] =
            "question: an English sentence with exactly one typical grammar mistake. "
            + "answer: the same sentence without the mistake. Change nothing else.",
        [ExerciseType.TranslateUkrainianToEnglish] =
            "question: a natural Ukrainian sentence. answer: its English translation that uses the topic.",
        [ExerciseType.TranslateEnglishToUkrainian] =
            "question: a natural English sentence that uses the topic. answer: its natural Ukrainian translation.",
        [ExerciseType.SelectCorrectTense] =
            $"question: an English sentence with one blank written as {ExerciseDefinition.Blank} and the base verb in "
            + $"parentheses after it. choices: {ChoiceCount} names of English tenses, for example Past Simple. "
            + "answer: the name of the only tense that fits, copied from choices. "
            + "The sentence must have a time expression that makes the other tenses wrong.",
        [ExerciseType.BuildSentenceFromWords] =
            "answer: a correct English sentence of 5 to 10 words with only one natural word order. "
            + "Do not start it with a name. Do not use commas.",
        [ExerciseType.ExplainGrammarMistake] =
            "question: an English sentence with exactly one typical grammar mistake. "
            + "answer: one or two sentences in Ukrainian that name the mistake and give the corrected English sentence."
    };

    private const string EnglishGrammarMistakeInstruction =
        "question: an English sentence with exactly one typical grammar mistake. "
        + "answer: one or two sentences in simple English that name the mistake and give the corrected English sentence.";

    public static string GetTeacherPrompt(ExplanationLanguage language) =>
        language == ExplanationLanguage.English ? EnglishTeacherPrompt : TeacherPrompt;

    /// <summary>Completes a retry problem about the language of a text.</summary>
    public static string AddQuotationAdvice(string problem, ExplanationLanguage language) =>
        language == ExplanationLanguage.English ? $"{problem} {QuoteUkrainian}" : problem;

    public static bool IsSupported(ExerciseType type) => TypeInstructions.ContainsKey(type);

    /// <summary>The application makes the question of this type from the answer.</summary>
    public static bool HasGeneratedQuestion(ExerciseType type) => type != ExerciseType.BuildSentenceFromWords;

    public static ModelRequest CreateGeneration(
        ExerciseGenerationRequest request, int count, IEnumerable<string> usedTexts, ExplanationLanguage language)
    {
        var difficulty = request.Difficulty ?? request.Level;
        var isEnglish = language == ExplanationLanguage.English;
        var typeInstruction = isEnglish && request.Type == ExerciseType.ExplainGrammarMistake
            ? EnglishGrammarMistakeInstruction
            : TypeInstructions[request.Type];
        var explanationInstruction = isEnglish
            ? "explanation: one or two simple English sentences that explain why the answer is correct in this "
              + $"sentence. Name the rule. Use words that a CEFR {request.Level} student knows. {QuoteUkrainian}"
            : "explanation: one or two Ukrainian sentences that explain why the answer is correct in this "
              + "sentence. Name the rule. Use the English names of the tenses.";
        var prompt = new StringBuilder()
            .AppendLine($"Create {count} different English exercises.")
            .AppendLine($"Topic: {request.Topic.Name}")
            .AppendLine($"Exercise type: {ExerciseDefinition.Get(request.Type).Name}")
            .AppendLine($"Difficulty: CEFR {difficulty}. The student has level {request.Level}.")
            .AppendLine()
            .AppendLine("Fields of each exercise:")
            .AppendLine(typeInstruction)
            .AppendLine(explanationInstruction)
            .AppendLine()
            .AppendLine("Use different situations and verbs. Check every answer before you write it.");

        if (!string.IsNullOrWhiteSpace(request.CustomInstructions))
        {
            prompt.AppendLine($"Wishes of the student about the content: {request.CustomInstructions.Trim()}");
        }

        var used = usedTexts.ToList();
        if (used.Count > 0)
        {
            prompt.AppendLine("Do not repeat these sentences:");
            used.ForEach(text => prompt.AppendLine($"- {text}"));
        }

        return new ModelRequest
        {
            SystemPrompt = GetTeacherPrompt(language),
            Prompt = prompt.ToString(),
            MaxTokens = 300 + (count * 350),
            Temperature = 0.8f,
            JsonSchema = CreateGenerationSchema(request.Type, count)
        };
    }

    /// <summary>Asks the model to solve the exercises. It does not see the expected answers.</summary>
    public static ModelRequest CreateChoiceCheck(IReadOnlyList<Exercise> exercises)
    {
        var prompt = new StringBuilder()
            .AppendLine("Solve these English exercises. Test each option in the sentence separately.")
            .AppendLine("correctOptions: the letters of every option that is correct for the sentence.")
            .AppendLine("Include more than one option when more than one is possible. Use an empty list when none fits.");
        for (var index = 0; index < exercises.Count; index++)
        {
            prompt.AppendLine()
                .AppendLine($"Exercise {index + 1}. {ExerciseDefinition.Get(exercises[index].Type).Instruction}")
                .AppendLine(exercises[index].Question)
                .AppendJoin('\n', exercises[index].Choices.Select((choice, number) => $"{GetLetter(number)}) {choice}"))
                .AppendLine();
        }

        return CreateCheck(prompt, exercises.Count, """
            "correctOptions": { "type": "array", "items": { "enum": ["A", "B", "C", "D", "E"] }, "maxItems": 5 }
            """, "\"correctOptions\"");
    }

    public static ModelRequest CreateAnswerCheck(IReadOnlyList<Exercise> exercises)
    {
        var prompt = new StringBuilder()
            .AppendLine("Check these English exercises. Some of them can contain mistakes.")
            .AppendLine("isQuestionValid: true when the task is clear and follows the instruction.")
            .AppendLine("isAnswerCorrect: true when the answer is correct, natural and complete.");
        for (var index = 0; index < exercises.Count; index++)
        {
            prompt.AppendLine()
                .AppendLine($"Exercise {index + 1}. {ExerciseDefinition.Get(exercises[index].Type).Instruction}")
                .AppendLine($"Question: {exercises[index].Question}")
                .AppendLine($"Answer: {exercises[index].ExpectedAnswer}");
        }

        return CreateCheck(prompt, exercises.Count, """
            "isQuestionValid": { "type": "boolean" },
            "isAnswerCorrect": { "type": "boolean" }
            """, "\"isQuestionValid\", \"isAnswerCorrect\"");
    }

    /// <summary>Letter of a choice in the check prompt.</summary>
    public static string GetLetter(int choiceIndex) => ((char)('A' + choiceIndex)).ToString();

    private static ModelRequest CreateCheck(StringBuilder prompt, int count, string properties, string required) => new()
    {
        SystemPrompt = TeacherPrompt,
        Prompt = prompt.ToString(),
        MaxTokens = 100 + (count * 200),
        Temperature = 0,
        JsonSchema = CreateListSchema(count, properties, required)
    };

    private static string CreateGenerationSchema(ExerciseType type, int count)
    {
        var properties = new List<string>();
        var required = new List<string>();

        void Add(string name, string schema)
        {
            properties.Add($"\"{name}\": {schema}");
            required.Add($"\"{name}\"");
        }

        const string Text = """{ "type": "string" }""";
        if (HasGeneratedQuestion(type))
        {
            Add("question", Text);
        }

        if (ExerciseDefinition.Get(type).HasChoices)
        {
            Add("choices", $$"""
                { "type": "array", "items": { "type": "string" }, "minItems": {{ChoiceCount}}, "maxItems": {{ChoiceCount}} }
                """);
        }

        Add("answer", Text);
        Add("explanation", Text);
        return CreateListSchema(count, string.Join(", ", properties), string.Join(", ", required));
    }

    private static string CreateListSchema(int count, string properties, string required) => $$"""
        {
          "type": "object",
          "properties": {
            "items": {
              "type": "array",
              "minItems": {{count}},
              "maxItems": {{count}},
              "items": {
                "type": "object",
                "properties": { {{properties}} },
                "required": [{{required}}],
                "additionalProperties": false
              }
            }
          },
          "required": ["items"],
          "additionalProperties": false
        }
        """;
}
