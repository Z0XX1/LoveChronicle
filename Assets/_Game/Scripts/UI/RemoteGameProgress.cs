using System;
using System.Collections;
using System.Linq;
using LoveChronicle.Identity;
using UnityEngine;

namespace LoveChronicle.UI
{
    public static class RemoteGameProgress
    {
        private static RemoteGameState _state;
        private static string _profile;
        private static bool _syncing;
        private static int _syncGeneration;
        private static string _lastSavedJson;
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            _state = null;
            _profile = null;
            _syncing = false;
            _syncGeneration = 0;
            _lastSavedJson = null;
            Changed = null;
        }

        private static RemoteGameState State
        {
            get
            {
                DeviceIdentity.Initialize();
                if (_state != null && _profile == DeviceIdentity.ProfileId) return _state;
                _profile = DeviceIdentity.ProfileId;
                var json = PlayerPrefs.GetString(Key, "");
                _lastSavedJson = json;
                try { _state = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<RemoteGameState>(json); }
                catch (ArgumentException) { _state = null; }
                _state ??= new RemoteGameState();
                _state.environment ??= new RemoteEnvironment();
                _state.dialogues ??= Array.Empty<AuthoredDialogue>();
                _state.runs ??= Array.Empty<AuthoredRun>();
                return _state;
            }
        }

        private static string Key => "LoveChronicle.RemoteGame.v1." + _profile;
        public static RemoteEnvironment Environment => State.environment;
        public static AuthoredDialogue NextDialogue => Array.Find(State.dialogues, script => script.published && FindRun(script.id) is { completed: false }) ??
            Array.Find(State.dialogues, script => script.published && FindRun(script.id)?.completed != true);
        public static AuthoredRun FindRun(string dialogueId) => Array.Find(State.runs, run => run.dialogueId == dialogueId);
        public static void RestoreDialogueAchievements()
        {
            var completed = State.runs.Where(run => run.completed).Select(run => run.dialogueId).Distinct().Count();
            if (DialogueProgress.Load() != null)
                completed++;
            AchievementProgress.RestoreDialogueMilestones(completed);
        }

        public static AuthoredRun Begin(AuthoredDialogue script)
        {
            var run = FindRun(script.id);
            if (run != null) return run;
            run = new AuthoredRun { dialogueId = script.id, currentNodeId = script.startNodeId };
            State.runs = State.runs.Append(run).ToArray();
            Save();
            return run;
        }

        public static void Advance(AuthoredRun run, AuthoredNode node, int answerIndex)
        {
            if (node.answers.Length > 0)
            {
                run.choices = run.choices.Append(new AuthoredChoice { nodeId = node.id, answerIndex = answerIndex }).ToArray();
            }
            run.currentNodeId = node.GetNext(answerIndex);
            run.stepCount++;
            run.completed = string.IsNullOrEmpty(run.currentNodeId);
            Save();
            if (run.completed) RestoreDialogueAchievements();
        }

        public static IEnumerator Sync(EnvironmentReport environment = null)
        {
            if (_syncing) yield break;
            _syncing = true;
            var generation = ++_syncGeneration;
            try
            {
                var state = State;
                var profile = _profile;
                RemoteGameState remote = null;
                var payload = new GameSyncPayload { profileId = profile, deviceId = DeviceIdentity.DeviceId, environment = environment,
                    runs = state.runs.Where(run => run.syncedStepCount < run.stepCount && state.dialogues.Any(script => script.id == run.dialogueId)).Take(500).ToArray() };
                yield return GameServer.Send<RemoteGameState>("/api/v1/game/sync", "POST", payload, false, (result, _) => remote = result);
                if (generation != _syncGeneration || remote?.success != true || profile != DeviceIdentity.ProfileId) yield break;
                if (remote.environment != null) state.environment = remote.environment;
                state.dialogues = remote.dialogues ?? Array.Empty<AuthoredDialogue>();
                state.runs = state.runs.Where(run => state.dialogues.Any(script => script.id == run.dialogueId)).ToArray();
                foreach (var run in remote.runs ?? Array.Empty<AuthoredRun>())
                {
                    var local = FindRun(run.dialogueId);
                    if (local == null)
                    {
                        run.syncedStepCount = run.stepCount;
                        state.runs = state.runs.Append(run).ToArray();
                    }
                    else
                    {
                        local.syncedStepCount = Math.Max(local.syncedStepCount, run.stepCount);
                        if (run.stepCount >= local.stepCount)
                        {
                            local.currentNodeId = run.currentNodeId;
                            local.stepCount = run.stepCount;
                            local.choices = run.choices;
                            local.completed = run.completed;
                        }
                    }
                }
                Save();
                RestoreDialogueAchievements();
            }
            finally { if (generation == _syncGeneration) _syncing = false; }
        }

        public static void CancelSync()
        {
            _syncGeneration++;
            _syncing = false;
        }


        private static void Save()
        {
            var json = JsonUtility.ToJson(_state);
            if (json == _lastSavedJson) return;
            _lastSavedJson = json;
            PlayerPrefs.SetString(Key, json);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }
}
