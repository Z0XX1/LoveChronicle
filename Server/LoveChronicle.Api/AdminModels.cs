namespace LoveChronicle.Api;

public sealed record EnvironmentOverride(int Weather = -1, int TimeOfDay = -1, int Season = -1, long Revision = 0);
public sealed record EnvironmentReport(int Weather, int TimeOfDay, int Season);
public sealed record EnvironmentStatus(EnvironmentOverride Settings, EnvironmentReport? Current, string LastSeenUtc);
public sealed record AdminDiaryName(string Text);
public sealed record AdminDiaryEntry(string Text);

public sealed record DialogueAnswer(string Text, string NextNodeId);
public sealed record DialogueNode(string Id, string Text, int Emotion, string NextNodeId, DialogueAnswer[] Answers);
public sealed record AuthoredDialogue(string Id, string Title, string StartNodeId, DialogueNode[] Nodes, bool Published = false,
    string CreatedAtUtc = "", string UpdatedAtUtc = "");
public sealed record DialogueChoice(string NodeId, int AnswerIndex);
public sealed record DialogueRun(string DialogueId, string CurrentNodeId, bool Completed, DialogueChoice[] Choices, int StepCount = 0);
public sealed record GameSyncRequest(string ProfileId, string DeviceId, EnvironmentReport? Environment, DialogueRun[]? Runs);
public sealed record GameSyncResponse(bool Success, EnvironmentOverride Environment, AuthoredDialogue[] Dialogues, DialogueRun[] Runs);

public sealed record AdminDashboard(bool Success, EnvironmentStatus Environment, DiarySyncResponse? Diary,
    AuthoredDialogue[] Dialogues, DialogueRun[] Runs, WelcomeDialogueProgress? WelcomeDialogue, int RemainingDays,
    AchievementSnapshot PlayerAchievements, AchievementSnapshot AdminAchievements);
