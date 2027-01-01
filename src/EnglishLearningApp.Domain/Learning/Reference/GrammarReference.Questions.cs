namespace EnglishLearningApp.Domain.Learning.Reference;

public static partial class GrammarReference
{
    private static GrammarSection[] QuestionSections() =>
    [
        new("questions-negatives", "Questions, negatives and short answers", "sentence-structure",
        [
            Rule("yes-no-questions", "Yes/no questions",
                "Допоміжне або модальне дієслово ставимо перед підметом. Якщо його немає, додаємо do, does або did. З дієсловом be допоміжне не потрібне.",
                "Put the auxiliary or modal verb before the subject. If there is none, add do, does or did. The verb be needs no auxiliary.",
                ["Auxiliary + subject + verb?", "Am/Is/Are/Was/Were + subject ...?"],
                ["Are you ready?", "Do they live here?", "Has she left?", "Can you swim?"],
                ("Like you tea?", "Do you like tea?"),
                ("Does he is a doctor?", "Is he a doctor?")),
            Rule("wh-questions", "Wh- questions and subject questions",
                "Питальне слово стоїть на початку, далі - допоміжне дієслово й підмет. Якщо who або what є підметом, порядок слів прямий і do не потрібне.",
                "The question word comes first, then the auxiliary and the subject. When who or what is the subject, keep statement word order and do not add do.",
                ["Wh-word + auxiliary + subject + verb?", "Who/What + verb?"],
                ["Where do you work?", "What are you doing?", "Who called you?", "What happened?"],
                ("Who did called you?", "Who called you?"),
                ("Where you are going?", "Where are you going?")),
            Rule("indirect-questions", "Indirect questions",
                "Після Can you tell me, Do you know, I wonder порядок слів прямий, без do/does/did. Для запитань так/ні вживаємо if або whether.",
                "After Can you tell me, Do you know or I wonder, use statement word order without do/does/did. For yes/no questions use if or whether.",
                ["Do you know + wh-word + subject + verb?", "I wonder if/whether + subject + verb"],
                ["Do you know where the station is?", "Can you tell me what time it starts?", "I wonder if she likes it."],
                ("Do you know where is the station?", "Do you know where the station is?")),
            Rule("negatives", "Negative sentences",
                "Not ставимо після допоміжного, модального дієслова або be. Якщо їх немає, вживаємо do not, does not, did not. В англійському реченні зазвичай лише одне заперечення.",
                "Put not after the auxiliary, modal verb or be. If there is none, use do not, does not or did not. An English clause normally has only one negative.",
                ["Subject + auxiliary + not + verb"],
                ["I don't understand.", "She can't drive.", "Nobody knows.", "I have never been there."],
                ("I don't know nothing.", "I don't know anything."),
                ("He not works here.", "He doesn't work here.")),
            Rule("short-answers", "Short answers",
                "У короткій відповіді повторюємо допоміжне дієслово із запитання. У стверджувальній відповіді скорочення не вживаємо.",
                "A short answer repeats the auxiliary of the question. Do not contract it in a positive short answer.",
                ["Yes, subject + auxiliary.", "No, subject + auxiliary + not."],
                ["Do you smoke? No, I don't.", "Is she at home? Yes, she is.", "Can they help? Yes, they can."],
                ("Yes, I like.", "Yes, I do."),
                ("Yes, she's.", "Yes, she is.")),
            Rule("question-tags", "Question tags",
                "Після ствердження - заперечний \"хвостик\", після заперечення - стверджувальний, з тим самим допоміжним дієсловом. Особливі випадки: I am ..., aren't I?; Let's ..., shall we?; після наказу - will you?",
                "A positive sentence takes a negative tag and a negative sentence takes a positive tag, with the same auxiliary. Special cases: I am ..., aren't I?; Let's ..., shall we?; after an imperative, will you?",
                ["Statement, auxiliary (+ n't) + pronoun?"],
                ["You are tired, aren't you?", "He didn't go, did he?", "Let's start, shall we?", "I'm late, aren't I?"],
                ("She likes jazz, isn't it?", "She likes jazz, doesn't she?")),
            Rule("so-neither", "So do I, neither do I",
                "Щоб сказати \"я теж\", вживаємо so + допоміжне + підмет, а \"я теж ні\" - neither або nor + допоміжне + підмет.",
                "To say that something is also true, use so + auxiliary + subject. After a negative, use neither or nor + auxiliary + subject.",
                ["So + auxiliary + subject", "Neither/Nor + auxiliary + subject"],
                ["I love coffee. So do I.", "I can't sing. Neither can I.", "She has finished. So have we."],
                ("I don't like it. So do I.", "I don't like it. Neither do I."))
        ])
    ];
}
