using System;
using System.Collections;
using System.IO;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const int CareerSaveVersion = 4;
    private const float CareerAutosaveSeconds = 5f;
    private float nextCareerAutosaveAt;
#if UNITY_EDITOR
    private const string CareerHotReloadSessionKey =
        "ShowMeTheRap.CareerHotReloadPending";
#endif

    [Serializable]
    private sealed class CareerSaveData
    {
        public int version = CareerSaveVersion;
        public string savedAtUtc = "";
        public string playerId = "";

        public int briefIndex;
        public int beatIndex;
        public int selectedPublisher = -1;
        public bool firstSongTutorialComplete;
        public bool taskUnread;
        public bool contactsUnread;
        public bool internetStudioActive;

        public int cash;
        public int fans;
        public int streetReputation;
        public int internetTraffic;
        public int labelHealth;
        public int daysLeft;
        public int releaseCount;
        public int undergroundChartRank;
        public int undergroundChartScore;
        public int bestReleaseRating;
        public int cumulativeReleaseIncome;
        public int releaseControversyScore;
        public int playerStyleWeirdness;
        public int protagonistDeadpan;
        public int protagonistWeird;
        public int protagonistSavage;

        public bool[] completedTasks;
        public int[] completedTaskScores;
        public int[] completedTaskVocalScores;
        public int[] completedTaskBeatScores;
        public int[] completedTaskAttempts;
        public string[] completedTaskGrades;
        public string[] completedTaskBossComments;
        public string[] completedTaskAudienceComments;
        public float[] completedTaskVocalOffsets;
        public int[] labelObjectiveTiers;
        public int[] recentReleasePlays;
        public int[] recentReleaseRatings;
        public int[] recentReleaseControversy;

        public bool bassTrackUnlocked;
        public bool autoToneUnlocked;
        public bool autoToneEnabled;
        public int melodyInstrument;
        public bool[] melodyInstrumentUnlocked;
        public bool[] soundUnlocked;
        public bool[] storePurchased;
        public bool[] gearEquipped;
        public int[] beatBpms;
        public bool oldSchoolDrumKitUnlocked;
        public bool oldSchoolDrumKitEquipped;
        public bool firstReleaseKitEventPending;
        public bool djMikeContactUnlocked;
        public bool djMikeContactNew;
        public int djMikeResponseRevealCount;

        public bool producerContact1Complete;
        public bool producerContact2Complete;
        public bool producerContact3Complete;
        public bool producerArrivalComplete;
        public int endingReunion;
        public int endingFuture;

        public int djMikeDialogueStep;
        public int[] djMikeDialogueChoices;
        public int dreamDialogueStep;
        public int[] dreamDialogueChoices;
        public int dreamDialogueRevealCount;
        public int dreamAmbitionChoice;
        public int heartbreakDialogueStep;
        public int[] heartbreakDialogueChoices;
        public int heartbreakDialogueRevealCount;

        public bool anonymousContactUnlocked;
        public bool anonymousContactUnread;
        public int anonymousDialogueStep;
        public int anonymousDialogueChoice = -1;
        public bool anonymousHeartbreakJokeUnlocked;
        public int anonymousHeartbreakDialogueStep;
        public int anonymousHeartbreakDialogueChoice = -1;
        public bool anonymousTrack05Unlocked;
        public bool track05InvitePending;
        public int anonymousTrack05DialogueStep;
        public int anonymousTrack05DialogueChoice = -1;
        public bool track05MissionAccepted;
        public bool track05BeatActive;
        public bool track05DemoSubmitted;
        public int track05ReviewTier;
        public int track05SubmittedMelodyNotes;

        public bool feyaArrivalPending;
        public bool feyaArrivalWasActive;
        public int feyaArrivalChoice = -1;
        public bool dissContactNew;
        public bool listenerContactNew;
        public bool dissRewardClaimed;
        public bool dissStoryComplete;

        public bool[] careerEventSeen;
        public bool careerEventPending;
        public bool careerEventResolved;
        public int careerEventIndex = -1;
        public string careerEventResult = "";
        public bool freestyleContactUnread;
        public bool producerCollabActive;
        public bool producerCollabReleased;
        public bool producerCollabSucceeded;
        public bool producerContactUnread;
        public bool producerContactAccepted;
        public bool producerFeatStoryComplete;
        public int producerFeatDialogueStep;
        public int[] producerFeatDialogueChoices;
    }

    private void OnEnable()
    {
#if UNITY_EDITOR
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -=
            MarkCareerHotReloadPending;
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload +=
            MarkCareerHotReloadPending;
        if (Application.isPlaying &&
            UnityEditor.SessionState.GetBool(CareerHotReloadSessionKey, false))
        {
            UnityEditor.SessionState.EraseBool(CareerHotReloadSessionKey);
            StartCoroutine(RestoreCareerAfterHotReload());
        }
#endif
    }

    private void OnDisable()
    {
#if UNITY_EDITOR
        if (Application.isPlaying && UnityEditor.EditorApplication.isCompiling)
            UnityEditor.SessionState.SetBool(CareerHotReloadSessionKey, true);
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -=
            MarkCareerHotReloadPending;
#endif
    }

