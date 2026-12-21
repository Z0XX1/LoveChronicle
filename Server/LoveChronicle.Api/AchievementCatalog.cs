namespace LoveChronicle.Api;

public sealed record AchievementDefinition(string Id, string Text);

internal sealed record AchievementFacts(bool WelcomeCompleted, long CheckIns, long DiaryDays,
    string[] CompletedDialogues, long Secrets);

internal sealed record AchievementRule(AchievementDefinition Definition, Func<AchievementFacts, bool> IsMet);

internal static class AchievementCatalog
{
    // Add new achievements here. Keep IDs stable so saved unlocks survive server updates.
    public static readonly AchievementRule[] Rules =
    [
        new(new("welcome_dialogue", "Пройти вступительный диалог со свинкой"), facts => facts.WelcomeCompleted),
        new(new("first_check_in", "Отметить свой 1-ый день"), facts => facts.CheckIns >= 1)
    ];

    public static AchievementDefinition[] Definitions { get; } = Rules.Select(rule => rule.Definition).ToArray();
}
