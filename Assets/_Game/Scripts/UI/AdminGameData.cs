using System;
using LoveChronicle.Diary;

namespace LoveChronicle.UI
{
    [Serializable] public sealed class RemoteEnvironment
    {
        public int weather = -1;
        public int timeOfDay = -1;
        public int season = -1;
        public long revision;

    }

    [Serializable] public sealed class EnvironmentReport
    {
        public int weather;
        public int timeOfDay;
        public int season;
    }

    [Serializable] public sealed class EnvironmentStatus
    {
        public RemoteEnvironment settings;
        public EnvironmentReport current;
        public string lastSeenUtc;
    }

    [Serializable] public sealed class AuthoredAnswer
    {
        public string text = "";
        public string nextNodeId = "default";
    }

    [Serializable] public sealed class AuthoredNode
    {
        public string id;
        public string text = "";
        public int emotion = 1;
        public string nextNodeId = "";
        public AuthoredAnswer[] answers = Array.Empty<AuthoredAnswer>();

        public string GetNext(int answerIndex) => answerIndex < 0 || answers[answerIndex].nextNodeId == "default"
            ? nextNodeId : answers[answerIndex].nextNodeId;
    }

    [Serializable] public sealed class AuthoredDialogue
    {
        public string id;
        public string title = "";
        public string startNodeId;
        public AuthoredNode[] nodes = Array.Empty<AuthoredNode>();
        public bool published;
        public string createdAtUtc;
        public string updatedAtUtc;

        public AuthoredNode FindNode(string nodeId) => Array.Find(nodes, node => node.id == nodeId);
    }

    [Serializable] public sealed class AuthoredChoice
    {
        public string nodeId;
        public int answerIndex;
    }

    [Serializable] public sealed class AuthoredRun
    {
        public string dialogueId;
        public string currentNodeId;
        public bool completed;
        public AuthoredChoice[] choices = Array.Empty<AuthoredChoice>();
        public int stepCount;
        public int syncedStepCount = -1;
    }

    [Serializable] public sealed class GameSyncPayload
    {
        public string profileId;
        public string deviceId;
        public EnvironmentReport environment;
        public AuthoredRun[] runs;
    }

    [Serializable] public sealed class RemoteGameState
    {
        public bool success;
        public RemoteEnvironment environment = new RemoteEnvironment();
        public AuthoredDialogue[] dialogues = Array.Empty<AuthoredDialogue>();
        public AuthoredRun[] runs = Array.Empty<AuthoredRun>();
    }

    [Serializable] public sealed class AdminDashboard
    {
        public bool success;
        public EnvironmentStatus environment;
        public DiarySyncResponse diary;
        public AuthoredDialogue[] dialogues;
        public AuthoredRun[] runs;
        public WelcomeDialogueProgress welcomeDialogue;
        public int remainingDays;
        public AchievementSnapshot playerAchievements;
        public AchievementSnapshot adminAchievements;
    }
}
