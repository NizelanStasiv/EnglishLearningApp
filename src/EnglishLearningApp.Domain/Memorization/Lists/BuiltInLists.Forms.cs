namespace EnglishLearningApp.Domain.Memorization.Lists;

public static partial class BuiltInLists
{
    // Singular | plural | Ukrainian
    private const string PluralTable = """
        man|men|чоловік
        woman|women|жінка
        child|children|дитина
        person|people|людина
        foot|feet|ступня
        tooth|teeth|зуб
        goose|geese|гуска
        mouse|mice|миша
        ox|oxen|віл
        sheep|sheep|вівця
        deer|deer|олень
        fish|fish/fishes|риба
        series|series|серія
        species|species|біологічний вид
        aircraft|aircraft|літак
        knife|knives|ніж
        life|lives|життя
        wife|wives|дружина
        leaf|leaves|листок
        half|halves|половина
        shelf|shelves|полиця
        wolf|wolves|вовк
        thief|thieves|злодій
        potato|potatoes|картоплина
        tomato|tomatoes|помідор
        hero|heroes|герой
        analysis|analyses|аналіз
        crisis|crises|криза
        thesis|theses|дисертація, теза
        criterion|criteria|критерій
        phenomenon|phenomena|явище
        cactus|cacti/cactuses|кактус
        """;

    // Adjective or adverb | comparative | superlative | Ukrainian
    private const string ComparativeTable = """
        good|better|best|добрий
        bad|worse|worst|поганий
        well|better|best|добре; здоровий
        badly|worse|worst|погано
        far|farther/further|farthest/furthest|далекий
        little|less|least|мало
        much|more|most|багато (з незлічуваними)
        many|more|most|багато (зі злічуваними)
        old|older/elder|oldest/eldest|старий
        """;

    private static MemorizationList IrregularPlurals() => CreateList(
        "irregular-plurals", "Irregular plurals",
        "Напишіть форму множини.",
        "Type the plural form.",
        Rows(PluralTable).Select(row => new MemorizationItem(
            $"plural:{row[0]}", row[0], [Part("Plural", row[1])])
        {
            Translation = row[2]
        }));

    private static MemorizationList IrregularComparatives() => CreateList(
        "irregular-comparatives", "Irregular comparatives",
        "Напишіть вищий і найвищий ступені порівняння.",
        "Type the comparative and the superlative.",
        Rows(ComparativeTable).Select(row => new MemorizationItem(
            $"comparison:{row[0]}",
            row[0],
            [
                Part("Comparative", row[1]),
                Part("Superlative", row[2], row[2].Split('/').Select(form => $"the {form}").ToArray())
            ])
        {
            Translation = row[3]
        }));
}
