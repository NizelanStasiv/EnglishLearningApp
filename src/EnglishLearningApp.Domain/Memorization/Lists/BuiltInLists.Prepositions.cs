namespace EnglishLearningApp.Domain.Memorization.Lists;

public static partial class BuiltInLists
{
    // Word | preposition | Ukrainian
    private const string AdjectivePrepositionTable = """
        afraid|of|боятися (чогось)
        angry|with/at|сердитий на (когось)
        aware|of|усвідомлювати
        bad|at|погано вміти (щось)
        bored|with/by|набридло
        capable|of|здатний на
        different|from/to|відмінний від
        excited|about|у захваті від
        famous|for|відомий (чимось)
        fond|of|захоплюватися
        good|at|добре вміти (щось)
        interested|in|цікавитися
        keen|on|захоплений (чимось)
        married|to|одружений з
        proud|of|пишатися
        responsible|for|відповідальний за
        similar|to|схожий на
        tired|of|втомитися від (чогось набридлого)
        worried|about|хвилюватися через
        """;

    private const string VerbPrepositionTable = """
        accuse someone|of|звинувачувати когось у
        agree|with|погоджуватися з (кимось)
        apologise|for|перепрошувати за
        apply|for|подавати заявку на
        arrive|at/in|прибувати (at - у місце чи будівлю, in - у місто чи країну)
        belong|to|належати
        believe|in|вірити в
        complain|about|скаржитися на
        concentrate|on|зосереджуватися на
        consist|of|складатися з
        depend|on|залежати від
        insist|on|наполягати на
        listen|to|слухати
        look|after|доглядати за
        pay|for|платити за
        rely|on|покладатися на
        succeed|in|досягати успіху в
        suffer|from|страждати від
        wait|for|чекати на
        """;

    private static MemorizationList DependentPrepositions() => CreateList(
        "dependent-prepositions", "Adjectives and verbs with prepositions",
        "Напишіть прийменник, якого вимагає прикметник або дієслово.",
        "Type the preposition that the adjective or verb needs.",
        PrepositionGroup("Adjective + preposition", AdjectivePrepositionTable)
            .Concat(PrepositionGroup("Verb + preposition", VerbPrepositionTable)));

    private static IEnumerable<MemorizationItem> PrepositionGroup(string group, string table) =>
        Rows(table).Select(row => new MemorizationItem(
            $"preposition:{row[0].Replace(' ', '-')}-{row[1].Split('/')[0]}",
            $"{row[0]} ___",
            [Part("Preposition", row[1], row[1].Split('/').Select(form => $"{row[0]} {form}").ToArray())])
        {
            Translation = row[2],
            Group = group
        });
}
