using System;
using System.Collections;
using System.IO;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const int CareerSaveVersion = 59;
    private const float CareerAutosaveSeconds = 5f;
    private float nextCareerAutosaveAt;
    private bool resumeFreestyleAfterCareerLoad;
#if UNITY_EDITOR
    private const string CareerHotReloadSessionKey =
        "ShowMeTheRap.CareerHotReloadPending";
    private const string CareerHotReloadSnapshotKey =
        "ShowMeTheRap.CareerHotReloadSnapshot";
    private bool careerHotReloadRestoreActive;
    private CareerSaveData pendingHotReloadWorkspace;
#endif

    [Serializable]
    private sealed class CareerSaveData
    {
        public int version = CareerSaveVersion;
        public string savedAtUtc = "";
        public string playerId = "";
        public RoomState roomState;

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
        public bool chordModeUnlocked;
        public bool chordModeTutorialSeen;
        public ChordModeData chordModeData;
        public bool internetStudioIntroSeen;
        public bool internetChallengeContactUnlocked;
        public bool internetChallengeContactUnread;
        public bool viralLiveGuideSeen;
        public bool recordStoreUnlocked;
        public bool recordStoreOwnerIntroduced;
        public bool recordStoreOwnerEventPending;
        public string recordStoreOwnerIntroSongTitle = "";
        public RecordStoreAlbumLedger recordStoreAlbumLedger;
        public float currentGameDay;
        public ViralChallengeRecord viralChallengeRecord;
        public EmoBoyRequestState emoBoyRequest;
        public NovaRadioStoryState novaRadioStory;
        public LivehouseData livehouseData;
        public bool livehouseInviteUnlocked;
        public bool livehouseInviteUnread;
        public bool livehouseFirstExitDialoguePending;
        public bool livehouseFirstExitDialogueSeen;

        public int cash;
        public int oddOneCurrentRound = 1;
        public int oddOneHighestUnlockedRound = 1;
        public int oddOneStake;
        public int oddOnePick;
        public bool oddOneBetLocked;
        public bool oddOneSettlementShown;
        public bool oddOneLastBattleWon;
        public int oddOneLastPayout;
        public int oddOneLastResultRound;
        public int oddOneOpponentProfileIndex = -1;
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
        public int pillMixesRemaining;
        public bool pillEffectActive;
        public long pillEffectActivatedUtcTicks;
        public DrugInventory drugInventory;
        public int[] storeFoodInventory;
        public bool[] activeFoodMix;
        public float foodMixRemainingDays;
        public float foodMixLastGameDay;
        public AlteredStateData alteredState;
        public string[] unlockedAlteredExclusiveSfxIds;
        public bool pillSellerContactUnlocked;
        public bool pillSellerContactUnread;
        public int pillSellerDialogueStep;
        public int[] pillSellerDialogueChoices;
        public int pillSellerResponseRevealCount;

        public bool[] completedTasks;
        public bool[] styleArchiveUnlocked;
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
        public string[] completedTaskSongTitles;
        public float[] completedTaskVocalOffsets;
        public int[] labelObjectiveTiers;
        public int[] recentReleasePlays;
        public int[] recentReleaseRatings;
        public int[] recentReleaseControversy;

        public bool bassTrackUnlocked;
        public bool autoToneUnlocked;
        public bool autoToneEnabled;
        public bool voiceFxMacrosInitialized;
        public bool hyperVocalEnabled;
        public float correctionMacro;
        public float textureMacro;
        public float spaceMacro;
        public float voiceMacro;
        // v30 also snapshots the old controls for forward-compatible access
        // from a future advanced panel.
        public float hyperVocalTune;
        public float hyperVocalPitchSemitones;
        public float hyperVocalFormantSemitones;
        public float hyperVocalCrush;
        public float hyperVocalWidth;
        public int melodyInstrument;
        public bool[] melodyInstrumentUnlocked;
        public bool[] soundUnlocked;
        public bool[] storePurchased;
        public bool[] gearEquipped;
        public int[] beatBpms;
        public bool oldSchoolDrumKitUnlocked;
        public bool oldSchoolDrumKitEquipped;
        public bool sampleSoundMachineUnlocked;
        public bool firstReleaseKitEventPending;
        public int firstReleaseVerdictTier = -1;
        public int firstReleaseTaskReward = -1;
        public int firstReleaseDirectionScore = -1;
        public float firstReleaseSubmittedBpm = -1f;
        public float firstReleaseJazzStyleScore = -1f;
        public float firstReleaseBoomBapStyleScore = -1f;
        public float firstReleaseOldSchoolStyleScore = -1f;
        public bool firstReleasePhoneReviewAvailable;
        public bool firstReleasePhoneReviewUnread;
        public int firstReleasePhoneReviewChoice = -1;
        public int firstReleasePhoneReviewOpeningRevealCount;
        public int firstReleasePhoneReviewResponseRevealCount;
        public bool firstReleasePhoneRewardClaimed;
        public bool dreamReviewAvailable;
        public bool dreamReviewUnread;
        public bool dreamTrapRequirementMet;
        public float dreamTrapStyleScore = -1f;
        public int dreamReviewRevealCount;
        public bool dreamRewardClaimed;
        public int dreamRewardPaid;
        public bool djMikeContactUnlocked;
        public bool djMikeContactNew;
        public int djMikeResponseRevealCount;
        public int djMikeBeatReviewTier = -1;
        public int djMikeBeatReviewChoice = -1;
        public int djMikeBeatReviewOpeningRevealCount;
        public int djMikeBeatReviewResponseRevealCount;
        public bool djMikeBeatReviewRewardClaimed;
        public int djMikeBeatReviewRewardPaid;
        public bool djMikeUsedPersonalSample;
        public bool djMikePersonalSampleStrong;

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
        public int stillAliveDialogueStep;
        public int stillAliveDialogueRevealCount;
        public int heartbreakDialogueStep;
        public int[] heartbreakDialogueChoices;
        public int heartbreakDialogueRevealCount;
        public int heartbreakReviewTier = -1;
        public int heartbreakReviewChoice = -1;
        public int heartbreakReviewOpeningRevealCount;
        public int heartbreakReviewResponseRevealCount;
        public bool heartbreakReviewRewardClaimed;
        public int heartbreakReviewRewardPaid;
        public int heartbreakSubmittedScore = -1;
        public float heartbreakSubmittedRelevance = -1f;
        public float heartbreakSubmittedDarkness = -1f;
        public float heartbreakSubmittedEnergy = -1f;
        public float heartbreakSubmittedChaos = -1f;
        public float heartbreakSubmittedWeirdness = -1f;
        public bool heartbreakSubmittedHasMoodEvidence;
        public bool heartbreakSubmittedVoiceFxApplied;
        public float heartbreakSubmittedVoiceTexture = -1f;
        public float heartbreakSubmittedVoiceClarity = -1f;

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
        public bool track05First808Placed;
        public int track05ReviewRevealCount;
        public int track05ReviewTier;
        public int track05SubmittedMelodyNotes;

        public bool feyaArrivalPending;
        public bool feyaArrivalWasActive;
        public int feyaArrivalChoice = -1;
        public bool feyaStudioFirstVisitComplete;
        public int feyaStudioVisitPreviousDefinitionIndex = -1;
        public bool feyaStudioVisitPositionCustomized;
        public float feyaStudioVisitPositionX;
        public float feyaStudioVisitPositionY;
        public bool dissContactNew;
        public bool listenerContactNew;
        public bool dissRewardClaimed;
        public bool dissStoryComplete;
        public bool windowBroken;
        public bool threatRockEventPlayed;
        public bool threatRockEventPending;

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
        public bool sfxSamplerUnlocked;
        public bool sfxSamplerDevicePositionCustomized;
        public Vector2 sfxSamplerDeviceSourcePosition;
        public bool producerCollabUsedSfx;
        public int producerFeatArchiveScore;
        public int producerFeatArchiveInternetTraffic;
        public string producerFeatArchiveSongTitle;
        public float producerFeatArchiveVocalOffset;
        public int producerFeatDialogueStep;
        public int[] producerFeatDialogueChoices;
        public int producerFeatOpeningRevealCount;
        public int producerFeatResponseRevealCount;

        // Editor-only live-workspace payload. Normal career loads deliberately
        // ignore these fields; they exist so a script/domain reload can resume
        // the exact production page instead of behaving like a fresh launch.
        public int hotReloadStage = -1;
        public string hotReloadBeatFileId = "";
        public string hotReloadVocalFileId = "";
        public bool[] hotReloadPattern;
        public int[] hotReloadMelodyPitches;
        public int[] hotReloadMelodyLengths;
        public int[] hotReloadMelodyOctaveOffsets;
        public float[] hotReloadMelodyVelocities;
        public int[] hotReloadMelodyLaneLengths;
    }

    private void OnEnable()
    {
#if UNITY_EDITOR
        if (Application.isPlaying)
            EnsureRoomRuntimeReady();
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -=
            MarkCareerHotReloadPending;
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload +=
            MarkCareerHotReloadPending;
        if (Application.isPlaying &&
            !careerHotReloadRestoreActive &&
            (UnityEditor.SessionState.GetBool(CareerHotReloadSessionKey, false) ||
             !string.IsNullOrWhiteSpace(UnityEditor.SessionState.GetString(
                 CareerHotReloadSnapshotKey, ""))))
        {
            careerHotReloadRestoreActive = true;
            StartCoroutine(RestoreCareerAfterHotReload());
        }
#endif
    }

    private void OnDisable()
    {
        StopRecordStoreSigningPenLoop();
#if UNITY_EDITOR
        if (Application.isPlaying && UnityEditor.EditorApplication.isCompiling)
        {
            UnityEditor.SessionState.SetBool(CareerHotReloadSessionKey, true);
            CaptureCareerHotReloadSnapshot();
        }
        else if (!Application.isPlaying)
        {
            ClearCareerHotReloadSession();
        }
        UnityEditor.AssemblyReloadEvents.beforeAssemblyReload -=
            MarkCareerHotReloadPending;
#endif
    }

