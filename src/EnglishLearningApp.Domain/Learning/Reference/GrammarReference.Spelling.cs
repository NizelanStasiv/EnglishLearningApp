namespace EnglishLearningApp.Domain.Learning.Reference;

public static partial class GrammarReference
{
    private static GrammarSection[] SpellingSections() =>
    [
        new("spelling", "Spelling of -s, -ed and -ing", null,
        [
            Rule("spelling-s", "Adding -s and -es",
                "Зазвичай -s. Після s, ss, sh, ch, x, z - -es. Приголосна + y змінюється на -ies. Go і do отримують -es. Деякі слова на -f, -fe мають -ves.",
                "Usually add -s. Add -es after s, ss, sh, ch, x, z. Consonant + y becomes -ies. Go and do add -es. Some words in -f or -fe change to -ves.",
                ["watch - watches", "study - studies", "play - plays", "knife - knives"],
                ["She watches TV.", "He studies hard.", "The boy plays outside.", "These are sharp knives."],
                ("She studys.", "She studies."),
                ("He gos.", "He goes.")),
            Rule("spelling-ed", "Adding -ed",
                "Зазвичай -ed; після німої e - лише -d. Приголосна + y - -ied. Коротке слово на приголосна-голосна-приголосна подвоює останню літеру (крім w, x, y). У двоскладових - якщо наголос на другому складі.",
                "Usually add -ed, or only -d after a silent e. Consonant + y becomes -ied. A short consonant-vowel-consonant word doubles the last letter (not w, x, y). Longer words double it when the last syllable is stressed.",
                ["work - worked", "like - liked", "try - tried", "stop - stopped", "prefer - preferred"],
                ["I worked late.", "She tried again.", "The car stopped.", "He preferred tea."],
                ("stoped", "stopped"),
                ("openned", "opened")),
            Rule("spelling-ing", "Adding -ing",
                "Німа e випадає; -ee залишається. -ie змінюється на -y. Правило подвоєння таке саме, як для -ed. Y перед -ing не змінюється.",
                "Drop a silent e but keep -ee. Change -ie to -y. The doubling rule is the same as for -ed. A y stays before -ing.",
                ["make - making", "see - seeing", "lie - lying", "run - running", "study - studying"],
                ["I am making dinner.", "He is lying on the sofa.", "They are running.", "She is studying."],
                ("writting", "writing"),
                ("comeing", "coming"),
                ("She was begining to cry.", "She was beginning to cry.")),
            Rule("spelling-british", "British and American spelling",
                "У британській англійській кінцеву l подвоюють і без наголосу (travelled), в американській - ні (traveled). Обидва варіанти правильні, але дотримуйтеся одного.",
                "British English doubles a final l even without stress (travelled); American English does not (traveled). Both are correct, but use one style.",
                ["travel - travelled (BrE) / traveled (AmE)"],
                ["We travelled by train.", "We traveled by train.", "The meeting was cancelled."])
        ])
    ];
}
