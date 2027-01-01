namespace EnglishLearningApp.Domain.Memorization.Lists;

public static partial class BuiltInLists
{
    // Base | past simple | past participle | Ukrainian | also accepted, not shown
    private const string IrregularVerbTable = """
        arise|arose|arisen|виникати
        awake|awoke|awoken|прокидатися
        be|was/were|been|бути
        bear|bore|borne/born|нести; терпіти; народжувати
        beat|beat|beaten|бити, перемагати
        become|became|become|ставати
        begin|began|begun|починати
        bend|bent|bent|згинати
        bet|bet|bet|битися об заклад
        bind|bound|bound|зв'язувати
        bite|bit|bitten|кусати
        bleed|bled|bled|кровоточити
        blow|blew|blown|дути
        break|broke|broken|ламати
        breed|bred|bred|розводити (тварин)
        bring|brought|brought|приносити
        broadcast|broadcast|broadcast|транслювати
        build|built|built|будувати
        burn|burnt/burned|burnt/burned|горіти, палити
        burst|burst|burst|лопатися, вибухати
        buy|bought|bought|купувати
        cast|cast|cast|кидати; відливати
        catch|caught|caught|ловити
        choose|chose|chosen|обирати
        cling|clung|clung|чіплятися
        come|came|come|приходити
        cost|cost|cost|коштувати
        creep|crept|crept|повзти, крастися
        cut|cut|cut|різати
        deal|dealt|dealt|мати справу
        dig|dug|dug|копати
        do|did|done|робити
        draw|drew|drawn|малювати; тягнути
        dream|dreamt/dreamed|dreamt/dreamed|мріяти, бачити сни
        drink|drank|drunk|пити
        drive|drove|driven|водити (авто)
        eat|ate|eaten|їсти
        fall|fell|fallen|падати
        feed|fed|fed|годувати
        feel|felt|felt|відчувати
        fight|fought|fought|боротися
        find|found|found|знаходити
        flee|fled|fled|тікати
        fling|flung|flung|жбурляти
        fly|flew|flown|літати
        forbid|forbade|forbidden|забороняти
        forecast|forecast|forecast|прогнозувати
        forget|forgot|forgotten|забувати
        forgive|forgave|forgiven|прощати
        freeze|froze|frozen|замерзати
        get|got|got/gotten|отримувати
        give|gave|given|давати
        go|went|gone|йти, їхати
        grind|ground|ground|молоти
        grow|grew|grown|рости; вирощувати
        hang|hung|hung|вішати, висіти
        have|had|had|мати
        hear|heard|heard|чути
        hide|hid|hidden|ховати
        hit|hit|hit|вдаряти
        hold|held|held|тримати
        hurt|hurt|hurt|завдавати болю
        keep|kept|kept|тримати, зберігати
        kneel|knelt/kneeled|knelt/kneeled|ставати на коліна
        know|knew|known|знати
        lay|laid|laid|класти
        lead|led|led|вести
        lean|leant/leaned|leant/leaned|нахилятися, спиратися
        leap|leapt/leaped|leapt/leaped|стрибати
        learn|learnt/learned|learnt/learned|вчити, дізнаватися
        leave|left|left|залишати, від'їжджати
        lend|lent|lent|позичати (комусь)
        let|let|let|дозволяти
        lie|lay|lain|лежати
        light|lit/lighted|lit/lighted|запалювати
        lose|lost|lost|губити, програвати
        make|made|made|робити, виготовляти
        mean|meant|meant|означати
        meet|met|met|зустрічати
        mistake|mistook|mistaken|помилково приймати
        overcome|overcame|overcome|долати
        pay|paid|paid|платити
        put|put|put|класти, ставити
        quit|quit/quitted|quit/quitted|кидати, припиняти
        read|read|read|читати
        ride|rode|ridden|їздити верхи
        ring|rang|rung|дзвонити
        rise|rose|risen|підніматися
        run|ran|run|бігти
        say|said|said|казати
        see|saw|seen|бачити
        seek|sought|sought|шукати
        sell|sold|sold|продавати
        send|sent|sent|надсилати
        set|set|set|встановлювати
        sew|sewed|sewn/sewed|шити
        shake|shook|shaken|трясти
        shine|shone|shone|сяяти|shined
        shoot|shot|shot|стріляти
        show|showed|shown|показувати
        shrink|shrank/shrunk|shrunk|зменшуватися, сідати (про тканину)
        shut|shut|shut|зачиняти
        sing|sang|sung|співати
        sink|sank|sunk|тонути
        sit|sat|sat|сидіти
        sleep|slept|slept|спати
        slide|slid|slid|ковзати
        smell|smelt/smelled|smelt/smelled|пахнути, нюхати
        sow|sowed|sown/sowed|сіяти
        speak|spoke|spoken|говорити
        speed|sped|sped|мчати|speeded
        spell|spelt/spelled|spelt/spelled|писати або називати по літерах
        spend|spent|spent|витрачати, проводити (час)
        spill|spilt/spilled|spilt/spilled|проливати
        spin|spun|spun|крутити, прясти
        spit|spat/spit|spat/spit|плювати
        split|split|split|розколювати
        spoil|spoilt/spoiled|spoilt/spoiled|псувати
        spread|spread|spread|поширювати
        spring|sprang|sprung|стрибати, виникати
        stand|stood|stood|стояти
        steal|stole|stolen|красти
        stick|stuck|stuck|клеїти, застрягати
        sting|stung|stung|жалити
        stink|stank/stunk|stunk|смердіти
        stride|strode|stridden|крокувати
        strike|struck|struck|вдаряти; страйкувати
        strive|strove/strived|striven/strived|прагнути
        swear|swore|sworn|клястися; лаятися
        sweep|swept|swept|підмітати
        swell|swelled|swollen/swelled|набрякати
        swim|swam|swum|плавати
        swing|swung|swung|гойдати
        take|took|taken|брати
        teach|taught|taught|навчати
        tear|tore|torn|рвати
        tell|told|told|розповідати
        think|thought|thought|думати
        throw|threw|thrown|кидати
        thrust|thrust|thrust|штовхати, встромляти
        tread|trod|trodden/trod|ступати
        understand|understood|understood|розуміти
        undertake|undertook|undertaken|братися (за щось)
        upset|upset|upset|засмучувати
        wake|woke|woken|будити, прокидатися
        wear|wore|worn|носити (одяг)
        weave|wove|woven|ткати
        weep|wept|wept|плакати
        win|won|won|перемагати
        wind|wound|wound|намотувати; заводити
        withdraw|withdrew|withdrawn|знімати (гроші); відкликати
        write|wrote|written|писати
        """;

    private static MemorizationList IrregularVerbs() => CreateList(
        "irregular-verbs", "Irregular verbs",
        "Три форми неправильних дієслів: напишіть Past Simple і Past Participle.",
        "The three forms of irregular verbs: type the past simple and the past participle.",
        Rows(IrregularVerbTable).Select(row => new MemorizationItem(
            $"irregular-verb:{row[0]}",
            row[0],
            [Part("Past simple", row[1], row[4..]), Part("Past participle", row[2], row[4..])])
        {
            Translation = row[3]
        }));
}