#if UNITY_EDITOR
    private void MarkCareerHotReloadPending()
    {
        if (!Application.isPlaying || suppressCareerSaveForTitleReload) return;
        UnityEditor.SessionState.SetBool(CareerHotReloadSessionKey, true);
        CaptureLiveWorkspaceAudioForHotReload();
        CaptureCareerHotReloadSnapshot();
        // Capture the live dialogue/reveal checkpoint before Unity destroys
        // the old managed instance. OnDestroy deliberately skips saves during
        // compilation, so this callback is the last reliable pre-reload hook.
        SaveCareerProgressImmediately();
        // The project-file library is persisted separately from career data.
        // Save it before Unity rebuilds readonly runtime collections, otherwise
        // a later single-file save can overwrite library.json with a partial
        // post-reload list.
        if (firstChapterMusicLibraryLoaded &&
            firstChapterMusicLibrary.Count > 0)
            SaveFirstChapterMusicLibrary(true);
    }

    private bool CaptureCareerHotReloadSnapshot()
    {
        if (suppressCareerSaveForTitleReload || showingPrologue ||
            string.IsNullOrWhiteSpace(playerId)) return false;
        try
        {
            UnityEditor.SessionState.SetString(CareerHotReloadSnapshotKey,
                JsonUtility.ToJson(BuildCareerSaveData(true)));
            return true;
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Career hot-reload snapshot could not be " +
                             "captured: " + exception.Message);
            return false;
        }
    }

    private bool TryApplyCareerHotReloadSnapshot()
    {
        var json = UnityEditor.SessionState.GetString(
            CareerHotReloadSnapshotKey, "");
        if (string.IsNullOrWhiteSpace(json)) return false;
        try
        {
            var data = JsonUtility.FromJson<CareerSaveData>(json);
            if (!CareerSaveIsSupported(data)) return false;
            ApplyCareerSaveData(data);
            pendingHotReloadWorkspace = data;
            return true;
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Career hot-reload snapshot could not be " +
                             "restored: " + exception.Message);
            return false;
        }
    }

    private static void ClearCareerHotReloadSession()
    {
        UnityEditor.SessionState.EraseBool(CareerHotReloadSessionKey);
        UnityEditor.SessionState.EraseString(CareerHotReloadSnapshotKey);
    }

    private IEnumerator RestoreCareerAfterHotReload()
    {
        // Wait until Unity has rebound scene objects and AudioSources to the
        // freshly loaded assembly, then restore non-serialized archive data.
        yield return null;
        try
        {
            if (!Application.isPlaying || suppressCareerSaveForTitleReload)
                yield break;
            if (TryApplyCareerHotReloadSnapshot())
            {
                ResumeFreestyleAfterCareerLoadIfReady();
                LoadCareerArchiveAudio();
                SaveCareerProgressImmediately();
                nextCareerAutosaveAt = Time.unscaledTime +
                                       CareerAutosaveSeconds;
                Debug.Log("Career restored from the live hot-reload " +
                          "snapshot.");
            }
            else
            {
                TryLoadCareerProgress();
            }
            ReloadFirstChapterMusicLibraryAfterHotReload();
            RestoreLiveWorkspaceAfterHotReload(pendingHotReloadWorkspace);
        }
        finally
        {
            pendingHotReloadWorkspace = null;
            careerHotReloadRestoreActive = false;
            ClearCareerHotReloadSession();
        }
    }

    private void CaptureLiveWorkspaceAudioForHotReload()
    {
        var productionPage = stage == Stage.Beat || stage == Stage.Lyrics ||
                             stage == Stage.Record || stage == Stage.Mix ||
                             stage == Stage.Release;
        if (!productionPage) return;

        // Dynamic AudioClips do not survive Unity's domain reload. Put stable
        // copies in the project-file library before the managed object dies.
        if (beatSource != null && beatSource.clip != null)
            CaptureCurrentBeatMusicFile();
        if (vocalClip != null && !isRecording && !isArmingRecording &&
            !isPreparingRecordedTake)
            CaptureCurrentVocalMusicFilePreservingTake();
    }

    private void RestoreLiveWorkspaceAfterHotReload(CareerSaveData data)
    {
        if (data == null || data.hotReloadStage < (int)Stage.Beat ||
            data.hotReloadStage > (int)Stage.Release) return;

        RestoreHotReloadArray(data.hotReloadPattern, pattern);
        RestoreHotReloadArray(data.hotReloadMelodyPitches, melodyPitches);
        RestoreHotReloadArray(data.hotReloadMelodyLengths, melodyLengths);
        RestoreHotReloadArray(data.hotReloadMelodyOctaveOffsets,
            melodyOctaveOffsets);
        RestoreHotReloadArray(data.hotReloadMelodyVelocities,
            melodyVelocities);
        RestoreHotReloadArray(data.hotReloadMelodyLaneLengths,
            melodyLaneLengths);
        SyncMelodyRollFromPattern();

        currentBeatMusicFileId = data.hotReloadBeatFileId ?? "";
        currentVocalMusicFileId = data.hotReloadVocalFileId ?? "";
        var beatFile = FindMusicFile(currentBeatMusicFileId);
        var vocalFile = FindMusicFile(currentVocalMusicFileId);
        if (beatFile?.clip != null && beatSource != null)
        {
            beatSource.Stop();
            beatSource.clip = beatFile.clip;
            beatSource.loop = true;
            beatSource.time = 0f;
        }
        vocalClip = vocalFile?.clip;
        autoToneClip = null;
        if (vocalSource != null)
        {
            vocalSource.Stop();
            vocalSource.clip = ActiveVocalClip();
            if (vocalSource.clip != null) vocalSource.time = 0f;
        }

        stage = (Stage)data.hotReloadStage;
        beatWorkspaceNeedsFreshStart = false;
        titleScreenOpen = false;
        showingPrologue = false;
        status = SettingsText("热更新完成 · Beat 与 Vocal 已恢复",
            "HOT RELOAD COMPLETE · BEAT AND VOCAL RESTORED");
    }

    private static void RestoreHotReloadArray(bool[] source, bool[,] target)
    {
        if (source == null) return;
        var index = 0;
        for (var row = 0; row < target.GetLength(0); row++)
        for (var column = 0; column < target.GetLength(1); column++)
            if (index < source.Length) target[row, column] = source[index++];
    }

    private static void RestoreHotReloadArray(int[] source, int[] target)
    {
        if (source == null) return;
        Array.Copy(source, target, Math.Min(source.Length, target.Length));
    }

    private static void RestoreHotReloadArray(float[] source, float[] target)
    {
        if (source == null) return;
        Array.Copy(source, target, Math.Min(source.Length, target.Length));
    }

    private static void RestoreHotReloadArray(int[] source, int[,] target)
    {
        if (source == null) return;
        var index = 0;
        for (var row = 0; row < target.GetLength(0); row++)
        for (var column = 0; column < target.GetLength(1); column++)
            if (index < source.Length) target[row, column] = source[index++];
    }

    private static bool[] FlattenHotReloadArray(bool[,] source)
    {
        var result = new bool[source.Length];
        var index = 0;
        for (var row = 0; row < source.GetLength(0); row++)
        for (var column = 0; column < source.GetLength(1); column++)
            result[index++] = source[row, column];
        return result;
    }

    private static int[] FlattenHotReloadArray(int[,] source)
    {
        var result = new int[source.Length];
        var index = 0;
        for (var row = 0; row < source.GetLength(0); row++)
        for (var column = 0; column < source.GetLength(1); column++)
            result[index++] = source[row, column];
        return result;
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
        // During an Editor domain reload, readonly arrays have already been
        // reconstructed before the restore coroutine gets its first frame.
        // Never allow autosave or a UI callback in that gap to persist their
        // default values over the player's live career.
        if (CareerSaveSuppressedForHotReload()) return;
        SaveCareerProgressImmediately();
    }

    private void SaveCareerProgressImmediately()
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

    private CareerSaveData BuildCareerSaveData(
        bool includeHotReloadWorkspace = false)
    {
        ReconcileCareerProgress();
        EnsureStyleArchiveStateSize();
        var data = new CareerSaveData
        {
            savedAtUtc = DateTime.UtcNow.ToString("O"),
            playerId = playerId,
            roomState = modularRoomController == null
                ? new RoomState()
                : modularRoomController.CaptureState(),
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
            chordModeUnlocked = chordModeUnlocked,
            chordModeTutorialSeen = chordModeTutorialSeen,
            chordModeData = committedChordModeData?.Clone(),
            internetStudioIntroSeen = internetStudioIntroSeen,
            internetChallengeContactUnlocked = internetChallengeContactUnlocked,
            internetChallengeContactUnread = internetChallengeContactUnread,
            viralLiveGuideSeen = viralLiveGuideSeen,
            recordStoreUnlocked = recordStoreUnlocked,
            recordStoreOwnerIntroduced = recordStoreOwnerIntroduced,
            recordStoreOwnerEventPending = recordStoreOwnerEventPending ||
                                           recordStoreOwnerEventActive,
            recordStoreOwnerIntroSongTitle = recordStoreOwnerIntroSongTitle,
            recordStoreAlbumLedger = recordStoreAlbumLedger == null
                ? new RecordStoreAlbumLedger()
                : recordStoreAlbumLedger.Clone(),
            currentGameDay = economyGameClock.CurrentGameDay,
            emoBoyRequest = emoBoyRequest.Clone(),
            novaRadioStory = novaRadioStory.Clone(),
            viralChallengeRecord = viralChallengeRecord == null
                ? new ViralChallengeRecord()
                : viralChallengeRecord.Clone(),
            livehouseData = livehouseData == null
                ? new LivehouseData() : livehouseData.Clone(),
            livehouseInviteUnlocked = livehouseInviteUnlocked,
            livehouseInviteUnread = livehouseInviteUnread,
            livehouseFirstExitDialoguePending =
                livehouseFirstExitDialoguePending,
            livehouseFirstExitDialogueSeen = livehouseFirstExitDialogueSeen,
            cash = cash,
            oddOneCurrentRound = oddOneCurrentRound,
            oddOneHighestUnlockedRound = oddOneHighestUnlockedRound,
            oddOneStake = oddOneStake,
            oddOnePick = (int)oddOnePick,
            oddOneBetLocked = oddOneBetLocked,
            oddOneSettlementShown = oddOneSettlementShown,
            oddOneLastBattleWon = oddOneLastBattleWon,
            oddOneLastPayout = oddOneLastPayout,
            oddOneLastResultRound = oddOneLastResultRound,
            oddOneOpponentProfileIndex = oddOneOpponentProfileIndex,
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
            pillMixesRemaining = pillMixesRemaining,
            pillEffectActive = pillEffectActive,
            pillEffectActivatedUtcTicks = pillEffectActivatedUtcTicks,
            drugInventory = drugInventory == null
                ? new DrugInventory() : drugInventory.Clone(),
            storeFoodInventory = (int[])storeFoodInventory.Clone(),
            activeFoodMix = (bool[])activeFoodMix.Clone(),
            foodMixRemainingDays = foodMixRemainingDays,
            foodMixLastGameDay = foodMixLastGameDay,
            alteredState = playerAlteredState.Snapshot(),
            unlockedAlteredExclusiveSfxIds =
                unlockedAlteredExclusiveSfxIds.ToArray(),
            pillSellerContactUnlocked = pillSellerContactUnlocked,
            pillSellerContactUnread = pillSellerContactUnread,
            pillSellerDialogueStep = pillSellerDialogueStep,
            pillSellerDialogueChoices = (int[])pillSellerDialogueChoices.Clone(),
            pillSellerResponseRevealCount = pillSellerResponseRevealCount,
            completedTasks = (bool[])completedTasks.Clone(),
            styleArchiveUnlocked = (bool[])styleArchiveUnlocked.Clone(),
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
            completedTaskSongTitles = (string[])completedTaskSongTitles.Clone(),
            completedTaskVocalOffsets = (float[])completedTaskVocalOffsets.Clone(),
            labelObjectiveTiers = (int[])labelObjectiveTiers.Clone(),
            recentReleasePlays = recentReleasePlays.ToArray(),
            recentReleaseRatings = recentReleaseRatings.ToArray(),
            recentReleaseControversy = recentReleaseControversy.ToArray(),
            bassTrackUnlocked = bassTrackUnlocked,
            autoToneUnlocked = autoToneUnlocked,
            autoToneEnabled = autoToneEnabled,
            voiceFxMacrosInitialized = true,
            hyperVocalEnabled = hyperVocalEnabled,
            correctionMacro = hyperVocalCorrectionMacro,
            textureMacro = hyperVocalTextureMacro,
            spaceMacro = hyperVocalSpaceMacro,
            voiceMacro = hyperVocalVoiceMacro,
            hyperVocalTune = hyperVocalTune,
            hyperVocalPitchSemitones = hyperVocalPitchSemitones,
            hyperVocalFormantSemitones = hyperVocalFormantSemitones,
            hyperVocalCrush = hyperVocalCrush,
            hyperVocalWidth = hyperVocalWidth,
            melodyInstrument = melodyInstrument,
            melodyInstrumentUnlocked = (bool[])melodyInstrumentUnlocked.Clone(),
            soundUnlocked = (bool[])soundUnlocked.Clone(),
            storePurchased = (bool[])storePurchased.Clone(),
            gearEquipped = (bool[])gearEquipped.Clone(),
            beatBpms = (int[])beatBpms.Clone(),
            oldSchoolDrumKitUnlocked = oldSchoolDrumKitUnlocked,
            oldSchoolDrumKitEquipped = oldSchoolDrumKitEquipped,
            sampleSoundMachineUnlocked = sampleSoundMachineUnlocked,
            // Active sampler discovery resumes from the phone's Continue
            // card after a safe load instead of being mistaken for a verdict.
            firstReleaseKitEventPending = firstReleaseKitEventActive,
            firstReleaseVerdictTier = firstReleaseVerdictTier,
            firstReleaseTaskReward = firstReleaseTaskReward,
            firstReleaseDirectionScore = firstReleaseDirectionScore,
            firstReleaseSubmittedBpm = firstReleaseSubmittedBpm,
            firstReleaseJazzStyleScore = firstReleaseJazzStyleScore,
            firstReleaseBoomBapStyleScore = firstReleaseBoomBapStyleScore,
            firstReleaseOldSchoolStyleScore = firstReleaseOldSchoolStyleScore,
            firstReleasePhoneReviewAvailable =
                firstReleasePhoneReviewAvailable,
            firstReleasePhoneReviewUnread = firstReleasePhoneReviewUnread,
            firstReleasePhoneReviewChoice = firstReleasePhoneReviewChoice,
            firstReleasePhoneReviewOpeningRevealCount =
                firstReleasePhoneReviewOpeningRevealCount,
            firstReleasePhoneReviewResponseRevealCount =
                firstReleasePhoneReviewResponseRevealCount,
            firstReleasePhoneRewardClaimed = firstReleasePhoneRewardClaimed,
            dreamReviewAvailable = dreamReviewAvailable,
            dreamReviewUnread = dreamReviewUnread,
            dreamTrapRequirementMet = dreamTrapRequirementMet,
            dreamTrapStyleScore = dreamTrapStyleScore,
            dreamReviewRevealCount = dreamReviewRevealCount,
            dreamRewardClaimed = dreamRewardClaimed,
            dreamRewardPaid = dreamRewardPaid,
            djMikeContactUnlocked = djMikeContactUnlocked,
            djMikeContactNew = djMikeContactNew,
            djMikeResponseRevealCount = djMikeResponseRevealCount,
            djMikeBeatReviewTier = djMikeBeatReviewTier,
            djMikeBeatReviewChoice = djMikeBeatReviewChoice,
            djMikeBeatReviewOpeningRevealCount =
                djMikeBeatReviewOpeningRevealCount,
            djMikeBeatReviewResponseRevealCount =
                djMikeBeatReviewResponseRevealCount,
            djMikeBeatReviewRewardClaimed =
                djMikeBeatReviewRewardClaimed,
            djMikeBeatReviewRewardPaid = djMikeBeatReviewRewardPaid,
            djMikeUsedPersonalSample = djMikeUsedPersonalSample,
            djMikePersonalSampleStrong = djMikePersonalSampleStrong,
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
            stillAliveDialogueStep = stillAliveDialogueStep,
            stillAliveDialogueRevealCount = stillAliveDialogueRevealCount,
            heartbreakDialogueStep = heartbreakDialogueStep,
            heartbreakDialogueChoices = (int[])heartbreakDialogueChoices.Clone(),
            heartbreakDialogueRevealCount = heartbreakDialogueRevealCount,
            heartbreakReviewTier = heartbreakReviewTier,
            heartbreakReviewChoice = heartbreakReviewChoice,
            heartbreakReviewOpeningRevealCount =
                heartbreakReviewOpeningRevealCount,
            heartbreakReviewResponseRevealCount =
                heartbreakReviewResponseRevealCount,
            heartbreakReviewRewardClaimed =
                heartbreakReviewRewardClaimed,
            heartbreakReviewRewardPaid = heartbreakReviewRewardPaid,
            heartbreakSubmittedScore = heartbreakSubmittedScore,
            heartbreakSubmittedRelevance = heartbreakSubmittedRelevance,
            heartbreakSubmittedDarkness = heartbreakSubmittedDarkness,
            heartbreakSubmittedEnergy = heartbreakSubmittedEnergy,
            heartbreakSubmittedChaos = heartbreakSubmittedChaos,
            heartbreakSubmittedWeirdness = heartbreakSubmittedWeirdness,
            heartbreakSubmittedHasMoodEvidence =
                heartbreakSubmittedHasMoodEvidence,
            heartbreakSubmittedVoiceFxApplied =
                heartbreakSubmittedVoiceFxApplied,
            heartbreakSubmittedVoiceTexture =
                heartbreakSubmittedVoiceTexture,
            heartbreakSubmittedVoiceClarity =
                heartbreakSubmittedVoiceClarity,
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
            track05First808Placed = track05First808Placed,
            track05ReviewRevealCount = track05ReviewRevealCount,
            track05ReviewTier = track05ReviewTier,
            track05SubmittedMelodyNotes = track05SubmittedMelodyNotes,
            feyaArrivalPending = feyaArrivalPending,
            feyaArrivalWasActive = feyaArrivalActive,
            feyaArrivalChoice = feyaArrivalChoice,
            feyaStudioFirstVisitComplete = feyaStudioFirstVisitComplete,
            feyaStudioVisitPreviousDefinitionIndex =
                feyaStudioVisitPreviousDefinitionIndex,
            feyaStudioVisitPositionCustomized =
                feyaStudioVisitPositionCustomized,
            feyaStudioVisitPositionX = feyaStudioVisitPosition.x,
            feyaStudioVisitPositionY = feyaStudioVisitPosition.y,
            dissContactNew = dissContactNew,
            listenerContactNew = listenerContactNew,
            dissRewardClaimed = dissRewardClaimed,
            dissStoryComplete = dissStoryComplete,
            windowBroken = windowBroken,
            threatRockEventPlayed = threatRockEventPlayed,
            threatRockEventPending = threatRockEventPending,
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
            sfxSamplerUnlocked = sfxSamplerUnlocked,
            sfxSamplerDevicePositionCustomized =
                sfxSamplerDevicePositionCustomized,
            sfxSamplerDeviceSourcePosition =
                sfxSamplerDeviceSourcePosition,
            producerCollabUsedSfx = producerCollabUsedSfx,
            producerFeatArchiveScore = producerFeatArchiveScore,
            producerFeatArchiveInternetTraffic =
                producerFeatArchiveInternetTraffic,
            producerFeatArchiveSongTitle = producerFeatArchiveSongTitle,
            producerFeatArchiveVocalOffset = producerFeatArchiveVocalOffset,
            producerFeatDialogueStep = producerFeatDialogueStep,
            producerFeatDialogueChoices = (int[])producerFeatDialogueChoices.Clone(),
            producerFeatOpeningRevealCount = producerFeatOpeningRevealCount,
            producerFeatResponseRevealCount = producerFeatResponseRevealCount
        };
#if UNITY_EDITOR
        if (includeHotReloadWorkspace)
        {
            data.hotReloadStage = (int)stage;
            data.hotReloadBeatFileId = currentBeatMusicFileId ?? "";
            data.hotReloadVocalFileId = currentVocalMusicFileId ?? "";
            data.hotReloadPattern = FlattenHotReloadArray(pattern);
            data.hotReloadMelodyPitches = (int[])melodyPitches.Clone();
            data.hotReloadMelodyLengths = (int[])melodyLengths.Clone();
            data.hotReloadMelodyOctaveOffsets =
                (int[])melodyOctaveOffsets.Clone();
            data.hotReloadMelodyVelocities =
                (float[])melodyVelocities.Clone();
            data.hotReloadMelodyLaneLengths =
                FlattenHotReloadArray(melodyLaneLengths);
        }
#endif
        return data;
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
        if (modularRoomController != null)
            modularRoomController.ApplyState(data.roomState);
        playerId = data.playerId.Trim().ToUpperInvariant();
        showingPrologue = false;
        prologuePage = 0;
        stage = Stage.Brief;
        phoneOpen = false;
        settingsOpen = false;
        storeOpen = false;
        sfxSamplerDesktopOpen = false;
        notebookOpen = false;
        cityMapOpen = false;
        dissBattleOpen = false;
        recordStoreOpen = false;
        recordStoreOwnerEventActive = false;
        internetStudioActive = data.internetStudioActive;
        internetDistrictStoryUnlocked = data.internetDistrictStoryUnlocked;
        internetStudioIntroSeen = data.internetStudioIntroSeen;
        internetStudioIntroActive = false;
        var savedViralChallengeCompleted =
            data.viralChallengeRecord != null &&
            !string.IsNullOrEmpty(data.viralChallengeRecord.challengeType);
        internetChallengeContactUnlocked =
            data.internetChallengeContactUnlocked ||
            internetDistrictStoryUnlocked || savedViralChallengeCompleted;
        internetChallengeContactUnread =
            !savedViralChallengeCompleted &&
            (data.internetChallengeContactUnread ||
             internetDistrictStoryUnlocked &&
             !data.internetChallengeContactUnlocked);
        viralLiveGuideSeen = data.viralLiveGuideSeen ||
                             savedViralChallengeCompleted;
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
        RestoreChordModeSessionData(data.chordModeData,
            data.chordModeUnlocked || internetDistrictStoryUnlocked,
            data.chordModeTutorialSeen);
        viralChallengeRecord = data.viralChallengeRecord == null
            ? new ViralChallengeRecord()
            : data.viralChallengeRecord.Clone();
        emoBoyRequest = data.emoBoyRequest == null
            ? new EmoBoyRequestState() : data.emoBoyRequest.Clone();
        emoBoyRequest.Normalize(!string.IsNullOrEmpty(viralChallengeRecord.challengeType),
            viralChallengeRecord.peakViewers, viralChallengeRecord.challengeType);
        emoBoyNextRevealAt = Time.unscaledTime + .62f;
        var hadSavedNovaRadioStory = data.novaRadioStory != null;
        novaRadioStory = hadSavedNovaRadioStory
            ? data.novaRadioStory.Clone()
            : new NovaRadioStoryState();
        livehouseData = data.version >= 54 && data.livehouseData != null
            ? data.livehouseData.Clone() : new LivehouseData();
        livehouseInviteUnlocked = data.version >= 58 &&
                                  data.livehouseInviteUnlocked;
        livehouseInviteUnread = livehouseInviteUnlocked &&
                                data.livehouseInviteUnread;
        livehouseFirstExitDialogueSeen = data.version >= 59 &&
                                         data.livehouseFirstExitDialogueSeen;
        livehouseFirstExitDialoguePending = data.version >= 59 &&
            data.livehouseFirstExitDialoguePending &&
            !livehouseFirstExitDialogueSeen;
        livehouseFirstExitDialogueLine = 0;
        livehouseFirstExitDialogueRevealLine = -1;
        RestoreNovaRadioStoryAfterLoad(hadSavedNovaRadioStory);
        freeSessionMode = false;
        beatWorkspaceNeedsFreshStart = true;
        selectedPublisher = data.selectedPublisher;
        briefIndex = Mathf.Clamp(data.briefIndex, 0, briefs.Length - 1);
        beatIndex = Mathf.Clamp(data.beatIndex, 0, beatNames.Length - 1);
        firstSongTutorialComplete = data.firstSongTutorialComplete;
        firstSongProductionGuideDismissed = data.firstSongProductionGuideDismissed;
        firstSongProductionGuideStep = Mathf.Clamp(data.firstSongProductionGuideStep,
            0, FirstSongProductionGuideLastStep);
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
        if (internetChallengeContactUnread || emoBoyRequest.unread ||
            novaRadioStory.unread)
        {
            taskUnread = true;
            contactsUnread = true;
        }

        cash = Mathf.Max(0, data.cash);
        oddOneCurrentRound = data.version >= 28
            ? Mathf.Clamp(data.oddOneCurrentRound, 1,
                OddOneBettingPolicy.RoundCount)
            : 1;
        oddOneHighestUnlockedRound = data.version >= 28
            ? Mathf.Clamp(data.oddOneHighestUnlockedRound, 1,
                OddOneBettingPolicy.RoundCount)
            : 1;
        oddOneCurrentRound = Mathf.Min(oddOneCurrentRound,
            oddOneHighestUnlockedRound);
        oddOneStake = data.version >= 28 ? Mathf.Max(0, data.oddOneStake) : 0;
        oddOnePick = data.version >= 28 && data.oddOnePick == 1
            ? OddOneBettingPolicy.Pick.Opponent
            : OddOneBettingPolicy.Pick.Player;
        oddOneBetLocked = data.version >= 28 && data.oddOneBetLocked &&
                              oddOneStake > 0;
        oddOneSettlementShown = data.version >= 28 &&
                                data.oddOneSettlementShown;
        oddOneLastBattleWon = oddOneSettlementShown &&
                              data.oddOneLastBattleWon;
        oddOneLastPayout = oddOneSettlementShown
            ? Mathf.Max(0, data.oddOneLastPayout) : 0;
        oddOneLastResultRound = oddOneSettlementShown
            ? Mathf.Clamp(data.oddOneLastResultRound, 1,
                OddOneBettingPolicy.RoundCount) : 0;
        oddOneBattleActive = false;
        oddOneLaunchRequested = false;
        // The displayed rival is shared by ODD ONE and the Diss entrance even
        // before a bet is locked. Restore that matchmaking choice so reopening
        // the game cannot make the two surfaces disagree.
        oddOneOpponentProfileIndex = data.version >= 28 &&
                                     data.oddOneOpponentProfileIndex >= 0 &&
                                     data.oddOneOpponentProfileIndex <
                                     DissOpponentNames.Length
            ? data.oddOneOpponentProfileIndex
            : -1;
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
        pillEffectActivatedUtcTicks = data.pillEffectActivatedUtcTicks > 0
            ? data.pillEffectActivatedUtcTicks : DateTime.UtcNow.Ticks;
        drugInventory = data.version >= 39 && data.drugInventory != null
            ? data.drugInventory.Clone() : new DrugInventory();
        Array.Clear(storeFoodInventory, 0, storeFoodInventory.Length);
        if (data.storeFoodInventory != null)
            for (var foodIndex = 0; foodIndex < Mathf.Min(
                     storeFoodInventory.Length, data.storeFoodInventory.Length);
                 foodIndex++)
                storeFoodInventory[foodIndex] = Mathf.Max(0,
                    data.storeFoodInventory[foodIndex]);
        Array.Clear(activeFoodMix, 0, activeFoodMix.Length);
        if (data.activeFoodMix != null)
            Array.Copy(data.activeFoodMix, activeFoodMix,
                Mathf.Min(data.activeFoodMix.Length, activeFoodMix.Length));
        foodMixRemainingDays = Mathf.Max(0f, data.foodMixRemainingDays);
        foodMixLastGameDay = Mathf.Max(0f, data.foodMixLastGameDay);
        foodMixDialogOpen = false;
        selectedPillUseCount = Mathf.Clamp(selectedPillUseCount, 1,
            Mathf.Max(1, drugInventory.ownedCount));
        // Legacy three-mix saves migrate into one active session.
        pillMixesRemaining = 0;
        pillSellerContactUnlocked = data.pillSellerContactUnlocked ||
                                    data.pillSellerDialogueStep > 0;
        pillSellerContactUnread = data.pillSellerContactUnread;
        pillSellerDialogueStep = Mathf.Clamp(data.pillSellerDialogueStep, 0, 2);
        CopySaveArray(data.pillSellerDialogueChoices, pillSellerDialogueChoices);
        pillSellerResponseRevealCount = Mathf.Max(0,
            data.pillSellerResponseRevealCount);

        CopySaveArray(data.completedTasks, completedTasks);
        recordStoreUnlocked = data.version >= 32 &&
                              data.recordStoreUnlocked;
        recordStoreOwnerIntroduced = recordStoreUnlocked ||
                                     data.version >= 32 &&
                                     data.recordStoreOwnerIntroduced;
        recordStoreOwnerEventPending = !recordStoreOwnerIntroduced &&
            completedTasks.Length > 3 && completedTasks[3] &&
            (data.version < 32 || data.recordStoreOwnerEventPending ||
             !data.recordStoreUnlocked);
        recordStoreOwnerIntroSongTitle =
            data.recordStoreOwnerIntroSongTitle ?? "";
        recordStoreAlbumLedger = data.recordStoreAlbumLedger == null
            ? new RecordStoreAlbumLedger()
            : data.recordStoreAlbumLedger.Clone();
        if (data.version < 36 && RecordStorePendingIncome() > 0)
        {
            recordStoreAlbumLedger.statementUnread = true;
            recordStoreAlbumLedger.unvisitedSettlementWeeks = 1;
        }
        if (data.version < 35 && recordStoreAlbumLedger.albums != null)
        {
            for (var albumIndex = 0;
                 albumIndex < recordStoreAlbumLedger.albums.Count;
                 albumIndex++)
            {
                var album = recordStoreAlbumLedger.albums[albumIndex];
                if (album != null)
                    album.customerSalesVisualized = Mathf.Max(0, album.sold);
            }
        }
        economyGameClock.Restore(data.version >= 34
            ? data.currentGameDay
            : 0f);
        if (data.version >= 39 && data.alteredState != null)
            playerAlteredState.Restore(data.alteredState,
                economyGameClock.CurrentGameDay);
        else if (data.pillEffectActive || data.pillMixesRemaining > 0)
            playerAlteredState.Activate(1,
                economyGameClock.CurrentGameDay);
        else
            playerAlteredState.Clear(economyGameClock.CurrentGameDay);
        pillEffectActive = playerAlteredState.IsActive;
        unlockedAlteredExclusiveSfxIds.Clear();
        if (data.version >= 40 &&
            data.unlockedAlteredExclusiveSfxIds != null)
            foreach (var id in data.unlockedAlteredExclusiveSfxIds)
                if (FindDiscoverableSfxDefinition(id) != null &&
                    !unlockedAlteredExclusiveSfxIds.Contains(id))
                    unlockedAlteredExclusiveSfxIds.Add(id);
        if (firstChapterMusicLibraryLoaded)
            SyncAlteredExclusiveSfxLibrary();
        MigrateRecordStoreEconomyClock(data.version);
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
        CopySaveArray(data.completedTaskSongTitles, completedTaskSongTitles);
        CopySaveArray(data.completedTaskVocalOffsets, completedTaskVocalOffsets);
        CopySaveArray(data.labelObjectiveTiers, labelObjectiveTiers);
        ReplaceSaveList(recentReleasePlays, data.recentReleasePlays);
        ReplaceSaveList(recentReleaseRatings, data.recentReleaseRatings);
        ReplaceSaveList(recentReleaseControversy,
            data.recentReleaseControversy);

        bassTrackUnlocked = data.bassTrackUnlocked;
        autoToneUnlocked = data.autoToneUnlocked;
        autoToneEnabled = autoToneUnlocked && data.autoToneEnabled;
        VoiceFxRenderSettings voiceFx;
        if (data.version >= 30 && data.voiceFxMacrosInitialized)
            voiceFx = HyperVocalEffect.ResolveMacros(data.hyperVocalEnabled,
                data.correctionMacro, data.textureMacro, data.spaceMacro,
                data.version >= 37 ? data.voiceMacro :
                    HyperVocalEffect.DefaultVoiceMacro);
        else if (data.version >= 30)
            voiceFx = HyperVocalEffect.MacrosFromLegacy(
                data.hyperVocalEnabled, data.hyperVocalTune,
                data.hyperVocalPitchSemitones,
                data.hyperVocalFormantSemitones, data.hyperVocalCrush,
                data.hyperVocalWidth);
        else
            voiceFx = HyperVocalEffect.ResolveMacros(false,
                HyperVocalEffect.DefaultCorrectionMacro,
                HyperVocalEffect.DefaultTextureMacro,
                HyperVocalEffect.DefaultSpaceMacro,
                HyperVocalEffect.DefaultVoiceMacro);
        hyperVocalEnabled = voiceFx.enabled;
        hyperVocalCorrectionMacro = voiceFx.correctionMacro;
        hyperVocalTextureMacro = voiceFx.textureMacro;
        hyperVocalSpaceMacro = voiceFx.spaceMacro;
        hyperVocalVoiceMacro = voiceFx.voiceMacro;
        hyperVocalTune = voiceFx.tuneStrength;
        hyperVocalPitchSemitones = voiceFx.pitchSemitones;
        hyperVocalFormantSemitones = voiceFx.formantSemitones;
        hyperVocalCrush = voiceFx.crush;
        hyperVocalWidth = voiceFx.width;
        CopySaveArray(data.melodyInstrumentUnlocked,
            melodyInstrumentUnlocked, true);
        // These timbres belong to the upgraded chapter-two studio. Repair old
        // chapter-one saves that inherited the former unlocked-by-default
        // values, and grant them to chapter-two saves made before this gate.
        SetChapterTwoStudioMelodyInstrumentsUnlocked(
            internetDistrictStoryUnlocked);
        CopySaveArray(data.soundUnlocked, soundUnlocked, true);
        CopySaveArray(data.storePurchased, storePurchased);
        RepairVoiceChangerOwnershipFromDurableEvidence();
        EnsureStyleArchiveStateSize();
        CopySaveArray(data.styleArchiveUnlocked, styleArchiveUnlocked);
        // Careers created before the archive already encountered some styles.
        // Migrate those discoveries silently from stable progress checkpoints.
        if (data.version < 38 || data.styleArchiveUnlocked == null)
        {
            if (completedTasks.Length > 0 && completedTasks[0])
            {
                styleArchiveUnlocked[StyleArchiveIndex("boom_bap")] = true;
                styleArchiveUnlocked[StyleArchiveIndex("jazz_hiphop")] = true;
            }
            if (completedTasks.Length > 2 && completedTasks[2])
                styleArchiveUnlocked[StyleArchiveIndex("trap")] = true;
            if (completedTasks.Length > 3 && completedTasks[3])
                styleArchiveUnlocked[StyleArchiveIndex("emo_rap")] = true;
        }
        CopySaveArray(data.gearEquipped, gearEquipped);
        CopySaveArray(data.beatBpms, beatBpms);
        melodyInstrument = Mathf.Clamp(data.melodyInstrument, 0,
            melodyInstrumentUnlocked.Length - 1);
        if (!melodyInstrumentUnlocked[melodyInstrument]) melodyInstrument = 0;
        oldSchoolDrumKitUnlocked = data.version < 21 ||
                                   data.oldSchoolDrumKitUnlocked;
        oldSchoolDrumKitEquipped = oldSchoolDrumKitUnlocked &&
                                   data.oldSchoolDrumKitEquipped;
        sampleSoundMachineUnlocked = data.version < 21
            ? completedTasks[0] && !data.firstReleaseKitEventPending
            : data.sampleSoundMachineUnlocked;
        var migrateLegacyFirstReleaseEvent = data.version < 23 &&
            completedTasks[0] && data.firstReleaseKitEventPending &&
            !sampleSoundMachineUnlocked;
        firstReleaseVerdictTier = data.version >= 23
            ? Mathf.Clamp(data.firstReleaseVerdictTier, -1, 2)
            : migrateLegacyFirstReleaseEvent
                ? ChapterOnePresentationPolicy.FirstReleaseCompleted : -1;
        firstReleaseTaskReward = data.version >= 23
            ? Mathf.Max(-1, data.firstReleaseTaskReward)
            : firstReleaseVerdictTier >= 0
                ? ChapterOnePresentationPolicy.FirstReleaseReward(
                    firstReleaseVerdictTier) : -1;
        firstReleaseDirectionScore = data.version >= 49
            ? Mathf.Clamp(data.firstReleaseDirectionScore, -1, 100) : -1;
        firstReleaseSubmittedBpm = data.version >= 49
            ? Mathf.Max(-1f, data.firstReleaseSubmittedBpm) : -1f;
        firstReleaseJazzStyleScore = data.version >= 50
            ? Mathf.Clamp(data.firstReleaseJazzStyleScore, -1f, 100f) : -1f;
        firstReleaseBoomBapStyleScore = data.version >= 50
            ? Mathf.Clamp(data.firstReleaseBoomBapStyleScore, -1f, 100f) : -1f;
        firstReleaseOldSchoolStyleScore = data.version >= 50
            ? Mathf.Clamp(data.firstReleaseOldSchoolStyleScore, -1f, 100f) : -1f;
        firstReleasePhoneReviewAvailable = data.version >= 23
            ? data.firstReleasePhoneReviewAvailable
            : migrateLegacyFirstReleaseEvent;
        firstReleasePhoneReviewUnread = data.version >= 23
            ? data.firstReleasePhoneReviewUnread
            : migrateLegacyFirstReleaseEvent;
        firstReleasePhoneReviewChoice = firstReleasePhoneReviewAvailable
            ? Mathf.Clamp(data.firstReleasePhoneReviewChoice, -1, 2) : -1;
        firstReleasePhoneReviewOpeningRevealCount = Mathf.Max(0,
            data.firstReleasePhoneReviewOpeningRevealCount);
        firstReleasePhoneReviewResponseRevealCount = Mathf.Max(0,
            data.firstReleasePhoneReviewResponseRevealCount);
        if (FirstReleasePhoneReviewExists())
        {
            firstReleasePhoneReviewOpeningRevealCount = Mathf.Min(
                firstReleasePhoneReviewOpeningRevealCount,
                FirstReleasePhoneReviewOpening().Count);
            if (firstReleasePhoneReviewChoice >= 0)
            {
                firstReleasePhoneReviewOpeningRevealCount =
                    FirstReleasePhoneReviewOpening().Count;
                firstReleasePhoneReviewResponseRevealCount = Mathf.Min(
                    firstReleasePhoneReviewResponseRevealCount,
                    FirstReleasePhoneReviewResponse().Count);
            }
            else
                firstReleasePhoneReviewResponseRevealCount = 0;
        }
        else
        {
            firstReleasePhoneReviewOpeningRevealCount = 0;
            firstReleasePhoneReviewResponseRevealCount = 0;
        }
        firstReleasePhoneRewardClaimed = data.version >= 23 &&
                                         data.firstReleasePhoneRewardClaimed;
        firstReleasePhoneReviewNextRevealAt = Time.unscaledTime + .34f;
        dreamReviewAvailable = data.dreamReviewAvailable;
        dreamReviewUnread = data.dreamReviewUnread;
        dreamTrapRequirementMet = data.dreamTrapRequirementMet;
        dreamTrapStyleScore = data.version >= 51
            ? Mathf.Clamp(data.dreamTrapStyleScore, -1f, 100f) : -1f;
        dreamReviewRevealCount = dreamReviewAvailable
            ? Mathf.Clamp(data.dreamReviewRevealCount, 0,
                DreamReviewLines().Count)
            : 0;
        dreamRewardClaimed = data.dreamRewardClaimed;
        dreamRewardPaid = Mathf.Clamp(data.dreamRewardPaid, 0,
            DreamStyleReward);
        dreamReviewNextRevealAt = Time.unscaledTime + .34f;
        // A completed opening contract with a still-locked sampler is an
        // interrupted discovery sequence. This also repairs saves produced
        // while the unlock moved from the phone card to the release result.
        firstReleaseKitEventPending = completedTasks != null &&
                                      completedTasks.Length > 0 &&
                                      completedTasks[0] &&
                                      !sampleSoundMachineUnlocked;
        firstReleaseKitEventActive = false;
        djMikeContactUnlocked = data.djMikeContactUnlocked ||
                                completedTasks[0] &&
                                (!FirstReleasePhoneReviewExists() ||
                                 firstReleasePhoneRewardClaimed);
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
        // v23 and earlier had no separate Street Story contract payment.
        // Completed old reviews receive it once when reopened.
        djMikeBeatReviewRewardClaimed = data.version >= 24 &&
                                        data.djMikeBeatReviewRewardClaimed;
        djMikeBeatReviewRewardPaid = data.version >= 25
            ? Mathf.Max(0, data.djMikeBeatReviewRewardPaid)
            : djMikeBeatReviewRewardClaimed
                ? ((DjBeatReviewTier)Mathf.Clamp(
                    data.djMikeBeatReviewTier, 0, 3) == DjBeatReviewTier.Good
                    ? 400 : 200)
                : 0;
        djMikeUsedPersonalSample = data.djMikeUsedPersonalSample;
        djMikePersonalSampleStrong = data.djMikePersonalSampleStrong;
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
        var savedDjMikeDialogueStep = Mathf.Max(0,
            data.djMikeDialogueStep);
        djMikeDialogueStep = Mathf.Clamp(savedDjMikeDialogueStep, 0, 3);
        CopySaveArray(data.djMikeDialogueChoices, djMikeDialogueChoices);
        var completedDuringShortDjMikeDialogue =
            data.version >= 45 && data.version < 52 &&
            savedDjMikeDialogueStep >= 2 &&
            (completedTasks.Length > 1 && completedTasks[1] ||
             djMikeBeatReviewTier >= 0);
        if (completedDuringShortDjMikeDialogue)
        {
            // v45-v51 only had two choices. If Street Story was already
            // completed, preserve a complete contact history by supplying the
            // restored final choice instead of leaving it permanently hidden
            // behind the review conversation.
            djMikeDialogueStep = 3;
            for (var index = 0; index < djMikeDialogueChoices.Length; index++)
                if (djMikeDialogueChoices[index] < 0)
                    djMikeDialogueChoices[index] = 0;
            djMikeResponseRevealCount = DjMikeResponseLines(2,
                djMikeDialogueChoices[2]).Count;
        }
        else if (data.version < 2 && completedTasks[0] &&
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
        else if (djMikeDialogueStep > 0)
        {
            var activeChoiceIndex = djMikeDialogueStep - 1;
            if (djMikeDialogueChoices[activeChoiceIndex] < 0)
                djMikeDialogueChoices[activeChoiceIndex] = 0;
            djMikeResponseRevealCount = Mathf.Clamp(
                djMikeResponseRevealCount, 0,
                DjMikeResponseLines(activeChoiceIndex,
                    djMikeDialogueChoices[activeChoiceIndex]).Count);
        }
        dreamDialogueStep = Mathf.Max(0, data.dreamDialogueStep);
        CopySaveArray(data.dreamDialogueChoices, dreamDialogueChoices);
        dreamDialogueRevealCount = Mathf.Max(0,
            data.dreamDialogueRevealCount);
        dreamAmbitionChoice = (DreamAmbitionChoice)Mathf.Clamp(
            data.dreamAmbitionChoice, 0, 3);
        stillAliveDialogueStep = Mathf.Clamp(data.stillAliveDialogueStep, 0, 3);
        stillAliveDialogueRevealCount = Mathf.Max(0,
            data.stillAliveDialogueRevealCount);
        stillAliveDialogueNextRevealAt = Time.unscaledTime + .45f;
        heartbreakDialogueStep = Mathf.Clamp(data.heartbreakDialogueStep, 0, 4);
        CopySaveArray(data.heartbreakDialogueChoices,
            heartbreakDialogueChoices);
        heartbreakDialogueRevealCount = Mathf.Max(0,
            data.heartbreakDialogueRevealCount);
        // v29 adds the fourth HEARTBREAK reply about vocal texture. Let an
        // unfinished legacy request continue into that new exchange, but do
        // not reopen it after the song was already delivered.
        if (data.version < 29 && heartbreakDialogueStep >= 3 &&
            completedTasks != null && completedTasks.Length > 3 &&
            completedTasks[3])
        {
            heartbreakDialogueChoices[3] = 0;
            heartbreakDialogueStep = 4;
            heartbreakDialogueRevealCount =
                HeartbreakResponseLines(3, 0).Count;
        }
        RepairAcceptedHeartbreakDialogueCheckpoint();
        heartbreakReviewTier = data.version < 18
            ? -1 : Mathf.Clamp(data.heartbreakReviewTier, -1, 3);
        heartbreakReviewChoice = heartbreakReviewTier < 0
            ? -1 : Mathf.Clamp(data.heartbreakReviewChoice, -1, 2);
        heartbreakReviewOpeningRevealCount = Mathf.Max(0,
            data.heartbreakReviewOpeningRevealCount);
        heartbreakReviewResponseRevealCount = Mathf.Max(0,
            data.heartbreakReviewResponseRevealCount);
        if (heartbreakReviewTier >= 0)
        {
            var tier = CurrentHeartbreakReviewTier();
            heartbreakReviewOpeningRevealCount = Mathf.Min(
                heartbreakReviewOpeningRevealCount,
                HeartbreakReviewDialogue.Opening(tier).Length);
            if (heartbreakReviewChoice >= 0)
            {
                heartbreakReviewOpeningRevealCount =
                    HeartbreakReviewDialogue.Opening(tier).Length;
                heartbreakReviewResponseRevealCount = Mathf.Min(
                    heartbreakReviewResponseRevealCount,
                    HeartbreakReviewDialogue.Response(tier,
                        heartbreakReviewChoice).Length);
            }
            else
                heartbreakReviewResponseRevealCount = 0;
        }
        else
        {
            heartbreakReviewOpeningRevealCount = 0;
            heartbreakReviewResponseRevealCount = 0;
        }
        // v31 introduces the HEARTBREAK contract settlement. Earlier careers
        // receive the new reward once when they finish or reopen the review.
        heartbreakReviewRewardClaimed = data.version >= 31 &&
                                           data.heartbreakReviewRewardClaimed;
        heartbreakReviewRewardPaid = data.version >= 31
            ? Mathf.Clamp(data.heartbreakReviewRewardPaid, 0, 400)
            : 0;
        heartbreakSubmittedScore = data.version >= 51
            ? Mathf.Clamp(data.heartbreakSubmittedScore, -1, 100) : -1;
        heartbreakSubmittedRelevance = data.version >= 51
            ? Mathf.Clamp(data.heartbreakSubmittedRelevance, -1f, 100f) : -1f;
        heartbreakSubmittedDarkness = data.version >= 51
            ? Mathf.Clamp(data.heartbreakSubmittedDarkness, -1f, 100f) : -1f;
        heartbreakSubmittedEnergy = data.version >= 51
            ? Mathf.Clamp(data.heartbreakSubmittedEnergy, -1f, 100f) : -1f;
        heartbreakSubmittedChaos = data.version >= 51
            ? Mathf.Clamp(data.heartbreakSubmittedChaos, -1f, 100f) : -1f;
        heartbreakSubmittedWeirdness = data.version >= 51
            ? Mathf.Clamp(data.heartbreakSubmittedWeirdness, -1f, 100f) : -1f;
        heartbreakSubmittedHasMoodEvidence = data.version >= 51 &&
                                                data.heartbreakSubmittedHasMoodEvidence;
        heartbreakSubmittedVoiceFxApplied = data.version >= 51 &&
                                               data.heartbreakSubmittedVoiceFxApplied;
        heartbreakSubmittedVoiceTexture = data.version >= 51
            ? Mathf.Clamp(data.heartbreakSubmittedVoiceTexture, -1f, 100f) : -1f;
        heartbreakSubmittedVoiceClarity = data.version >= 51
            ? Mathf.Clamp(data.heartbreakSubmittedVoiceClarity, -1f, 1f) : -1f;
        heartbreakReviewNextRevealAt = Time.unscaledTime + .34f;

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
        // Track 05 used to reopen a dedicated Beat draft. Current saves and
        // migrated saves always return to the normal, unrestricted studio.
        track05BeatActive = false;
        track05DemoSubmitted = data.track05DemoSubmitted;
        track05First808Placed = data.track05First808Placed;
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
        feyaStudioFirstVisitComplete = data.feyaStudioFirstVisitComplete;
        feyaStudioVisitPreviousDefinitionIndex = Mathf.Clamp(
            data.feyaStudioVisitPreviousDefinitionIndex, -1,
            FeyaStudioVisitDialogue.All.Length - 1);
        // FEYA's chapter-two staging is authored, not player-customizable.
        // Ignore legacy dragged coordinates while keeping the serialized fields
        // above for backwards-compatible save loading.
        feyaStudioVisitPositionCustomized = false;
        feyaStudioVisitPosition = FeyaStudioDefaultPosition;
        feyaStudioVisitPresent = false;
        feyaStudioVisitDialogueActive = false;
        feyaStudioVisitConversationComplete = false;
        feyaStudioVisitDefinitionIndex = -1;
        feyaStudioVisitWasInChapterTwoStudio = false;
        dissStoryComplete = data.dissStoryComplete;
        dissRewardClaimed = data.dissRewardClaimed && dissStoryComplete;
        windowBroken = data.version >= 55 && data.windowBroken;
        threatRockEventPlayed = data.version >= 56 &&
                                data.threatRockEventPlayed;
        threatRockEventPending = data.version >= 57 &&
                                 data.threatRockEventPending &&
                                 !threatRockEventPlayed;
        threatRockCanInteract = threatRockEventPlayed;
        dissContactNew = data.dissContactNew ||
                         completedTasks.Length > 2 && completedTasks[2] &&
                         !dissStoryComplete;
        listenerContactNew = data.listenerContactNew;
        if (ChapterOneStoryPolicy.ShouldRepairDissFromOddOneSettlement(
                data.version, data.oddOneLastResultRound,
                dissStoryComplete))
            CompleteDissStoryIfNeeded();
        RepairOddOneProgressFromLegacyDirectDiss(data.version);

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
        sfxSamplerUnlocked = data.version >= 26
            ? data.sfxSamplerUnlocked
            : producerCollabActive || producerCollabReleased ||
              producerContactAccepted || producerFeatStoryComplete ||
              data.producerFeatDialogueStep >= 2;
        if (track05MissionAccepted && !track05DemoSubmitted)
            sfxSamplerUnlocked = true;
        // Sampler placement is fixed. Ignore legacy draggable-device
        // coordinates so old saves also return it to the intended desk spot.
        ResetSfxSamplerStudioDevicePosition();
        producerCollabUsedSfx = data.version >= 26 &&
                                data.producerCollabUsedSfx;
        producerFeatArchiveScore = Mathf.Clamp(
            data.producerFeatArchiveScore, 0, 100);
        producerFeatArchiveInternetTraffic = Mathf.Max(0,
            data.producerFeatArchiveInternetTraffic);
        producerFeatArchiveSongTitle = data.producerFeatArchiveSongTitle ?? "";
        producerFeatArchiveVocalOffset =
            data.producerFeatArchiveVocalOffset;
        producerFeatDialogueStep = Mathf.Max(0,
            data.producerFeatDialogueStep);
        CopySaveArray(data.producerFeatDialogueChoices,
            producerFeatDialogueChoices);
        producerFeatOpeningRevealCount = data.version < 19
            ? producerFeatDialogueStep > 0 ? 2 : 0
            : Mathf.Clamp(data.producerFeatOpeningRevealCount, 0, 2);
        producerFeatResponseRevealCount = data.version < 19
            ? 0 : Mathf.Max(0, data.producerFeatResponseRevealCount);
        producerFeatNextRevealAt = Time.unscaledTime + .34f;

        var pendingProducerFeat = careerEventPending &&
            careerEventIndex == ProducerInviteEventIndex &&
            !producerFeatStoryComplete;
        var producerInviteSeenWasLost = pendingProducerFeat &&
            careerEventSeen != null &&
            careerEventSeen.Length > ProducerInviteEventIndex &&
            !careerEventSeen[ProducerInviteEventIndex];
        if (producerInviteSeenWasLost)
        {
            // A pending FEAT offer is authoritative proof that @808ARCHIVE was
            // unlocked. Older hot-reload saves could retain the notification
            // while losing this array bit, causing contact routing to reject
            // the very conversation the popup announced.
            careerEventSeen[ProducerInviteEventIndex] = true;
            producerContactUnread = true;
            taskUnread = true;
            contactsUnread = true;
            phoneNotificationWasPending = false;
        }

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

        // Reconcile also runs before every autosave, so these durable repairs
        // recover the live Editor session even when Unity does not invoke the
        // post-domain-reload coroutine for that particular compilation.
        RepairVoiceChangerOwnershipFromDurableEvidence();
        RepairAcceptedHeartbreakDialogueCheckpoint();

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
            (sampleSoundMachineUnlocked || djMikeDialogueStep > 0 ||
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
        return EnglishReleaseReviewPolicy.GradeForRating(score);
    }

    private static void PreserveArchiveMetadata(CareerSaveData current,
        CareerSaveData existing)
    {
        if (current == null || existing == null)
            return;

        // Store purchases are permanent. A domain reload can briefly rebuild
        // the readonly runtime array with all false values before the live
        // snapshot is applied. Never let that transient array overwrite a
        // purchase already present in the on-disk career.
        PreservePurchasedStoreItems(current.storePurchased,
            existing.storePurchased);

        if (current.completedTasks == null ||
            existing.completedTasks == null)
            return;

        if (current.styleArchiveUnlocked != null &&
            existing.styleArchiveUnlocked != null)
        {
            var styleCount = Math.Min(current.styleArchiveUnlocked.Length,
                existing.styleArchiveUnlocked.Length);
            for (var style = 0; style < styleCount; style++)
                current.styleArchiveUnlocked[style] |=
                    existing.styleArchiveUnlocked[style];
        }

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
            PreserveTextValue(current.completedTaskSongTitles,
                existing.completedTaskSongTitles, task);
        }

        if (existing.producerFeatStoryComplete)
            current.producerFeatStoryComplete = true;
        if (!current.livehouseInviteUnlocked &&
            existing.livehouseInviteUnlocked)
        {
            current.livehouseInviteUnlocked = true;
            current.livehouseInviteUnread = existing.livehouseInviteUnread;
        }
        if (existing.livehouseFirstExitDialogueSeen)
        {
            current.livehouseFirstExitDialogueSeen = true;
            current.livehouseFirstExitDialoguePending = false;
        }
        else if (!current.livehouseFirstExitDialogueSeen &&
                 existing.livehouseFirstExitDialoguePending)
            current.livehouseFirstExitDialoguePending = true;
        if (existing.sfxSamplerUnlocked)
            current.sfxSamplerUnlocked = true;
        if (existing.producerCollabUsedSfx)
            current.producerCollabUsedSfx = true;
        var preservedSfx = new System.Collections.Generic.HashSet<string>(
            current.unlockedAlteredExclusiveSfxIds ?? new string[0],
            StringComparer.Ordinal);
        if (existing.unlockedAlteredExclusiveSfxIds != null)
            foreach (var id in existing.unlockedAlteredExclusiveSfxIds)
                if (!string.IsNullOrWhiteSpace(id)) preservedSfx.Add(id);
        current.unlockedAlteredExclusiveSfxIds =
            new System.Collections.Generic.List<string>(preservedSfx).ToArray();
        current.producerFeatArchiveScore = Math.Max(
            current.producerFeatArchiveScore,
            existing.producerFeatArchiveScore);
        current.producerFeatArchiveInternetTraffic = Math.Max(
            current.producerFeatArchiveInternetTraffic,
            existing.producerFeatArchiveInternetTraffic);
        if (string.IsNullOrWhiteSpace(current.producerFeatArchiveSongTitle) &&
            !string.IsNullOrWhiteSpace(existing.producerFeatArchiveSongTitle))
            current.producerFeatArchiveSongTitle =
                existing.producerFeatArchiveSongTitle;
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

    private static void PreservePurchasedStoreItems(bool[] current,
        bool[] existing)
    {
        if (current == null || existing == null) return;
        var count = Math.Min(current.Length, existing.Length);
        for (var index = 0; index < count; index++)
        {
            // This retired duplicate is deliberately migrated into its
            // canonical catalog slot and must be allowed to stay cleared.
            if (index == DuplicateCrateDrop09StoreIndex) continue;
            current[index] |= existing[index];
        }
    }

    private void RepairVoiceChangerOwnershipFromDurableEvidence()
    {
        if (StoreVoiceChangerIndex < 0 ||
            StoreVoiceChangerIndex >= storePurchased.Length ||
            storePurchased[StoreVoiceChangerIndex])
            return;

        // This preference can only be marked from the Mixer guide, whose
        // visibility requires VoiceChangerUnlocked(). New Game clears it.
        // It is therefore durable proof of a purchase when an Editor hot
        // reload has already overwritten the career's purchase array.
        if (DemoPreferences.LoadHeartbreakVoiceFxMixerGuideDismissed())
            storePurchased[StoreVoiceChangerIndex] = true;
    }

    private void RepairAcceptedHeartbreakDialogueCheckpoint()
    {
        if (!studioTaskAccepted || briefIndex != 3 || producerCollabActive ||
            !dissStoryComplete || completedTasks == null ||
            completedTasks.Length <= 3 || completedTasks[3] ||
            HeartbreakIntroComplete())
            return;

        // The task cannot be accepted through normal play until all four
        // listener replies are complete. If a hot reload kept the accepted
        // mission but reset the transcript, rebuild the least-opinionated
        // valid choices so HEARTBREAK remains playable.
        heartbreakDialogueStep = 4;
        for (var step = 0; step < heartbreakDialogueChoices.Length; step++)
            if (heartbreakDialogueChoices[step] < 0 ||
                heartbreakDialogueChoices[step] > 2)
                heartbreakDialogueChoices[step] = 0;
        heartbreakDialogueRevealCount = HeartbreakResponseLines(3,
            heartbreakDialogueChoices[3]).Count;
        heartbreakDialogueNextRevealAt = Time.unscaledTime;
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
