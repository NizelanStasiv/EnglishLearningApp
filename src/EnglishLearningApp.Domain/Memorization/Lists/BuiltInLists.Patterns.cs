namespace EnglishLearningApp.Domain.Memorization.Lists;

public static partial class BuiltInLists
{
    // Verb | Ukrainian
    private const string GerundVerbTable = """
        admit|визнавати
        avoid|уникати
        consider|обмірковувати
        delay|відкладати
        deny|заперечувати
        dislike|не любити
        enjoy|отримувати задоволення
        finish|закінчувати
        imagine|уявляти
        involve|передбачати
        keep|продовжувати
        mind|заперечувати проти
        miss|сумувати за
        postpone|переносити на пізніше
        practise|тренуватися
        recommend|рекомендувати
        risk|ризикувати
        suggest|пропонувати
        """;

    private const string InfinitiveVerbTable = """
        afford|дозволити собі
        agree|погоджуватися
        aim|мати на меті
        arrange|домовлятися
        choose|обирати
        decide|вирішувати
        expect|очікувати
        fail|не зуміти
        hope|сподіватися
        learn|навчатися
        manage|зуміти
        offer|пропонувати (свою допомогу)
        plan|планувати
        pretend|удавати
        promise|обіцяти
        refuse|відмовлятися
        seem|здаватися
        want|хотіти
        """;

    private static MemorizationList VerbPatterns() => CreateList(
        "verb-patterns", "Verbs with gerund or infinitive",
        "Після одних дієслів стоїть -ing, після інших - інфінітив із to. Напишіть правильну форму дієслова do.",
        "Some verbs take -ing and others take the to-infinitive. Type the correct form of do.",
        PatternGroup("Verb + -ing", GerundVerbTable, "doing")
            .Concat(PatternGroup("Verb + to-infinitive", InfinitiveVerbTable, "to do")));

    private static IEnumerable<MemorizationItem> PatternGroup(string group, string table, string form) =>
        Rows(table).Select(row => new MemorizationItem(
            $"verb-pattern:{row[0]}",
            $"{row[0]} + (do)",
            [Part("Form of do", form, $"{row[0]} {form}")])
        {
            Translation = row[1],
            Group = group
        });
}
