using System;
using System.Collections;
using System.IO;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const int CareerSaveVersion = 17;
    private const float CareerAutosaveSeconds = 5f;
    private float nextCareerAutosaveAt;
    private bool resumeFreestyleAfterCareerLoad;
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
        public bool firstSongProductionGuideDismissed;
        public int firstSongProductionGuideStep;
        public bool beatKeyboardGuideDismissed;
        public bool beatRecordingGuideCompleted;
        public bool beatStopRecordingGuideCompleted;
        public bool beatMelodyGuideCompleted;
        public bool beatMelodyRecordingGuideCompleted;
        public bool beatMelodyStopRecordingGuideCompleted;
        public bool beatSoundGuideCompleted;
        public bool beatSampleGuideCompleted;
        public bool taskUnread;
        public bool contactsUnread;
        public bool studioTaskAccepted;
        public bool internetStudioActive;
        public bool internetDistrictStoryUnlocked;
        public bool internetStudioIntroSeen;
        public bool internetChallengeContactUnlocked;
        public bool internetChallengeContactUnread;
        public ViralChallengeRecord viralChallengeRecord;
        public EmoBoyRequestState emoBoyRequest;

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
        public string signatureSoundKey = "";
        public int signatureSoundExposureCount;
        public bool signatureSoundEstablished;
        public int protagonistDeadpan;
        public int protagonistWeird;
        public int protagonistSavage;

        public bool[] completedTasks;
        public int[] completedTaskScores;
        public int[] completedTaskInternetTraffic;
        public int[] completedTaskVocalScores;
        public int[] completedTaskBeatScores;
        public int[] completedTaskBeatBpms;
        public int[] completedTaskBeatStyles;
        public string[] completedTaskBeatPatterns;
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
        public int djMikeBeatReviewTier = -1;
        public int djMikeBeatReviewChoice = -1;
        public int djMikeBeatReviewOpeningRevealCount;
        public int djMikeBeatReviewResponseRevealCount;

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
        public int anonymousResponseRevealCount;
        public bool anonymousHeartbreakJokeUnlocked;
        public int anonymousHeartbreakDialogueStep;
        public int anonymousHeartbreakDialogueChoice = -1;
        public int anonymousHeartbreakResponseRevealCount;
        public bool anonymousTrack05Unlocked;
        public bool track05InvitePending;
        public int anonymousTrack05DialogueStep;
        public int anonymousTrack05DialogueChoice = -1;
        public int anonymousTrack05ResponseRevealCount;
        public bool track05MissionAccepted;
        public bool track05BeatActive;
        public bool track05DemoSubmitted;
        public int track05ReviewRevealCount;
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
        public bool freestyleStoryComplete;
        public bool freestyleSessionActive;
        public bool producerCollabActive;
        public bool producerCollabReleased;
        public bool producerCollabSucceeded;
        public bool producerContactUnread;
        public bool producerContactAccepted;
        public bool producerFeatStoryComplete;
        public int producerFeatArchiveScore;
        public int producerFeatArchiveInternetTraffic;
        public float producerFeatArchiveVocalOffset;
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
    private void MarkCareerHotReloadPending()
    {
        if (!Application.isPlaying || suppressCareerSaveForTitleReload) return;
        // Capture the live dialogue/reveal checkpoint before Unity destroys
        // the old managed instance. OnDestroy deliberately skips saves during
        // compilation, so this callback is the last reliable pre-reload hook.
        SaveCareerProgress();
        // The project-file library is persisted separately from career data.
        // Save it before Unity rebuilds readonly runtime collections, otherwise
        // a later single-file save can overwrite library.json with a partial
        // post-reload list.
        if (firstChapterMusicLibraryLoaded &&
            firstChapterMusicLibrary.Count > 0)
            SaveFirstChapterMusicLibrary();
        UnityEditor.SessionState.SetBool(CareerHotReloadSessionKey, true);
    }

    private IEnumerator RestoreCareerAfterHotReload()
    {
        // Wait until Unity has rebound scene objects and AudioSources to the
        // freshly loaded assembly, then restore non-serialized archive data.
        yield return null;
        if (!Application.isPlaying || suppressCareerSaveForTitleReload) yield break;
        TryLoadCareerProgress();
        ReloadFirstChapterMusicLibraryAfterHotReload();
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
            CareerResetStorage.CareerFileName);
    }

    private static string CareerSaveBackupPath()
    {
        return CareerSavePath() + ".bak";
    }

    private static string CareerArchiveAudioDirectory()
    {
        return Path.Combine(Application.persistentDataPath, CareerResetStorage.ArchiveDirectoryName);
    }

    private static string CareerArchiveAudioPath(int task, string stem)
    {
        return Path.Combine(CareerArchiveAudioDirectory(),
            $"task_{task:00}_{stem}.wav");
    }

    private void PersistTaskArchiveAudio(int task, AudioClip beat,
        AudioClip vocal)
    {
        if (suppressCareerSaveForTitleReload || task < 0 ||
            task >= completedTaskBeatClips.Length) return;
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
        if (!producerFeatStoryComplete) return;
        try
        {
            var beatPath = CareerArchiveAudioPath(
                ProducerFeatArchiveAudioId, "beat");
            var vocalPath = CareerArchiveAudioPath(
                ProducerFeatArchiveAudioId, "vocal");
            if (producerFeatArchiveBeatClip == null && File.Exists(beatPath))
                producerFeatArchiveBeatClip = WavAudioFile.Read(beatPath,
                    "Producer FEAT Archive Beat");
            if (producerFeatArchiveVocalClip == null && File.Exists(vocalPath))
                producerFeatArchiveVocalClip = WavAudioFile.Read(vocalPath,
                    "Producer FEAT Archive Vocal");
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Producer FEAT archive audio could not be " +
                             "restored: " + exception.Message);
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
        if (suppressCareerSaveForTitleReload || showingPrologue ||
            string.IsNullOrWhiteSpace(playerId)) return;
        var data = BuildCareerSaveData();
        var path = CareerSavePath();
        var existing = ReadCareerSave(path);
        if (CareerSaveIsSupported(existing) &&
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
            firstSongProductionGuideDismissed = firstSongProductionGuideDismissed,
            firstSongProductionGuideStep = firstSongProductionGuideStep,
            beatKeyboardGuideDismissed = beatKeyboardGuideDismissed,
            beatRecordingGuideCompleted = beatRecordingGuideCompleted,
            beatStopRecordingGuideCompleted = beatStopRecordingGuideCompleted,
            beatMelodyGuideCompleted = beatMelodyGuideCompleted,
            beatMelodyRecordingGuideCompleted = beatMelodyRecordingGuideCompleted,
            beatMelodyStopRecordingGuideCompleted = beatMelodyStopRecordingGuideCompleted,
            beatSoundGuideCompleted = beatSoundGuideCompleted,
            beatSampleGuideCompleted = beatSampleGuideCompleted,
            taskUnread = taskUnread,
            contactsUnread = contactsUnread,
            studioTaskAccepted = studioTaskAccepted,
            internetStudioActive = internetStudioActive,
            internetDistrictStoryUnlocked = internetDistrictStoryUnlocked,
            internetStudioIntroSeen = internetStudioIntroSeen,
            internetChallengeContactUnlocked = internetChallengeContactUnlocked,
            internetChallengeContactUnread = internetChallengeContactUnread,
            emoBoyRequest = emoBoyRequest.Clone(),
            viralChallengeRecord = viralChallengeRecord == null
                ? new ViralChallengeRecord()
                : viralChallengeRecord.Clone(),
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
            signatureSoundKey = signatureSoundKey,
            signatureSoundExposureCount = signatureSoundExposureCount,
            signatureSoundEstablished = signatureSoundEstablished,
            protagonistDeadpan = protagonistDeadpan,
            protagonistWeird = protagonistWeird,
            protagonistSavage = protagonistSavage,
            completedTasks = (bool[])completedTasks.Clone(),
            completedTaskScores = (int[])completedTaskScores.Clone(),
            completedTaskInternetTraffic =
                (int[])completedTaskInternetTraffic.Clone(),
            completedTaskVocalScores = (int[])completedTaskVocalScores.Clone(),
            completedTaskBeatScores = (int[])completedTaskBeatScores.Clone(),
            completedTaskBeatBpms = (int[])completedTaskBeatBpms.Clone(),
            completedTaskBeatStyles = (int[])completedTaskBeatStyles.Clone(),
            completedTaskBeatPatterns =
                (string[])completedTaskBeatPatterns.Clone(),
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
            djMikeBeatReviewTier = djMikeBeatReviewTier,
            djMikeBeatReviewChoice = djMikeBeatReviewChoice,
            djMikeBeatReviewOpeningRevealCount =
                djMikeBeatReviewOpeningRevealCount,
            djMikeBeatReviewResponseRevealCount =
                djMikeBeatReviewResponseRevealCount,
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
            anonymousResponseRevealCount = anonymousResponseRevealCount,
            anonymousHeartbreakJokeUnlocked = anonymousHeartbreakJokeUnlocked,
            anonymousHeartbreakDialogueStep = anonymousHeartbreakDialogueStep,
            anonymousHeartbreakDialogueChoice = anonymousHeartbreakDialogueChoice,
            anonymousHeartbreakResponseRevealCount =
                anonymousHeartbreakResponseRevealCount,
            anonymousTrack05Unlocked = anonymousTrack05Unlocked,
            track05InvitePending = track05InvitePending,
            anonymousTrack05DialogueStep = anonymousTrack05DialogueStep,
            anonymousTrack05DialogueChoice = anonymousTrack05DialogueChoice,
            anonymousTrack05ResponseRevealCount =
                anonymousTrack05ResponseRevealCount,
            track05MissionAccepted = track05MissionAccepted,
            track05BeatActive = track05BeatActive,
            track05DemoSubmitted = track05DemoSubmitted,
            track05ReviewRevealCount = track05ReviewRevealCount,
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
            freestyleStoryComplete = freestyleStoryComplete,
            freestyleSessionActive = !freestyleStoryComplete &&
                                     (stage == Stage.Freestyle ||
                                      resumeFreestyleAfterCareerLoad),
            producerCollabActive = producerCollabActive,
            producerCollabReleased = producerCollabReleased,
            producerCollabSucceeded = producerCollabSucceeded,
            producerContactUnread = producerContactUnread,
            producerContactAccepted = producerContactAccepted,
            producerFeatStoryComplete = producerFeatStoryComplete,
            producerFeatArchiveScore = producerFeatArchiveScore,
            producerFeatArchiveInternetTraffic =
                producerFeatArchiveInternetTraffic,
            producerFeatArchiveVocalOffset = producerFeatArchiveVocalOffset,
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
#if UNITY_EDITOR
        // Temporary play-mode override for economy/store debugging.
        data.cash = 9999;
#endif
        ApplyCareerSaveData(data);
        ResumeFreestyleAfterCareerLoadIfReady();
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
        internetDistrictStoryUnlocked = data.internetDistrictStoryUnlocked;
        internetStudioIntroSeen = data.internetStudioIntroSeen;
        internetStudioIntroActive = false;
        internetChallengeContactUnlocked =
            data.internetChallengeContactUnlocked ||
            internetDistrictStoryUnlocked || data.viralChallengeRecord != null &&
            !string.IsNullOrEmpty(data.viralChallengeRecord.challengeType);
        internetChallengeContactUnread =
            data.internetChallengeContactUnread ||
            internetDistrictStoryUnlocked &&
            !data.internetChallengeContactUnlocked;
        if (ChapterOneStoryPolicy.FirstDemoEndsAfterChapterOne)
        {
            // First-demo saves stop at FEYA.  Sanitize chapter-two navigation
            // flags from development/older saves without rejecting the rest
            // of the player's chapter-one progress.
            internetStudioActive = false;
            internetDistrictStoryUnlocked = false;
            internetChallengeContactUnlocked = false;
            internetChallengeContactUnread = false;
        }
        viralChallengeRecord = data.viralChallengeRecord == null
            ? new ViralChallengeRecord()
            : data.viralChallengeRecord.Clone();
        emoBoyRequest = data.emoBoyRequest == null
            ? new EmoBoyRequestState() : data.emoBoyRequest.Clone();
        emoBoyRequest.Normalize(!string.IsNullOrEmpty(viralChallengeRecord.challengeType),
            viralChallengeRecord.peakViewers, viralChallengeRecord.challengeType);
        emoBoyNextRevealAt = Time.unscaledTime + .62f;
        freeSessionMode = false;
        beatWorkspaceNeedsFreshStart = true;
        selectedPublisher = data.selectedPublisher;
        briefIndex = Mathf.Clamp(data.briefIndex, 0, briefs.Length - 1);
        beatIndex = Mathf.Clamp(data.beatIndex, 0, beatNames.Length - 1);
        firstSongTutorialComplete = data.firstSongTutorialComplete;
        firstSongProductionGuideDismissed = data.firstSongProductionGuideDismissed;
        firstSongProductionGuideStep = Mathf.Clamp(data.firstSongProductionGuideStep, 0, 1);
        firstSongGuidePointerCaptured = false;
        beatKeyboardGuideDismissed = data.beatKeyboardGuideDismissed;
        beatRecordingGuideCompleted = data.beatRecordingGuideCompleted;
        beatStopRecordingGuideCompleted = data.beatStopRecordingGuideCompleted;
        beatMelodyGuideCompleted = data.beatMelodyGuideCompleted;
        beatMelodyRecordingGuideCompleted = data.beatMelodyRecordingGuideCompleted;
        beatMelodyStopRecordingGuideCompleted = data.beatMelodyStopRecordingGuideCompleted;
        beatSoundGuideCompleted = data.beatSoundGuideCompleted;
        beatSampleGuideCompleted = data.beatSampleGuideCompleted;
        beatKeyboardGuidePointerCaptured = false;
        tutorialRunActive = false;
        taskUnread = data.taskUnread;
        contactsUnread = data.contactsUnread;
        studioTaskAccepted = data.studioTaskAccepted;
        if (internetChallengeContactUnread || emoBoyRequest.unread)
        {
            taskUnread = true;
            contactsUnread = true;
        }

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
        signatureSoundKey = data.signatureSoundKey ?? "";
        signatureSoundExposureCount = Mathf.Max(0,
            data.signatureSoundExposureCount);
        signatureSoundEstablished = data.signatureSoundEstablished ||
                                    signatureSoundExposureCount >= 4;
        protagonistDeadpan = Mathf.Max(0, data.protagonistDeadpan);
        protagonistWeird = Mathf.Max(0, data.protagonistWeird);
        protagonistSavage = Mathf.Max(0, data.protagonistSavage);

        CopySaveArray(data.completedTasks, completedTasks);
        if (briefIndex < 0 || briefIndex >= completedTasks.Length ||
            completedTasks[briefIndex])
            studioTaskAccepted = false;
        CopySaveArray(data.completedTaskScores, completedTaskScores);
        CopySaveArray(data.completedTaskInternetTraffic,
            completedTaskInternetTraffic);
        CopySaveArray(data.completedTaskVocalScores, completedTaskVocalScores);
        CopySaveArray(data.completedTaskBeatScores, completedTaskBeatScores);
        CopySaveArray(data.completedTaskBeatBpms, completedTaskBeatBpms);
        CopySaveArray(data.completedTaskBeatStyles, completedTaskBeatStyles);
        CopySaveArray(data.completedTaskBeatPatterns,
            completedTaskBeatPatterns);
        CopySaveArray(data.completedTaskAttempts, completedTaskAttempts);
        CopySaveArray(data.completedTaskGrades, completedTaskGrades);
        CopySaveArray(data.completedTaskBossComments, completedTaskBossComments);
        CopySaveArray(data.completedTaskAudienceComments,
            completedTaskAudienceComments);
        CopySaveArray(data.completedTaskVocalOffsets, completedTaskVocalOffsets);
        CopySaveArray(data.labelObjectiveTiers, labelObjectiveTiers);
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
        if (completedTasks[0] && firstReleaseKitEventPending)
        {
            // Safe-load returns to the studio, where the release-only crate
            // presentation cannot resume. Commit its reward before exposing
            // DJ Mike so Street Story can never overtake the drum-kit step.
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
        djMikeBeatReviewTier = Mathf.Clamp(data.djMikeBeatReviewTier, -1, 3);
        djMikeBeatReviewChoice = Mathf.Clamp(data.djMikeBeatReviewChoice,
            -1, 2);
        djMikeBeatReviewOpeningRevealCount = Mathf.Max(0,
            data.djMikeBeatReviewOpeningRevealCount);
        djMikeBeatReviewResponseRevealCount = Mathf.Max(0,
            data.djMikeBeatReviewResponseRevealCount);
        djMikeBeatReviewNextRevealAt = Time.unscaledTime + .34f;

        storyFlags.producerContact1Complete = data.producerContact1Complete;
        storyFlags.producerContact2Complete = data.producerContact2Complete;
        storyFlags.producerContact3Complete = data.producerContact3Complete;
        storyFlags.producerArrivalComplete = data.producerArrivalComplete ||
                                             data.feyaArrivalChoice >= 0;
        internetEpilogueActive = false;
        internetEpiloguePending = ChapterOneStoryPolicy
            .ShouldStartInternetEpilogue(
                storyFlags.producerArrivalComplete,
                internetDistrictStoryUnlocked);
        if (!internetDistrictStoryUnlocked)
            internetStudioActive = false;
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
        anonymousResponseRevealCount = Mathf.Max(0,
            data.anonymousResponseRevealCount);
        anonymousNextRevealAt = Time.unscaledTime + .34f;
        anonymousHeartbreakJokeUnlocked = data.anonymousHeartbreakJokeUnlocked;
        anonymousHeartbreakDialogueStep = Mathf.Max(0,
            data.anonymousHeartbreakDialogueStep);
        anonymousHeartbreakDialogueChoice =
            data.anonymousHeartbreakDialogueChoice;
        anonymousHeartbreakResponseRevealCount = data.version < 6
            ? 0
            : Mathf.Max(0, data.anonymousHeartbreakResponseRevealCount);
        anonymousHeartbreakNextRevealAt = Time.unscaledTime + .34f;
        anonymousTrack05Unlocked = data.anonymousTrack05Unlocked;
        track05InvitePending = data.track05InvitePending;
        anonymousTrack05DialogueStep = Mathf.Max(0,
            data.anonymousTrack05DialogueStep);
        anonymousTrack05DialogueChoice = data.anonymousTrack05DialogueChoice;
        anonymousTrack05ResponseRevealCount = Mathf.Max(0,
            data.anonymousTrack05ResponseRevealCount);
        anonymousTrack05NextRevealAt = Time.unscaledTime + .34f;
        track05MissionAccepted = data.track05MissionAccepted;
        track05BeatActive = data.track05BeatActive && !data.track05DemoSubmitted;
        track05DemoSubmitted = data.track05DemoSubmitted;
        track05ReviewRevealCount = Mathf.Max(0,
            data.track05ReviewRevealCount);
        track05NextReviewRevealAt = Time.unscaledTime + .34f;
        track05ReviewTier = Mathf.Clamp(data.track05ReviewTier, 0, 2);
        track05SubmittedMelodyNotes = Mathf.Max(0,
            data.track05SubmittedMelodyNotes);

        // v12 and earlier saved the chosen branches and completion flags but
        // omitted three per-line reveal counters. Restore only conversations
        // whose downstream checkpoints prove that every message was seen.
        anonymousResponseRevealCount =
            AnonymousChatHistoryPolicy.RestoreRevealCount(data.version,
                anonymousResponseRevealCount,
                storyFlags.producerContact1Complete,
                AnonymousResponseLines().Count);
        anonymousHeartbreakResponseRevealCount =
            AnonymousChatHistoryPolicy.RestoreRevealCount(data.version,
                anonymousHeartbreakResponseRevealCount,
                storyFlags.producerContact2Complete,
                AnonymousHeartbreakResponseLines().Count);
        var track05BriefWasDelivered = track05MissionAccepted ||
            track05BeatActive || track05DemoSubmitted ||
            storyFlags.producerContact3Complete ||
            storyFlags.producerArrivalComplete;
        anonymousTrack05ResponseRevealCount =
            AnonymousChatHistoryPolicy.RestoreRevealCount(data.version,
                anonymousTrack05ResponseRevealCount,
                track05BriefWasDelivered,
                AnonymousTrack05ResponseLines().Count);
        track05ReviewRevealCount =
            AnonymousChatHistoryPolicy.RestoreRevealCount(data.version,
                track05ReviewRevealCount,
                storyFlags.producerContact3Complete ||
                storyFlags.producerArrivalComplete,
                Track05ReviewLines().Count);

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
        // Before v5, UNKNOWN's second conversation incorrectly followed the
        // radio appearance. Its unlock flag is therefore reliable evidence
        // that Freestyle had already been completed in those saves.
        freestyleStoryComplete = data.version < 5
            ? data.anonymousHeartbreakJokeUnlocked
            : data.freestyleStoryComplete;
        producerCollabActive = data.producerCollabActive;
        producerCollabReleased = data.producerCollabReleased;
        producerCollabSucceeded = data.producerCollabSucceeded;
        producerContactUnread = data.producerContactUnread;
        producerContactAccepted = data.producerContactAccepted;
        producerFeatStoryComplete = data.producerFeatStoryComplete;
        producerFeatArchiveScore = Mathf.Clamp(
            data.producerFeatArchiveScore, 0, 100);
        producerFeatArchiveInternetTraffic = Mathf.Max(0,
            data.producerFeatArchiveInternetTraffic);
        producerFeatArchiveVocalOffset =
            data.producerFeatArchiveVocalOffset;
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

        // v5 could hot-reload after the player selected a reply but before the
        // final reveal callback was autosaved. That snapshot has enough
        // authored evidence to finish UNKNOWN's exchange and restore the
        // missing Freestyle message without replaying completed assignments.
        if (ChapterOneStoryPolicy.ShouldRepairSecondUnknownAfterHotReload(
                data.version,
                completedTasks.Length > 3 && completedTasks[3],
                anonymousHeartbreakJokeUnlocked,
                anonymousHeartbreakDialogueStep,
                anonymousHeartbreakDialogueChoice,
                storyFlags.producerContact2Complete))
        {
            anonymousHeartbreakResponseRevealCount =
                anonymousHeartbreakDialogueChoice == 2 ? 10 : 11;
            CompleteAnonymousHeartbreakConversation(false);
        }

        // A quit on the final typing frame can persist every visible line but
        // miss the completion callback that queues the Freestyle invitation.
        // The fully revealed transcript is authoritative and safe to commit;
        // no dialogue or mission reward is replayed by this repair.
        if (completedTasks.Length > 3 && completedTasks[3] &&
            AnonymousChatHistoryPolicy.ShouldRepairFullyRevealedConversation(
                storyFlags.producerContact2Complete,
                anonymousHeartbreakDialogueStep,
                anonymousHeartbreakDialogueChoice,
                anonymousHeartbreakResponseRevealCount,
                AnonymousHeartbreakResponseLines().Count))
            CompleteAnonymousHeartbreakConversation(false);

        // The v5 authored order inserts UNKNOWN's HEARTBREAK reaction before
        // Freestyle. Recover saves that had finished HEARTBREAK but had only
        // received the old premature radio invitation.
        if (completedTasks.Length > 3 && completedTasks[3] &&
            !storyFlags.producerContact2Complete &&
            !anonymousHeartbreakJokeUnlocked)
        {
            anonymousContactUnlocked = true;
            anonymousHeartbreakJokeUnlocked = true;
            anonymousContactUnread = true;
            taskUnread = true;
            contactsUnread = true;
        }

        // Reconcile only after every persisted story flag has been restored.
        // Running this near the top of ApplyCareerSaveData used default false
        // values and allowed a completed chapter ending to be pulled back to
        // HEARTBREAK after a hot reload.
        ReconcileCareerProgress();
        RestoreCompletedTaskInternetTraffic(data.version);
        RestoreProducerFeatArchiveMetadata();

        // Older saves could persist careerEventSeen[0] from the former random
        // radio event and expose Freestyle as early as the second assignment.
        // The current story only permits it after the full authored chain.
        if (!FreestyleStoryPrerequisitesComplete())
            ClearPrematureFreestyleInvite();

        resumeFreestyleAfterCareerLoad =
            ChapterOneStoryPolicy.ShouldResumeFreestyleAfterLoad(
                data.version, data.freestyleSessionActive,
                freestyleStoryComplete,
                careerEventSeen != null && careerEventSeen.Length > 0 &&
                careerEventSeen[0], careerEventIndex, careerEventPending,
                freestyleContactUnread,
                FreestyleStoryPrerequisitesComplete());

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
        completedTaskInternetTraffic[3] = 0;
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

        RestoreCompletedTaskFlags();

        var track05Complete = completedTasks.Length > 4 && completedTasks[4];
        var chapterEndingComplete = storyFlags.producerArrivalComplete;
        var dreamComplete = completedTasks.Length > 2 && completedTasks[2];

        // A completed downstream DREAM release proves FEAT already happened,
        // even if an older snapshot dropped its transient checkpoint. In the
        // opposite direction, discard any DREAM conversation/selection that
        // was exposed by the former post-release +1 brief bug.
        if (dreamComplete && !producerFeatStoryComplete)
            producerFeatStoryComplete = true;
        if (!producerFeatStoryComplete && !dreamComplete)
        {
            var hasDreamDialogueChoice = false;
            for (var index = 0; index < dreamDialogueChoices.Length; index++)
                hasDreamDialogueChoice |= dreamDialogueChoices[index] >= 0;
            if (ChapterOneStoryPolicy.ShouldClearPrematureDreamState(
                    producerFeatStoryComplete, dreamComplete, briefIndex,
                    dreamDialogueStep,
                    dreamDialogueRevealCount, hasDreamDialogueChoice))
            {
                dreamDialogueStep = 0;
                dreamDialogueRevealCount = 0;
                dreamDialogueNextRevealAt = 0f;
                for (var index = 0; index < dreamDialogueChoices.Length; index++)
                    dreamDialogueChoices[index] = -1;
                if (!producerCollabActive)
                    briefIndex = ChapterOneStoryPolicy.BriefIndexForStep(
                        ChapterOneStoryPolicy.NextStep(
                            CurrentChapterOneStoryProgress()));
            }
        }

        // These downstream checkpoints are authoritative evidence that the
        // corresponding UNKNOWN conversations were already completed.  They
        // repair hot-reload saves which retained the missions/results but
        // dropped the transient contact flags.
        if (freestyleStoryComplete || anonymousTrack05Unlocked ||
            track05Complete || chapterEndingComplete)
            storyFlags.producerContact2Complete = true;
        if (track05Complete || chapterEndingComplete)
            storyFlags.producerContact3Complete = true;

        if (chapterEndingComplete)
        {
            feyaArrivalPending = false;
            feyaArrivalActive = false;
            briefIndex = Mathf.Min(
                ChapterOneStoryPolicy.AuthoredBriefCount - 1,
                completedTasks.Length - 1);
        }

        // FEAT cannot occur before UNKNOWN's first conversation in the
        // authored chapter-one order. Older/debug saves could persist the
        // downstream checkpoint without its prerequisite and then keep every
        // post-DISS assignment locked behind AvailableJobCount().
        if (producerFeatStoryComplete &&
            !storyFlags.producerContact1Complete)
        {
            storyFlags.producerContact1Complete = true;
            anonymousContactUnlocked = true;
        }

        // A former hot-reload snapshot could save step 3 while all three
        // choices were still -1. That fabricated a finished transcript, but
        // HEARTBREAK had no valid assignment to start. Reopen the conversation
        // instead of treating missing choices as the third response branch.
        RepairInvalidHeartbreakDialogueState();

        // Retire the old BLOCK FM / VANTA generic commissions without
        // invalidating numeric publisher/task ids from earlier builds.
        if (IsRetiredPublisher(selectedPublisher))
            selectedPublisher = -1;
        if (IsRetiredCareerBrief(briefIndex))
        {
            var replacementFound = false;
            for (var task = 0; task < completedTasks.Length &&
                 task < briefPublishers.Length; task++)
            {
                if (IsRetiredCareerBrief(task) || completedTasks[task]) continue;
                briefIndex = task;
                replacementFound = true;
                break;
            }
            if (!replacementFound)
                briefIndex = Mathf.Min(
                    ChapterOneStoryPolicy.AuthoredBriefCount - 1,
                    completedTasks.Length - 1);
        }

        // Older builds could unlock the placeholder sixth commission as soon
        // as TRACK 05 completed. Remove that stale notification and any queued
        // post-return audition when restoring a chapter-one ending save.
        if (completedTasks.Length >=
                ChapterOneStoryPolicy.AuthoredBriefCount &&
            completedTasks[ChapterOneStoryPolicy.AuthoredBriefCount - 1])
        {
            if (careerEventPending && careerEventIndex == 2)
            {
                careerEventPending = false;
                careerEventResolved = false;
                careerEventIndex = -1;
                careerEventResult = "";
            }
            taskUnread = AnyPhoneMessageUnread();
            contactsUnread = taskUnread;
        }

        // Completing the guided opening contract is authoritative proof that
        // Still Alive was an official release. A v1 autosave could capture the
        // release counter from the result screen before its archive flag.
        if (!completedTasks[0] && firstSongTutorialComplete && releaseCount > 0)
            completedTasks[0] = true;

        if (completedTasks[0] && releaseCount > 0)
            firstSongTutorialComplete = true;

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

    private void RestoreCompletedTaskFlags()
    {
        // Archive WAVs are durable release evidence. In particular, they
        // survive an Editor domain reload even if a newly-versioned save is
        // written before its non-serialized arrays have been restored.
        var count = Math.Min(completedTasks.Length,
            ChapterOneStoryPolicy.AuthoredBriefCount);
        for (var task = 0; task < count; task++)
        {
            if (completedTasks[task]) continue;
            if (File.Exists(CareerArchiveAudioPath(task, "beat")) ||
                File.Exists(CareerArchiveAudioPath(task, "vocal")))
                completedTasks[task] = true;
        }

        // Story checkpoints provide a second recovery path if an archive WAV
        // was moved or could not be written. Only downstream checkpoints that
        // unambiguously require the corresponding release are used here.
        if (completedTasks.Length > 0 &&
            (oldSchoolDrumKitUnlocked || djMikeDialogueStep > 0 ||
             producerFeatStoryComplete || dissStoryComplete ||
             freestyleStoryComplete || storyFlags.producerArrivalComplete))
            completedTasks[0] = true;
        if (completedTasks.Length > 1 &&
            (producerFeatStoryComplete || dissStoryComplete ||
             freestyleStoryComplete || storyFlags.producerArrivalComplete))
            completedTasks[1] = true;
        if (completedTasks.Length > 2 &&
            (dissStoryComplete || freestyleStoryComplete ||
             storyFlags.producerArrivalComplete))
            completedTasks[2] = true;
        if (completedTasks.Length > 3 &&
            (storyFlags.producerContact2Complete || freestyleStoryComplete ||
             storyFlags.producerArrivalComplete))
            completedTasks[3] = true;
        if (completedTasks.Length > 4 &&
            (track05DemoSubmitted || storyFlags.producerContact3Complete ||
             storyFlags.producerArrivalComplete))
            completedTasks[4] = true;
    }

    private void RestoreCompletedTaskInternetTraffic(int sourceVersion)
    {
        // v10 starts storing the exact release traffic for every archived
        // song. Older saves only kept a rolling three-release history. Use
        // that history only when the release count proves it maps one-to-one
        // to career songs; producer/free releases make that mapping ambiguous.
        var releasedTasks = new System.Collections.Generic.List<int>();
        for (var task = 0; task < completedTasks.Length &&
             task < completedTaskScores.Length; task++)
        {
            // TRACK 05 is a Beat demo delivery, not a public song release.
            if (task == 4 || !completedTasks[task] ||
                completedTaskScores[task] <= 0)
                continue;
            releasedTasks.Add(task);
        }

        if (sourceVersion < 10 && releaseCount == releasedTasks.Count &&
            recentReleasePlays != null && recentReleasePlays.Count > 0)
        {
            var historyCount = Math.Min(recentReleasePlays.Count,
                releasedTasks.Count);
            var taskStart = releasedTasks.Count - historyCount;
            var historyStart = recentReleasePlays.Count - historyCount;
            for (var index = 0; index < historyCount; index++)
            {
                var task = releasedTasks[taskStart + index];
                if (completedTaskInternetTraffic[task] > 0) continue;
                completedTaskInternetTraffic[task] = Mathf.Max(0,
                    recentReleasePlays[historyStart + index]);
            }
        }

        // Earlier releases can have fallen out of the rolling history. Their
        // base settlement is deterministic from the archived rating; recover
        // that value without involving today's fans or total internet traffic.
        foreach (var task in releasedTasks)
        {
            if (completedTaskInternetTraffic[task] > 0) continue;
            var score = completedTaskScores[task];
            completedTaskInternetTraffic[task] = Mathf.Max(0,
                620 + score * score + (task + 1) * 731);
        }
    }

    private void RestoreProducerFeatArchiveMetadata()
    {
        if (!producerFeatStoryComplete) return;

        // FEAT is the one authored release between Street Story and DREAM.
        // If it still falls inside the rolling three-release history and no
        // unrelated free releases exist, its original settlement can be
        // recovered exactly from that position.
        var officialReleaseCount = 0;
        var officialReleasesAfterFeat = 0;
        for (var task = 0; task < completedTasks.Length; task++)
        {
            if (task == 4 || !completedTasks[task] ||
                completedTaskScores[task] <= 0)
                continue;
            officialReleaseCount++;
            if (task >= 2) officialReleasesAfterFeat++;
        }
        var historyIndex = recentReleasePlays.Count - 1 -
                           officialReleasesAfterFeat;
        var exactHistoryMapping = releaseCount == officialReleaseCount + 1 &&
                                  historyIndex >= 0 &&
                                  historyIndex < recentReleasePlays.Count &&
                                  historyIndex < recentReleaseRatings.Count;
        if (exactHistoryMapping)
        {
            if (producerFeatArchiveScore <= 0)
                producerFeatArchiveScore = Mathf.Clamp(
                    recentReleaseRatings[historyIndex], 0, 100);
            if (producerFeatArchiveInternetTraffic <= 0)
                producerFeatArchiveInternetTraffic = Mathf.Max(0,
                    recentReleasePlays[historyIndex]);
        }

        // Older saves did not have a dedicated FEAT archive. Keep the song
        // visible even when its exact rolling-history entry has expired.
        if (producerFeatArchiveScore <= 0)
            producerFeatArchiveScore = 58;
        if (producerFeatArchiveInternetTraffic <= 0)
            producerFeatArchiveInternetTraffic = 620 +
                producerFeatArchiveScore * producerFeatArchiveScore +
                4 * 731;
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
            PreservePositiveValue(current.completedTaskInternetTraffic,
                existing.completedTaskInternetTraffic, task);
            PreservePositiveValue(current.completedTaskVocalScores,
                existing.completedTaskVocalScores, task);
            PreservePositiveValue(current.completedTaskBeatScores,
                existing.completedTaskBeatScores, task);
            PreservePositiveValue(current.completedTaskAttempts,
                existing.completedTaskAttempts, task);
            PreservePositiveValue(current.completedTaskBeatBpms,
                existing.completedTaskBeatBpms, task);
            PreservePositiveValue(current.completedTaskBeatStyles,
                existing.completedTaskBeatStyles, task);
            PreserveTextValue(current.completedTaskBeatPatterns,
                existing.completedTaskBeatPatterns, task);
            PreserveTextValue(current.completedTaskGrades,
                existing.completedTaskGrades, task);
            PreserveTextValue(current.completedTaskBossComments,
                existing.completedTaskBossComments, task);
            PreserveTextValue(current.completedTaskAudienceComments,
                existing.completedTaskAudienceComments, task);
        }

        if (existing.producerFeatStoryComplete)
            current.producerFeatStoryComplete = true;
        current.producerFeatArchiveScore = Math.Max(
            current.producerFeatArchiveScore,
            existing.producerFeatArchiveScore);
        current.producerFeatArchiveInternetTraffic = Math.Max(
            current.producerFeatArchiveInternetTraffic,
            existing.producerFeatArchiveInternetTraffic);
        if (Math.Abs(current.producerFeatArchiveVocalOffset) < .0001f &&
            Math.Abs(existing.producerFeatArchiveVocalOffset) >= .0001f)
            current.producerFeatArchiveVocalOffset =
                existing.producerFeatArchiveVocalOffset;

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
