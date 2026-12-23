namespace LoveChronicle.Api;

public sealed record AchievementDefinition(string Id, string Text, string Title, int Rarity);

internal sealed record AchievementFacts(bool WelcomeCompleted, long CheckIns, long DiaryDays,
    string[] CompletedDialogues)
{
    public int DialogueCount => CompletedDialogues.Length + (WelcomeCompleted ? 1 : 0);
}

internal sealed record AchievementRule(AchievementDefinition Definition, Func<AchievementFacts, bool>? IsMet, bool ClientCanUnlock);

internal static class AchievementCatalog
{
    // Keep IDs stable so existing unlocks survive catalog updates. Rarity: 0 common, 1 rare, 2 legendary.
    public static readonly AchievementRule[] Rules =
    [
        new(new("welcome_dialogue", "Впервые встретиться со свинкой", "Добро пожаловать!", 0), f => f.WelcomeCompleted, true),
        new(new("dialogues_5", "Пройти 5 диалогов со свинкой", "Дружеские отношения", 0), f => f.DialogueCount >= 5, true),
        new(new("dialogues_20", "Пройти 20 диалогов со свинкой", "Взаимопонимание", 0), f => f.DialogueCount >= 20, true),
        new(new("first_check_in", "Отметить свой 1-ый день", "На старт!", 0), f => f.CheckIns >= 1, true),
        new(new("check_ins_10", "Отметить свой 10-ый день", "Начало конца", 0), f => f.CheckIns >= 10, true),
        new(new("check_ins_25", "Отметить свой 25-ый день", "Ещё много...", 0), f => f.CheckIns >= 25, true),
        new(new("first_diary", "Впервые написать в дневнике", "Летопись", 0), f => f.DiaryDays >= 1, true),
        new(new("clear_night", "Впервые увидеть ясную ночь", "Красивая луна, правда?", 0), null, true),
        new(new("first_snow", "Впервые увидеть снег", "Ура! Первый снег!", 0), null, true),
        new(new("cipher_1", "Разгадать 1 шифр", "Интересно...", 0), null, false),
        new(new("first_money", "Впервые получить деньги", "Наконец-то карманные деньги", 0), null, false),
        new(new("first_ticket", "Впервые получить билетик", "Надеюсь он не стоит 50000...", 0), null, false),
        new(new("check_ins_50", "Отметить свой 50-ый день", "Уже неплохо!", 1), f => f.CheckIns >= 50, true),
        new(new("check_ins_100", "Отметить свой 100-ый день", "Время довольно быстро идёт", 1), f => f.CheckIns >= 100, true),
        new(new("dialogues_35", "Пройти 35 диалогов со свинкой", "Хороший друг", 1), f => f.DialogueCount >= 35, true),
        new(new("dialogues_50", "Пройти 50 диалогов со свинкой", "А он ничо такой...", 1), f => f.DialogueCount >= 50, true),
        new(new("cipher_3", "Разгадать 3 шифра", "Это так волнительно...", 1), null, false),
        new(new("swing", "Раскачать качельку", "Смотри не улети!", 1), null, false),
        new(new("first_gems", "Получить первые гемы", "Это что такое?", 1), null, false),
        new(new("shake_snow", "Впервые потрясти телефон и осыпать снег с кнопок", "Ты тряси тряси смартфон", 1), null, true),
        new(new("check_ins_180", "Отметить свой 180-ый день", "Ещё немного...", 2), f => f.CheckIns >= 180, true),
        new(new("final_check_in", "Отметить свой последний день", "Вместе, навсегда.", 2), f => f.CheckIns >= 240, true),
        new(new("dialogues_100", "Пройти 100 диалогов со свинкой", "Лучшие друзья", 2), f => f.DialogueCount >= 100, true),
        new(new("dialogues_200", "Пройти 200 диалогов со свинкой", "Я буду скучать...", 2), f => f.DialogueCount >= 200, true),
        new(new("cipher_7", "Разгадать 7 шифров", "Называй меня мастер", 2), null, false),
        new(new("minigames", "Открыть доступ к мини-играм", "Я ждал этого 4, нет, 5 тысяч лет!", 2), null, false)
    ];

    public static AchievementDefinition[] Definitions { get; } = Rules.Select(rule => rule.Definition).ToArray();
    public static string[] ClientAchievements { get; } = Rules.Where(rule => rule.ClientCanUnlock).Select(rule => rule.Definition.Id).ToArray();
}