#if UNITY_EDITOR
    private static void MarkCareerHotReloadPending()
    {
        if (Application.isPlaying)
            UnityEditor.SessionState.SetBool(CareerHotReloadSessionKey, true);
    }

    private IEnumerator RestoreCareerAfterHotReload()
    {
        // Wait until Unity has rebound scene objects and AudioSources to the
        // freshly loaded assembly, then restore non-serialized archive data.
        yield return null;
        if (!Application.isPlaying) yield break;
        TryLoadCareerProgress();
    }
#endif

    private static bool CareerSaveSuppressedForHotReload()
    {
#if UNITY_EDITOR
        return UnityEditor.EditorApplication.isCompiling ||
               UnityEditor.SessionState.GetBool(
                   CareerHotReloadSessionKey, false);
#else
        return false;
#endif
    }

    private static string CareerSavePath()
    {
        return Path.Combine(Application.persistentDataPath,
            "undergo_career_v1.json");
    }

    private static string CareerSaveBackupPath()
    {
        return CareerSavePath() + ".bak";
    }

    private static string CareerArchiveAudioDirectory()
    {
        return Path.Combine(Application.persistentDataPath, "archive_audio");
    }

    private static string CareerArchiveAudioPath(int task, string stem)
    {
        return Path.Combine(CareerArchiveAudioDirectory(),
            $"task_{task:00}_{stem}.wav");
    }

    private void PersistTaskArchiveAudio(int task, AudioClip beat,
        AudioClip vocal)
    {
        if (task < 0 || task >= completedTaskBeatClips.Length) return;
        try
        {
            Directory.CreateDirectory(CareerArchiveAudioDirectory());
            PersistTaskArchiveStem(CareerArchiveAudioPath(task, "beat"), beat);
            PersistTaskArchiveStem(CareerArchiveAudioPath(task, "vocal"), vocal);
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Task {task} archive audio could not be saved: " +
                             exception.Message);
        }
    }

    private static void PersistTaskArchiveStem(string path, AudioClip clip)
    {
        if (clip == null)
        {
            if (File.Exists(path)) File.Delete(path);
            return;
        }
        WavAudioFile.Write(clip, path);
    }

    private void LoadCareerArchiveAudio()
    {
        for (var task = 0; task < completedTasks.Length &&
             task < completedTaskBeatClips.Length; task++)
        {
            if (!completedTasks[task]) continue;
            try
            {
                if (completedTaskBeatClips[task] == null)
                    completedTaskBeatClips[task] = WavAudioFile.Read(
                        CareerArchiveAudioPath(task, "beat"),
                        "Archive Beat " + task);
                if (completedTaskVocalClips[task] == null)
                    completedTaskVocalClips[task] = WavAudioFile.Read(
                        CareerArchiveAudioPath(task, "vocal"),
                        "Archive Vocal " + task);
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Task {task} archive audio could not be " +
                                 $"restored: {exception.Message}");
            }
        }
    }

    private void UpdateCareerAutosave()
    {
        if (showingPrologue || string.IsNullOrWhiteSpace(playerId) ||
            Time.unscaledTime < nextCareerAutosaveAt)
            return;
        nextCareerAutosaveAt = Time.unscaledTime + CareerAutosaveSeconds;
        SaveCareerProgress();
    }

    private void SaveCareerProgress()
    {
        if (showingPrologue || string.IsNullOrWhiteSpace(playerId)) return;
        var data = BuildCareerSaveData();
        var path = CareerSavePath();
        var existing = ReadCareerSave(path);
        if (CareerSaveIsSupported(existing) &&
            existing.version == data.version &&
            string.Equals(existing.playerId, data.playerId,
                StringComparison.OrdinalIgnoreCase))
            PreserveArchiveMetadata(data, existing);
        var temporaryPath = path + ".tmp";
        var backupPath = CareerSaveBackupPath();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path) ??
                                      Application.persistentDataPath);
            File.WriteAllText(temporaryPath,
                JsonUtility.ToJson(data, true));
            if (File.Exists(path))
            {
                try
                {
                    File.Replace(temporaryPath, path, backupPath, true);
                }
                catch
                {
                    File.Copy(path, backupPath, true);
                    File.Copy(temporaryPath, path, true);
                    File.Delete(temporaryPath);
                }
            }
            else
            {
                File.Move(temporaryPath, path);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Career autosave failed: {exception.Message}");
        }
    }

    private CareerSaveData BuildCareerSaveData()
    {
        ReconcileCareerProgress();
        return new CareerSaveData
        {
            savedAtUtc = DateTime.UtcNow.ToString("O"),
            playerId = playerId,
            briefIndex = briefIndex,
            beatIndex = beatIndex,
            selectedPublisher = selectedPublisher,
            firstSongTutorialComplete = firstSongTutorialComplete,
            taskUnread = taskUnread,
            contactsUnread = contactsUnread,
            internetStudioActive = internetStudioActive,
            cash = cash,
            fans = fans,
            streetReputation = streetReputation,
            internetTraffic = internetTraffic,
            labelHealth = labelHealth,
            daysLeft = daysLeft,
            releaseCount = releaseCount,
            undergroundChartRank = undergroundChartRank,
            undergroundChartScore = undergroundChartScore,
            bestReleaseRating = bestReleaseRating,
            cumulativeReleaseIncome = cumulativeReleaseIncome,
            releaseControversyScore = releaseControversyScore,
            playerStyleWeirdness = playerStyleWeirdness,
            protagonistDeadpan = protagonistDeadpan,
            protagonistWeird = protagonistWeird,
            protagonistSavage = protagonistSavage,
            completedTasks = (bool[])completedTasks.Clone(),
            completedTaskScores = (int[])completedTaskScores.Clone(),
            completedTaskVocalScores = (int[])completedTaskVocalScores.Clone(),
            completedTaskBeatScores = (int[])completedTaskBeatScores.Clone(),
            completedTaskAttempts = (int[])completedTaskAttempts.Clone(),
            completedTaskGrades = (string[])completedTaskGrades.Clone(),
            completedTaskBossComments = (string[])completedTaskBossComments.Clone(),
            completedTaskAudienceComments = (string[])completedTaskAudienceComments.Clone(),
            completedTaskVocalOffsets = (float[])completedTaskVocalOffsets.Clone(),
            labelObjectiveTiers = (int[])labelObjectiveTiers.Clone(),
            recentReleasePlays = recentReleasePlays.ToArray(),
            recentReleaseRatings = recentReleaseRatings.ToArray(),
            recentReleaseControversy = recentReleaseControversy.ToArray(),
            bassTrackUnlocked = bassTrackUnlocked,
            autoToneUnlocked = autoToneUnlocked,
            autoToneEnabled = autoToneEnabled,
            melodyInstrument = melodyInstrument,
            melodyInstrumentUnlocked = (bool[])melodyInstrumentUnlocked.Clone(),
            soundUnlocked = (bool[])soundUnlocked.Clone(),
            storePurchased = (bool[])storePurchased.Clone(),
            gearEquipped = (bool[])gearEquipped.Clone(),
            beatBpms = (int[])beatBpms.Clone(),
            oldSchoolDrumKitUnlocked = oldSchoolDrumKitUnlocked,
            oldSchoolDrumKitEquipped = oldSchoolDrumKitEquipped,
            firstReleaseKitEventPending = firstReleaseKitEventPending ||
                                          firstReleaseKitEventActive,
            djMikeContactUnlocked = djMikeContactUnlocked,
            djMikeContactNew = djMikeContactNew,
            djMikeResponseRevealCount = djMikeResponseRevealCount,
            producerContact1Complete = storyFlags.producerContact1Complete,
            producerContact2Complete = storyFlags.producerContact2Complete,
            producerContact3Complete = storyFlags.producerContact3Complete,
            producerArrivalComplete = storyFlags.producerArrivalComplete,
            endingReunion = ending.reunion,
            endingFuture = ending.future,
            djMikeDialogueStep = djMikeDialogueStep,
            djMikeDialogueChoices = (int[])djMikeDialogueChoices.Clone(),
            dreamDialogueStep = dreamDialogueStep,
            dreamDialogueChoices = (int[])dreamDialogueChoices.Clone(),
            dreamDialogueRevealCount = dreamDialogueRevealCount,
            dreamAmbitionChoice = (int)dreamAmbitionChoice,
            heartbreakDialogueStep = heartbreakDialogueStep,
            heartbreakDialogueChoices = (int[])heartbreakDialogueChoices.Clone(),
            heartbreakDialogueRevealCount = heartbreakDialogueRevealCount,
            anonymousContactUnlocked = anonymousContactUnlocked,
            anonymousContactUnread = anonymousContactUnread,
            anonymousDialogueStep = anonymousDialogueStep,
            anonymousDialogueChoice = anonymousDialogueChoice,
            anonymousHeartbreakJokeUnlocked = anonymousHeartbreakJokeUnlocked,
            anonymousHeartbreakDialogueStep = anonymousHeartbreakDialogueStep,
            anonymousHeartbreakDialogueChoice = anonymousHeartbreakDialogueChoice,
            anonymousTrack05Unlocked = anonymousTrack05Unlocked,
            track05InvitePending = track05InvitePending,
            anonymousTrack05DialogueStep = anonymousTrack05DialogueStep,
            anonymousTrack05DialogueChoice = anonymousTrack05DialogueChoice,
            track05MissionAccepted = track05MissionAccepted,
            track05BeatActive = track05BeatActive,
            track05DemoSubmitted = track05DemoSubmitted,
            track05ReviewTier = track05ReviewTier,
            track05SubmittedMelodyNotes = track05SubmittedMelodyNotes,
            feyaArrivalPending = feyaArrivalPending,
            feyaArrivalWasActive = feyaArrivalActive,
            feyaArrivalChoice = feyaArrivalChoice,
            dissContactNew = dissContactNew,
            listenerContactNew = listenerContactNew,
            dissRewardClaimed = dissRewardClaimed,
            dissStoryComplete = dissStoryComplete,
            careerEventSeen = (bool[])careerEventSeen.Clone(),
            careerEventPending = careerEventPending,
            careerEventResolved = careerEventResolved,
            careerEventIndex = careerEventIndex,
            careerEventResult = careerEventResult,
            freestyleContactUnread = freestyleContactUnread,
            producerCollabActive = producerCollabActive,
            producerCollabReleased = producerCollabReleased,
            producerCollabSucceeded = producerCollabSucceeded,
            producerContactUnread = producerContactUnread,
            producerContactAccepted = producerContactAccepted,
            producerFeatStoryComplete = producerFeatStoryComplete,
            producerFeatDialogueStep = producerFeatDialogueStep,
            producerFeatDialogueChoices = (int[])producerFeatDialogueChoices.Clone()
        };
    }

    private bool TryLoadCareerProgress()
    {
        var data = ReadCareerSave(CareerSavePath());
        if (!CareerSaveIsSupported(data))
            data = ReadCareerSave(CareerSaveBackupPath());
        if (!CareerSaveIsSupported(data))
            return false;
        ApplyCareerSaveData(data);
        LoadCareerArchiveAudio();
        // Persist migrations immediately so the contradictory v1 snapshot
        // cannot become the next backup when the application closes.
        SaveCareerProgress();
        nextCareerAutosaveAt = Time.unscaledTime + CareerAutosaveSeconds;
        Debug.Log($"Career save loaded for {playerId} from " +
                  $"{data.savedAtUtc}.");
        return true;
    }

    private static bool CareerSaveIsSupported(CareerSaveData data)
    {
        return data != null && data.version >= 1 &&
               data.version <= CareerSaveVersion &&
               !string.IsNullOrWhiteSpace(data.playerId);
    }

    private static CareerSaveData ReadCareerSave(string path)
    {
        if (!File.Exists(path)) return null;
        try
        {
            var json = File.ReadAllText(path);
            return string.IsNullOrWhiteSpace(json)
                ? null
                : JsonUtility.FromJson<CareerSaveData>(json);
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"Career save could not be read: {exception.Message}");
            return null;
        }
    }

    private void ApplyCareerSaveData(CareerSaveData data)
    {
        playerId = data.playerId.Trim().ToUpperInvariant();
        showingPrologue = false;
        prologuePage = 0;
        stage = Stage.Brief;
        phoneOpen = false;
        settingsOpen = false;
        storeOpen = false;
        notebookOpen = false;
        cityMapOpen = false;
        dissBattleOpen = false;
        internetStudioActive = data.internetStudioActive;
        freeSessionMode = false;
        beatWorkspaceNeedsFreshStart = true;
        selectedPublisher = data.selectedPublisher;
        briefIndex = Mathf.Clamp(data.briefIndex, 0, briefs.Length - 1);
        beatIndex = Mathf.Clamp(data.beatIndex, 0, beatNames.Length - 1);
        firstSongTutorialComplete = data.firstSongTutorialComplete;
        tutorialRunActive = false;
        taskUnread = data.taskUnread;
        contactsUnread = data.contactsUnread;

        cash = Mathf.Max(0, data.cash);
        fans = Mathf.Max(0, data.fans);
        streetReputation = Mathf.Max(0, data.streetReputation);
        internetTraffic = Mathf.Max(0, data.internetTraffic);
        labelHealth = Mathf.Clamp(data.labelHealth, 0, 100);
        daysLeft = Mathf.Max(0, data.daysLeft);
        releaseCount = Mathf.Max(0, data.releaseCount);
        undergroundChartRank = Mathf.Max(0, data.undergroundChartRank);
        undergroundChartScore = Mathf.Clamp(data.undergroundChartScore, 0, 100);
        bestReleaseRating = Mathf.Clamp(data.bestReleaseRating, 0, 100);
        cumulativeReleaseIncome = Mathf.Max(0, data.cumulativeReleaseIncome);
        releaseControversyScore = Mathf.Clamp(data.releaseControversyScore, 0, 100);
        playerStyleWeirdness = Mathf.Clamp(data.playerStyleWeirdness, 0, 100);
        protagonistDeadpan = Mathf.Max(0, data.protagonistDeadpan);
        protagonistWeird = Mathf.Max(0, data.protagonistWeird);
        protagonistSavage = Mathf.Max(0, data.protagonistSavage);

        CopySaveArray(data.completedTasks, completedTasks);
        CopySaveArray(data.completedTaskScores, completedTaskScores);
        CopySaveArray(data.completedTaskVocalScores, completedTaskVocalScores);
        CopySaveArray(data.completedTaskBeatScores, completedTaskBeatScores);
        CopySaveArray(data.completedTaskAttempts, completedTaskAttempts);
        CopySaveArray(data.completedTaskGrades, completedTaskGrades);
        CopySaveArray(data.completedTaskBossComments, completedTaskBossComments);
        CopySaveArray(data.completedTaskAudienceComments,
            completedTaskAudienceComments);
        CopySaveArray(data.completedTaskVocalOffsets, completedTaskVocalOffsets);
        CopySaveArray(data.labelObjectiveTiers, labelObjectiveTiers);
        ReconcileCareerProgress();
        ReplaceSaveList(recentReleasePlays, data.recentReleasePlays);
        ReplaceSaveList(recentReleaseRatings, data.recentReleaseRatings);
        ReplaceSaveList(recentReleaseControversy,
            data.recentReleaseControversy);

        bassTrackUnlocked = data.bassTrackUnlocked;
        autoToneUnlocked = data.autoToneUnlocked;
        autoToneEnabled = autoToneUnlocked && data.autoToneEnabled;
        CopySaveArray(data.melodyInstrumentUnlocked,
            melodyInstrumentUnlocked, true);
        CopySaveArray(data.soundUnlocked, soundUnlocked, true);
        CopySaveArray(data.storePurchased, storePurchased);
        CopySaveArray(data.gearEquipped, gearEquipped);
        CopySaveArray(data.beatBpms, beatBpms);
        melodyInstrument = Mathf.Clamp(data.melodyInstrument, 0,
            melodyInstrumentUnlocked.Length - 1);
        if (!melodyInstrumentUnlocked[melodyInstrument]) melodyInstrument = 0;
        oldSchoolDrumKitUnlocked = data.oldSchoolDrumKitUnlocked;
        oldSchoolDrumKitEquipped = oldSchoolDrumKitUnlocked &&
                                   data.oldSchoolDrumKitEquipped;
        firstReleaseKitEventPending = data.firstReleaseKitEventPending &&
                                      !oldSchoolDrumKitUnlocked;
        firstReleaseKitEventActive = false;
        if (data.version < 2 && completedTasks[0] &&
            firstReleaseKitEventPending)
        {
            // The old safe-load path returned to the studio but left this
            // release-only presentation pending forever. Preserve its reward
            // when migrating instead of making the recovered career lose the
            // kit or replay the opening song.
            firstReleaseKitEventPending = false;
            oldSchoolDrumKitUnlocked = true;
            oldSchoolDrumKitEquipped = true;
            LoadOldSchoolDrumKitSounds();
        }
        djMikeContactUnlocked = data.djMikeContactUnlocked ||
                                completedTasks[0];
        djMikeContactNew = data.djMikeContactNew;
        djMikeResponseRevealCount = Mathf.Max(0,
            data.djMikeResponseRevealCount);

        storyFlags.producerContact1Complete = data.producerContact1Complete;
        storyFlags.producerContact2Complete = data.producerContact2Complete;
        storyFlags.producerContact3Complete = data.producerContact3Complete;
        storyFlags.producerArrivalComplete = data.producerArrivalComplete ||
                                             data.feyaArrivalChoice >= 0;
        ending.reunion = Mathf.Max(0, data.endingReunion);
        ending.future = Mathf.Max(0, data.endingFuture);
        djMikeDialogueStep = Mathf.Max(0, data.djMikeDialogueStep);
        CopySaveArray(data.djMikeDialogueChoices, djMikeDialogueChoices);
        if (data.version < 2 && completedTasks[0] &&
            djMikeDialogueStep >= 3)
        {
            // v1 did not persist reveal progress. A step-3 snapshot means all
            // replies were already chosen, even if its legacy choice array was
            // captured as -1. Normalize it and finish the final reveal so the
            // restored Street Story assignment remains available.
            for (var index = 0; index < djMikeDialogueChoices.Length; index++)
                if (djMikeDialogueChoices[index] < 0)
                    djMikeDialogueChoices[index] = 0;
            djMikeResponseRevealCount = DjMikeResponseLines(2,
                djMikeDialogueChoices[2]).Count;
        }
        dreamDialogueStep = Mathf.Max(0, data.dreamDialogueStep);
        CopySaveArray(data.dreamDialogueChoices, dreamDialogueChoices);
        dreamDialogueRevealCount = Mathf.Max(0,
            data.dreamDialogueRevealCount);
        dreamAmbitionChoice = (DreamAmbitionChoice)Mathf.Clamp(
            data.dreamAmbitionChoice, 0, 3);
        heartbreakDialogueStep = Mathf.Max(0, data.heartbreakDialogueStep);
        CopySaveArray(data.heartbreakDialogueChoices,
            heartbreakDialogueChoices);
        heartbreakDialogueRevealCount = Mathf.Max(0,
            data.heartbreakDialogueRevealCount);

        anonymousContactUnlocked = data.anonymousContactUnlocked;
        anonymousContactUnread = data.anonymousContactUnread;
        anonymousDialogueStep = Mathf.Max(0, data.anonymousDialogueStep);
        anonymousDialogueChoice = data.anonymousDialogueChoice;
        anonymousHeartbreakJokeUnlocked = data.anonymousHeartbreakJokeUnlocked;
        anonymousHeartbreakDialogueStep = Mathf.Max(0,
            data.anonymousHeartbreakDialogueStep);
        anonymousHeartbreakDialogueChoice =
            data.anonymousHeartbreakDialogueChoice;
        anonymousTrack05Unlocked = data.anonymousTrack05Unlocked;
        track05InvitePending = data.track05InvitePending;
        anonymousTrack05DialogueStep = Mathf.Max(0,
            data.anonymousTrack05DialogueStep);
        anonymousTrack05DialogueChoice = data.anonymousTrack05DialogueChoice;
        track05MissionAccepted = data.track05MissionAccepted;
        track05BeatActive = data.track05BeatActive && !data.track05DemoSubmitted;
        track05DemoSubmitted = data.track05DemoSubmitted;
        track05ReviewTier = Mathf.Clamp(data.track05ReviewTier, 0, 2);
        track05SubmittedMelodyNotes = Mathf.Max(0,
            data.track05SubmittedMelodyNotes);

        feyaArrivalActive = false;
        feyaArrivalPending = !storyFlags.producerArrivalComplete &&
                             (data.feyaArrivalPending ||
                              data.feyaArrivalWasActive);
        feyaArrivalChoice = storyFlags.producerArrivalComplete
            ? data.feyaArrivalChoice : -1;
        dissStoryComplete = data.dissStoryComplete;
        dissRewardClaimed = data.dissRewardClaimed && dissStoryComplete;
        dissContactNew = data.dissContactNew ||
                         completedTasks.Length > 2 && completedTasks[2] &&
                         !dissStoryComplete;
        listenerContactNew = data.listenerContactNew;

        CopySaveArray(data.careerEventSeen, careerEventSeen);
        careerEventPending = data.careerEventPending;
        careerEventResolved = data.careerEventResolved;
        careerEventIndex = Mathf.Clamp(data.careerEventIndex, -1,
            careerEventSeen.Length - 1);
        careerEventResult = data.careerEventResult ?? "";
        freestyleContactUnread = data.freestyleContactUnread;
        producerCollabActive = data.producerCollabActive;
        producerCollabReleased = data.producerCollabReleased;
        producerCollabSucceeded = data.producerCollabSucceeded;
        producerContactUnread = data.producerContactUnread;
        producerContactAccepted = data.producerContactAccepted;
        producerFeatStoryComplete = data.producerFeatStoryComplete;
        producerFeatDialogueStep = Mathf.Max(0,
            data.producerFeatDialogueStep);
        CopySaveArray(data.producerFeatDialogueChoices,
            producerFeatDialogueChoices);

        // v2's MAKE ANOTHER path cleared producerCollabReleased before it
        // committed producerFeatStoryComplete. Recover that exact state, and
        // also finish any save captured on the FEAT result screen itself.
        var legacyFeatCheckpointWasLost = data.version < 3 &&
            !producerFeatStoryComplete && producerContactAccepted &&
            !producerCollabActive && producerFeatDialogueStep >= 2 &&
            careerEventSeen.Length > ProducerInviteEventIndex &&
            careerEventSeen[ProducerInviteEventIndex] &&
            beatIndex == ProducerCollabBeatIndex && releaseCount >= 3 &&
            completedTasks.Length > 2 && completedTasks[1] &&
            !completedTasks[2];
        if (!producerFeatStoryComplete &&
            (producerCollabReleased || legacyFeatCheckpointWasLost))
            producerFeatStoryComplete = true;
        if (producerFeatStoryComplete && completedTasks.Length > 2 &&
            completedTasks[1] && !completedTasks[2])
            CompleteProducerFeatCareerCheckpoint();

        RepairLegacyFeatArchivedAsHeartbreak(data.version);

        // Older saves could persist careerEventSeen[0] from the former random
        // radio event and expose Freestyle as early as the second assignment.
        // The current story only permits it after the full authored chain.
        if (!FreestyleStoryPrerequisitesComplete())
            ClearPrematureFreestyleInvite();

        phoneMessagePopupActive = false;
        phoneNotificationWasPending = false;
        status = SettingsText("已读取自动存档 · 回到 UNDERGO 录音室",
            "AUTOSAVE LOADED · BACK AT THE UNDERGO STUDIO");
    }

    private void RepairLegacyFeatArchivedAsHeartbreak(int sourceVersion)
    {
        if (sourceVersion >= 4 || completedTasks == null ||
            completedTasks.Length <= 3 || !completedTasks[3] ||
            !completedTasks[2] || !dissStoryComplete ||
            !producerFeatStoryComplete || heartbreakDialogueStep < 3)
            return;

        // A former hot-reload path lost freeSessionMode during FEAT and filed
        // its vocal under fixed task 03. Require both authored-story evidence
        // and archive evidence before touching an old completion, so a real
        // HEARTBREAK release is never rolled back by this migration.
        var vocalOnlyArchive =
            File.Exists(CareerArchiveAudioPath(3, "vocal")) &&
            !File.Exists(CareerArchiveAudioPath(3, "beat"));
        var producerComment = completedTaskAudienceComments != null &&
            completedTaskAudienceComments.Length > 3 &&
            !string.IsNullOrWhiteSpace(completedTaskAudienceComments[3]) &&
            completedTaskAudienceComments[3].IndexOf("@808archive",
                StringComparison.OrdinalIgnoreCase) >= 0;
        var radioInviteMissing = careerEventSeen == null ||
                                 careerEventSeen.Length == 0 ||
                                 !careerEventSeen[0];
        if (!radioInviteMissing || !vocalOnlyArchive || !producerComment)
            return;

        completedTasks[3] = false;
        completedTaskScores[3] = 0;
        completedTaskVocalScores[3] = 0;
        completedTaskBeatScores[3] = 0;
        completedTaskAttempts[3] = 0;
        completedTaskGrades[3] = "";
        completedTaskBossComments[3] = "";
        completedTaskAudienceComments[3] = "";
        completedTaskVocalOffsets[3] = 0f;
        briefIndex = 3;
        lyrics = SuggestedLyrics();
        selectedPublisher = ListenerContactIndex;
        taskUnread = true;
        contactsUnread = true;
        phoneNotificationWasPending = false;

        // v3 did not persist the last reply's reveal counter. All three
        // choices are present, so restore the completed transcript and expose
        // the repaired assignment immediately after loading.
        heartbreakDialogueRevealCount = HeartbreakResponseLines(2,
            heartbreakDialogueChoices[2]).Count;
    }

    private void ReconcileCareerProgress()
    {
        if (completedTasks == null || completedTasks.Length == 0) return;

        // Retire the old BLOCK FM / VANTA generic commissions without
        // invalidating numeric publisher/task ids from earlier builds.
        if (IsRetiredPublisher(selectedPublisher))
            selectedPublisher = -1;
        if (IsRetiredCareerBrief(briefIndex))
        {
            for (var task = 0; task < completedTasks.Length &&
                 task < briefPublishers.Length; task++)
            {
                if (IsRetiredCareerBrief(task) || completedTasks[task]) continue;
                briefIndex = task;
                break;
            }
        }

        // Completing the guided opening contract is authoritative proof that
        // Still Alive was an official release. A v1 autosave could capture the
        // release counter from the result screen before its archive flag.
        if (!completedTasks[0] && firstSongTutorialComplete && releaseCount > 0)
            completedTasks[0] = true;

        // Safe-load returns to the studio hub. Do not leave an archived first
        // song selected there when Street Story is the next pending contract.
        if (stage == Stage.Brief && completedTasks[0] && briefIndex == 0 &&
            completedTasks.Length > 1 && !completedTasks[1])
            briefIndex = 1;

        // Repair saves captured after DREAM while ResetRun had already moved
        // the selected brief to HEARTBREAK. Until the arena result exists,
        // DISS is the only authored next step and the listener must stay quiet.
        if (completedTasks.Length > 3 && completedTasks[2] &&
            !completedTasks[3] &&
            ChapterOneStoryPolicy.ShouldHoldDreamUntilDiss(
                true, dissStoryComplete))
        {
            briefIndex = 2;
            dissContactNew = true;
            listenerContactNew = false;
            taskUnread = true;
            contactsUnread = true;
            phoneNotificationWasPending = false;
            if (selectedPublisher == ListenerContactIndex)
                selectedPublisher = DissContactIndex;
        }

        // Recover the one archive value that remains authoritative after the
        // old hot-reload bug zeroed its arrays. Restrict this fallback to a
        // single completed task with a real persisted WAV so a later free
        // release cannot be assigned to an arbitrary career job.
        var completedCount = 0;
        var onlyCompletedTask = -1;
        for (var task = 0; task < completedTasks.Length; task++)
        {
            if (!completedTasks[task]) continue;
            completedCount++;
            onlyCompletedTask = task;
        }
        if (completedCount == 1 && onlyCompletedTask >= 0 &&
            completedTaskScores[onlyCompletedTask] <= 0 &&
            bestReleaseRating > 0 &&
            (File.Exists(CareerArchiveAudioPath(onlyCompletedTask, "beat")) ||
             File.Exists(CareerArchiveAudioPath(onlyCompletedTask, "vocal"))))
        {
            completedTaskScores[onlyCompletedTask] = bestReleaseRating;
            completedTaskGrades[onlyCompletedTask] =
                CareerArchiveGrade(bestReleaseRating);
            completedTaskAttempts[onlyCompletedTask] = Mathf.Max(1,
                completedTaskAttempts[onlyCompletedTask]);
        }
    }

    private static string CareerArchiveGrade(int score)
    {
        if (score >= 88) return "S";
        if (score >= 75) return "A";
        if (score >= 58) return "B";
        if (score >= 35) return "C";
        return "D";
    }

    private static void PreserveArchiveMetadata(CareerSaveData current,
        CareerSaveData existing)
    {
        if (current == null || existing == null ||
            current.completedTasks == null || existing.completedTasks == null)
            return;

        var count = Math.Min(current.completedTasks.Length,
            existing.completedTasks.Length);
        for (var task = 0; task < count; task++)
        {
            if (!existing.completedTasks[task]) continue;
            current.completedTasks[task] = true;
            PreservePositiveValue(current.completedTaskScores,
                existing.completedTaskScores, task);
            PreservePositiveValue(current.completedTaskVocalScores,
                existing.completedTaskVocalScores, task);
            PreservePositiveValue(current.completedTaskBeatScores,
                existing.completedTaskBeatScores, task);
            PreservePositiveValue(current.completedTaskAttempts,
                existing.completedTaskAttempts, task);
            PreserveTextValue(current.completedTaskGrades,
                existing.completedTaskGrades, task);
            PreserveTextValue(current.completedTaskBossComments,
                existing.completedTaskBossComments, task);
            PreserveTextValue(current.completedTaskAudienceComments,
                existing.completedTaskAudienceComments, task);
        }

        // These histories are readonly Lists at runtime and are among the
        // fields Unity can recreate empty during an assembly reload.
        if ((current.recentReleaseRatings == null ||
             current.recentReleaseRatings.Length == 0) &&
            existing.recentReleaseRatings != null)
            current.recentReleaseRatings = existing.recentReleaseRatings;
        if ((current.recentReleasePlays == null ||
             current.recentReleasePlays.Length == 0) &&
            existing.recentReleasePlays != null)
            current.recentReleasePlays = existing.recentReleasePlays;
        if ((current.recentReleaseControversy == null ||
             current.recentReleaseControversy.Length == 0) &&
            existing.recentReleaseControversy != null)
            current.recentReleaseControversy =
                existing.recentReleaseControversy;
    }

    private static void PreservePositiveValue(int[] current, int[] existing,
        int index)
    {
        if (current == null || existing == null || index < 0 ||
            index >= current.Length || index >= existing.Length)
            return;
        if (current[index] <= 0 && existing[index] > 0)
            current[index] = existing[index];
    }

    private static void PreserveTextValue(string[] current, string[] existing,
        int index)
    {
        if (current == null || existing == null || index < 0 ||
            index >= current.Length || index >= existing.Length)
            return;
        if (string.IsNullOrWhiteSpace(current[index]) &&
            !string.IsNullOrWhiteSpace(existing[index]))
            current[index] = existing[index];
    }

    private static void CopySaveArray<T>(T[] source, T[] target,
        bool preserveExistingTrue = false)
    {
        if (source == null || target == null) return;
        var count = Math.Min(source.Length, target.Length);
        for (var index = 0; index < count; index++)
        {
            if (preserveExistingTrue && typeof(T) == typeof(bool) &&
                (bool)(object)target[index])
                continue;
            target[index] = source[index];
        }
    }

    private static void ReplaceSaveList(System.Collections.Generic.List<int> target,
        int[] source)
    {
        target.Clear();
        if (source == null) return;
        target.AddRange(source);
    }
}
