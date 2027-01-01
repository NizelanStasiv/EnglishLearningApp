namespace EnglishLearningApp.Domain.Memorization.Lists;

public static partial class BuiltInLists
{
    // Base | past form | Ukrainian
    private const string AddEdTable = """
        ask|asked|питати
        call|called|телефонувати, називати
        clean|cleaned|прибирати
        help|helped|допомагати
        jump|jumped|стрибати
        look|looked|дивитися
        need|needed|потребувати
        open|opened|відчиняти
        play|played|грати
        start|started|починати
        talk|talked|розмовляти
        visit|visited|відвідувати
        walk|walked|ходити пішки
        want|wanted|хотіти
        work|worked|працювати
        """;

    private const string AddDTable = """
        agree|agreed|погоджуватися
        arrive|arrived|прибувати
        believe|believed|вірити
        change|changed|змінювати
        close|closed|зачиняти
        dance|danced|танцювати
        decide|decided|вирішувати
        hope|hoped|сподіватися
        like|liked|подобатися, любити
        live|lived|жити
        love|loved|любити
        move|moved|рухатися, переїжджати
        smile|smiled|усміхатися
        use|used|використовувати
        die|died|помирати
        """;

    private const string YToIedTable = """
        apply|applied|подавати заявку; застосовувати
        carry|carried|нести
        copy|copied|копіювати
        cry|cried|плакати
        dry|dried|сушити
        fry|fried|смажити
        hurry|hurried|поспішати
        marry|married|одружуватися
        reply|replied|відповідати
        study|studied|вчитися, вивчати
        try|tried|намагатися
        tidy|tidied|наводити лад
        worry|worried|хвилюватися
        """;

    private const string DoubleConsonantTable = """
        admit|admitted|визнавати
        beg|begged|благати
        chat|chatted|балакати
        clap|clapped|плескати
        commit|committed|скоювати; зобов'язуватися
        drop|dropped|упускати
        grab|grabbed|хапати
        hug|hugged|обіймати
        occur|occurred|траплятися
        plan|planned|планувати
        prefer|preferred|віддавати перевагу
        refer|referred|посилатися
        regret|regretted|шкодувати
        rob|robbed|грабувати
        shop|shopped|робити покупки
        stop|stopped|зупиняти
        travel|travelled/traveled|подорожувати
        """;

    private static MemorizationList RegularVerbs() => CreateList(
        "regular-verbs", "Regular verbs and -ed spelling",
        "Правильні дієслова за правилами написання -ed: напишіть форму минулого часу.",
        "Regular verbs by the -ed spelling rule: type the past form.",
        RegularGroup("Add -ed", AddEdTable)
            .Concat(RegularGroup("Add -d", AddDTable))
            .Concat(RegularGroup("Change y to -ied", YToIedTable))
            .Concat(RegularGroup("Double the consonant", DoubleConsonantTable)));

    private static IEnumerable<MemorizationItem> RegularGroup(string group, string table) =>
        Rows(table).Select(row => new MemorizationItem(
            $"regular-verb:{row[0]}", row[0], [Part("Past form", row[1])])
        {
            Translation = row[2],
            Group = group
        });
}
