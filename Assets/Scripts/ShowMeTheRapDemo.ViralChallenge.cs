using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private enum ViralChallengePhase
    {
        Setup,
        Live,
        Results
    }

    private enum ViralActionResult
    {
        Cool,
        Meme,
        Flop
    }

    [Serializable]
    private sealed class ViralChallengeRecord
    {
        public int songId = -1;
        public string influencerId = "@WAVY_J";
        public int[] selectedActions = { -1, -1, -1 };
        public string challengeType = "";
        public int peakViewers;
        public int viralGain;
        public int fansGain;
        public int streetCredGain;
        public string comboId = "";

        public ViralChallengeRecord Clone()
        {
            return new ViralChallengeRecord
            {
                songId = songId,
                influencerId = influencerId,
                selectedActions = selectedActions == null
                    ? new[] { -1, -1, -1 }
                    : (int[])selectedActions.Clone(),
                challengeType = challengeType ?? "",
                peakViewers = peakViewers,
                viralGain = viralGain,
                fansGain = fansGain,
                streetCredGain = streetCredGain,
                comboId = comboId ?? ""
            };
        }
    }

    private sealed class ViralActionDefinition
    {
        public readonly string id;
        public readonly string zh;
        public readonly string en;
        public readonly int category;
        public readonly int cool;
        public readonly int funny;
        public readonly int aggressive;
        public readonly int weird;
        public readonly int cute;

        public ViralActionDefinition(string id, string zh, string en,
            int category, int cool, int funny, int aggressive, int weird,
            int cute)
        {
            this.id = id;
            this.zh = zh;
            this.en = en;
            this.category = category;
            this.cool = cool;
            this.funny = funny;
            this.aggressive = aggressive;
            this.weird = weird;
            this.cute = cute;
        }
    }

    private sealed class ViralComboDefinition
    {
        public readonly string id;
        public readonly string zh;
        public readonly string en;
        public readonly string result;
        public readonly int[] actions;

        public ViralComboDefinition(string id, string zh, string en,
            string result, params int[] actions)
        {
            this.id = id;
            this.zh = zh;
            this.en = en;
            this.result = result;
            this.actions = actions;
        }
    }

    private struct ViralSongMood
    {
        public int cool;
        public int aggressive;
        public int weird;
        public int cute;
    }

    private struct ViralPrediction
    {
        public string type;
        public string comboId;
        public int viral;
        public int fans;
        public int street;
    }

    private sealed class ViralDanmaku
    {
        public string text;
        public float x;
        public float y;
        public float speed;
        public float bornAt;
        public Color color;
    }

    private static readonly ViralActionDefinition[] ViralActions =
    {
        new ViralActionDefinition("SUNGLASSES", "墨镜", "SUNGLASSES",
            1, 4, 0, 1, 0, 0),
        new ViralActionDefinition("FINGER_GUN", "比枪手势", "FINGER GUN",
            1, 2, 0, 4, 0, 0),
        new ViralActionDefinition("FALL", "摔倒", "FALL",
            2, 0, 4, 0, 2, 0),
        new ViralActionDefinition("FAKE_CRY", "假装哭", "FAKE CRY",
            2, 0, 4, 0, 1, 1),
        new ViralActionDefinition("FREESTYLE_POSE", "Freestyle Pose",
            "FREESTYLE POSE", 3, 3, 0, 3, 0, 0),
        new ViralActionDefinition("SLOW_TURN", "慢动作转身", "SLOW TURN",
            3, 2, 1, 0, 2, 0),
        new ViralActionDefinition("ZOMBIE_WALK", "僵尸走", "ZOMBIE WALK",
            4, 0, 2, 0, 4, 0),
        new ViralActionDefinition("CUTE_DANCE", "可爱舞", "CUTE DANCE",
            4, 0, 1, 0, 1, 4)
    };

    private static readonly ViralComboDefinition[] ViralCombos =
    {
        new ViralComboDefinition("DRAMA", "DRAMA COMBO", "DRAMA COMBO",
            "MEME", 2, 3, 5),
        new ViralComboDefinition("TOO_COOL", "TOO COOL COMBO",
            "TOO COOL COMBO", "COOL", 1, 0, 4),
        new ViralComboDefinition("WTF", "WTF COMBO", "WTF COMBO",
            "MEME", 6, 7, 2)
    };

    private static readonly string[] ViralCoolReactions =
    {
        "🔥🔥🔥", "HARD", "W", "BRO COOKING", "THIS GOES HARD",
        "OKAYYYYY", "CLEAN", "RUN THAT BACK"
    };

    private static readonly string[] ViralMemeReactions =
    {
        "????????", "💀💀💀", "BRO WHAT", "LMAOOOO", "CLIP THAT",
        "AIN'T NO WAY 😭", "WHAT AM I WATCHING", "NEW MEME JUST DROPPED"
    };

    private static readonly string[] ViralBadReactions =
    {
        "...", "bro?", "next", "L", "this ain't it", "💀 bro tried",
        "awkward", "WHO ASKED"
    };

    private bool viralChallengeOpen;
    private ViralChallengePhase viralChallengePhase;
    private const int ViralProducerFeatSongId = 100;
    private const float ViralRhythmResolveHoldSeconds = .72f;
    private int viralSelectedSong = -1;
    private readonly int[] viralSelectedActions = { -1, -1, -1 };
    private readonly int[] viralTimingGrades = { -1, -1, -1 };
    private int viralActionCategory;
    private int viralLiveActionIndex = -1;
    private float viralLiveNextActionAt;
    private float viralActionStartedAt;
    private float viralLiveStartedAt;
    private int viralViewers;
    private int viralTargetViewers;
    private int viralPeakViewers;
    private float viralHype;
    private float viralTargetHype;
    private ViralActionResult viralCurrentActionResult;
    private string viralCurrentCombo = "";
    private float viralMomentUntil;
    private float viralRhythmCycleStartedAt;
    private float viralRhythmOneWaySeconds = 1.05f;
    private float viralRhythmJudgementUntil;
    private string viralRhythmJudgement = "";
    private readonly List<ViralDanmaku> viralDanmaku =
        new List<ViralDanmaku>();
    private ViralChallengeRecord viralChallengeRecord =
        new ViralChallengeRecord();
    private AudioClip viralPreviousBeatClip;
    private AudioClip viralPreviousVocalClip;
    private bool viralPreviousBeatLoop;
    private bool viralPreviousVocalLoop;
    private float viralPreviousBeatVolume;
    private float viralPreviousVocalVolume;
    private Texture2D viralRoundedOuterMaskTexture;
    private Texture2D viralRoundedInnerMaskTexture;
    private Texture2D viralCircleMaskTexture;
    private Texture2D viralPlayButtonTexture;
    private Texture2D viralStopButtonTexture;
    private GUIStyle viralRoundedOuterStyle;
    private GUIStyle viralRoundedInnerStyle;

    private void OpenViralChallenge()
    {
        StopArchivedTaskPlayback();
        viralChallengeOpen = true;
        viralChallengePhase = ViralChallengePhase.Setup;
        viralSelectedSong = LatestReleasedViralSong();
        for (var slot = 0; slot < viralSelectedActions.Length; slot++)
            viralSelectedActions[slot] = -1;
        viralActionCategory = 0;
        viralDanmaku.Clear();
        phoneOpen = false;
        settingsOpen = false;
        cityMapOpen = false;
        internetChallengeContactUnread = false;
        taskUnread = listenerContactNew || dissContactNew ||
                     producerContactUnread || anonymousContactUnread ||
                     freestyleContactUnread;
        contactsUnread = taskUnread;
        status = SettingsText("正在设计 Viral Challenge",
            "DESIGNING A VIRAL CHALLENGE");
        SaveCareerProgress();
    }

    private void ExitViralChallenge()
    {
        if (archivedTaskPlaybackTask >= 0) StopArchivedTaskPlayback();
        else if (viralChallengePhase == ViralChallengePhase.Live)
            StopViralChallengeAudio();
        viralChallengeOpen = false;
        viralDanmaku.Clear();
        status = viralChallengePhase == ViralChallengePhase.Results
            ? SettingsText("Challenge 已发布 · 传播记录已保存",
                "CHALLENGE PUBLISHED · TREND RECORD SAVED")
            : SettingsText("已返回互联网录音室",
                "RETURNED TO THE INTERNET STUDIO");
        SaveCareerProgress();
    }

    private int LatestReleasedViralSong()
    {
        for (var task = Mathf.Min(completedTasks.Length, briefs.Length) - 1;
             task >= 0; task--)
        {
            if (!completedTasks[task]) continue;
            if (task <= 1 && producerFeatStoryComplete)
                return ViralProducerFeatSongId;
            return task;
        }
        if (producerFeatStoryComplete) return ViralProducerFeatSongId;
        return -1;
    }

    private void SelectViralAction(int action)
    {
        for (var slot = 0; slot < viralSelectedActions.Length; slot++)
        {
            if (viralSelectedActions[slot] != action) continue;
            for (var shift = slot; shift < viralSelectedActions.Length - 1;
                 shift++)
                viralSelectedActions[shift] = viralSelectedActions[shift + 1];
            viralSelectedActions[viralSelectedActions.Length - 1] = -1;
            RefreshViralSongPreviewReactions();
            return;
        }

        for (var slot = 0; slot < viralSelectedActions.Length; slot++)
        {
            if (viralSelectedActions[slot] >= 0) continue;
            viralSelectedActions[slot] = action;
            RefreshViralSongPreviewReactions();
            return;
        }
        viralSelectedActions[2] = action;
        RefreshViralSongPreviewReactions();
    }

    private void SelectViralSongAndPreview(int task)
    {
        if (task < 0 || task >= completedTasks.Length ||
            !completedTasks[task])
            return;
        viralSelectedSong = task;
        if (archivedTaskPlaybackTask != task)
            ToggleArchivedTaskPlayback(task);
        if (archivedTaskPlaybackTask == task)
        {
            beatSource.loop = true;
            vocalSource.loop = true;
            archivedTaskPlaybackEndsAt = float.PositiveInfinity;
            status = SettingsText($"正在循环播放《{BriefTitleAt(task)}》",
                $"LOOPING {BriefTitleAt(task)}");
        }
        RefreshViralSongPreviewReactions();
    }

    private void RefreshViralSongPreviewReactions()
    {
        if (viralChallengePhase != ViralChallengePhase.Setup) return;
        viralDanmaku.Clear();
        var prediction = PredictViralChallenge();
        var result = prediction.type == "MEME" ? ViralActionResult.Meme :
            prediction.type == "COOL" ? ViralActionResult.Cool :
            ViralPreviewReactionForSong(viralSelectedSong);
        SpawnViralDanmaku(result, 7, false);
    }

    private ViralActionResult ViralPreviewReactionForSong(int task)
    {
        var hasCoolMatch = false;
        for (var slot = 0; slot < viralSelectedActions.Length; slot++)
        {
            if (viralSelectedActions[slot] < 0) continue;
            var result = EvaluateViralAction(task, viralSelectedActions[slot],
                slot > 0 ? viralSelectedActions[slot - 1] : -1);
            if (result == ViralActionResult.Meme)
                return ViralActionResult.Meme;
            if (result == ViralActionResult.Cool) hasCoolMatch = true;
        }
        if (hasCoolMatch) return ViralActionResult.Cool;
        var mood = ViralSongMoodAt(task);
        if (mood.weird + mood.cute >= 4) return ViralActionResult.Meme;
        if (mood.cool + mood.aggressive >= 6)
            return ViralActionResult.Cool;
        return ViralActionResult.Flop;
    }

    private bool ViralChallengeReady()
    {
        return viralSelectedSong >= 0 && viralSelectedActions[0] >= 0 &&
               viralSelectedActions[1] >= 0 && viralSelectedActions[2] >= 0;
    }

    private void BeginViralChallengeLive()
    {
        if (!ViralChallengeReady()) return;
        StopArchivedTaskPlayback();
        viralChallengePhase = ViralChallengePhase.Live;
        viralLiveActionIndex = 0;
        viralLiveStartedAt = Time.unscaledTime;
        viralLiveNextActionAt = 0f;
        viralActionStartedAt = Time.unscaledTime;
        viralRhythmJudgementUntil = 0f;
        viralRhythmJudgement = "";
        for (var slot = 0; slot < viralTimingGrades.Length; slot++)
            viralTimingGrades[slot] = -1;
        viralViewers = Mathf.Max(480, 620 + fans * 7 + internetTraffic / 26);
        viralTargetViewers = viralViewers;
        viralPeakViewers = viralViewers;
        viralHype = 36f;
        viralTargetHype = 36f;
        viralCurrentCombo = "";
        viralMomentUntil = 0f;
        viralDanmaku.Clear();
        StartViralChallengeAudio();
        viralRhythmOneWaySeconds = ViralRhythmDurationFromSong();
        viralRhythmCycleStartedAt = Time.unscaledTime;
    }

    private void StartViralChallengeAudio()
    {
        if (beatSource == null || vocalSource == null) return;
        viralPreviousBeatClip = beatSource.clip;
        viralPreviousVocalClip = vocalSource.clip;
        viralPreviousBeatLoop = beatSource.loop;
        viralPreviousVocalLoop = vocalSource.loop;
        viralPreviousBeatVolume = beatSource.volume;
        viralPreviousVocalVolume = vocalSource.volume;
        beatSource.Stop();
        vocalSource.Stop();
        var task = Mathf.Clamp(viralSelectedSong, 0,
            completedTaskBeatClips.Length - 1);
        beatSource.clip = completedTaskBeatClips[task];
        vocalSource.clip = completedTaskVocalClips[task];
        beatSource.loop = true;
        vocalSource.loop = true;
        beatSource.volume = .84f;
        vocalSource.volume = .92f;
        if (beatSource.clip != null) beatSource.Play();
        if (vocalSource.clip != null) vocalSource.Play();
    }

    private void StopViralChallengeAudio()
    {
        if (beatSource == null || vocalSource == null) return;
        beatSource.Stop();
        vocalSource.Stop();
        beatSource.clip = viralPreviousBeatClip;
        vocalSource.clip = viralPreviousVocalClip;
        beatSource.loop = viralPreviousBeatLoop;
        vocalSource.loop = viralPreviousVocalLoop;
        beatSource.volume = viralPreviousBeatVolume;
        vocalSource.volume = viralPreviousVocalVolume;
    }

    private void UpdateViralChallenge()
    {
        if (!viralChallengeOpen) return;

        for (var i = viralDanmaku.Count - 1; i >= 0; i--)
        {
            var item = viralDanmaku[i];
            item.x -= item.speed * Time.unscaledDeltaTime;
            if (item.x < 300f || Time.unscaledTime - item.bornAt > 6f)
                viralDanmaku.RemoveAt(i);
        }

        if (viralChallengePhase != ViralChallengePhase.Live) return;

        viralViewers = (int)Mathf.MoveTowards(viralViewers,
            viralTargetViewers, Time.unscaledDeltaTime *
            Mathf.Max(90f, Mathf.Abs(viralTargetViewers - viralViewers) * .82f));
        viralHype = Mathf.MoveTowards(viralHype, viralTargetHype,
            Time.unscaledDeltaTime * 14f);
        viralPeakViewers = Mathf.Max(viralPeakViewers, viralViewers);

        if (Input.GetKeyDown(KeyCode.Alpha1) ||
            Input.GetKeyDown(KeyCode.Keypad1))
            TryHitViralRhythmAction(0);
        if (Input.GetKeyDown(KeyCode.Alpha2) ||
            Input.GetKeyDown(KeyCode.Keypad2))
            TryHitViralRhythmAction(1);
        if (Input.GetKeyDown(KeyCode.Alpha3) ||
            Input.GetKeyDown(KeyCode.Keypad3))
            TryHitViralRhythmAction(2);

        if (viralLiveActionIndex < 0 ||
            viralLiveActionIndex >= viralSelectedActions.Length)
            return;
        if (viralTimingGrades[viralLiveActionIndex] >= 0)
        {
            if (Time.unscaledTime >= viralLiveNextActionAt)
                AdvanceViralRhythmAction();
            return;
        }
        if (Time.unscaledTime >= viralRhythmCycleStartedAt +
            viralRhythmOneWaySeconds * 2f)
            ResolveViralRhythmAction(viralLiveActionIndex, 0);
    }

    private void TryHitViralRhythmAction(int slot)
    {
        if (viralChallengePhase != ViralChallengePhase.Live ||
            slot != viralLiveActionIndex || slot < 0 ||
            slot >= viralTimingGrades.Length || viralTimingGrades[slot] >= 0 ||
            Time.unscaledTime < viralRhythmCycleStartedAt)
            return;
        var distance = Mathf.Abs(ViralRhythmCursorPosition() - .5f);
        var grade = distance <= .055f ? 3 : distance <= .12f ? 2 :
            distance <= .22f ? 1 : 0;
        ResolveViralRhythmAction(slot, grade);
    }

    private void ResolveViralRhythmAction(int slot, int grade)
    {
        if (slot < 0 || slot >= viralTimingGrades.Length ||
            viralTimingGrades[slot] >= 0)
            return;
        viralTimingGrades[slot] = Mathf.Clamp(grade, 0, 3);
        viralRhythmJudgement = grade >= 3 ? "PERFECT" :
            grade == 2 ? "GREAT" : grade == 1 ? "GOOD" : "MISS";
        viralRhythmJudgementUntil = Time.unscaledTime +
            ViralRhythmResolveHoldSeconds;
        viralActionStartedAt = Time.unscaledTime;
        EvaluateViralLiveAction(slot, grade);
        viralLiveNextActionAt = Time.unscaledTime +
            ViralRhythmResolveHoldSeconds;
    }

    private void AdvanceViralRhythmAction()
    {
        viralLiveActionIndex++;
        if (viralLiveActionIndex >= viralSelectedActions.Length)
        {
            FinishViralChallenge();
            return;
        }
        viralRhythmCycleStartedAt = Time.unscaledTime + .22f;
        viralLiveNextActionAt = 0f;
    }

    private float ViralRhythmCursorPosition()
    {
        var elapsed = Mathf.Max(0f,
            Time.unscaledTime - viralRhythmCycleStartedAt);
        return Mathf.PingPong(elapsed / viralRhythmOneWaySeconds, 1f);
    }

    private float ViralRhythmDurationFromSong()
    {
        // Archived generated beats contain four four-beat bars. Dividing the
        // loop by eight makes one sweep last two beats, so the centre target
        // lands on a real beat while still giving the player two chances.
        if (beatSource != null && beatSource.clip != null &&
            beatSource.clip.length > .1f)
            return Mathf.Clamp(beatSource.clip.length / 8f, .72f, 1.55f);
        return 1.05f;
    }

    private bool ViralRhythmAllActionsHit()
    {
        for (var slot = 0; slot < viralTimingGrades.Length; slot++)
            if (viralTimingGrades[slot] <= 0) return false;
        return true;
    }

    private void EvaluateViralLiveAction(int slot, int timingGrade)
    {
        var actionId = viralSelectedActions[slot];
        var actionResult = EvaluateViralAction(viralSelectedSong,
            actionId, slot > 0 ? viralSelectedActions[slot - 1] : -1);
        viralCurrentActionResult = timingGrade <= 0
            ? ViralActionResult.Flop : actionResult;
        var songHeat = ChallengeSongPopularity(viralSelectedSong);
        var reactionCount = 3;
        var timingScale = timingGrade >= 3 ? 1.65f :
            timingGrade == 2 ? 1.32f : timingGrade == 1 ? 1f : 0f;
        switch (viralCurrentActionResult)
        {
            case ViralActionResult.Cool:
                viralTargetViewers += Mathf.RoundToInt((420 + songHeat / 24f +
                    slot * 170) * timingScale);
                viralTargetHype = Mathf.Clamp(viralTargetHype +
                    15f * timingScale, 0f, 100f);
                reactionCount = timingGrade >= 3 ? 10 : 6;
                break;
            case ViralActionResult.Meme:
                viralTargetViewers += Mathf.RoundToInt((1100 + songHeat / 12f +
                    slot * 520) * timingScale);
                viralTargetHype = Mathf.Clamp(viralTargetHype +
                    23f * timingScale, 0f, 100f);
                reactionCount = timingGrade >= 3 ? 14 : 9;
                break;
            default:
                viralTargetViewers = Mathf.Max(120,
                    viralTargetViewers - (timingGrade <= 0 ? 520 : 160) -
                    slot * 90);
                viralTargetHype = Mathf.Clamp(viralTargetHype -
                    (timingGrade <= 0 ? 20f : 11f), 0f, 100f);
                reactionCount = 3;
                break;
        }

        if (slot == 2 && ViralRhythmAllActionsHit())
        {
            var combo = ActiveViralCombo();
            if (combo != null)
            {
                viralCurrentCombo = combo.id;
                viralMomentUntil = Time.unscaledTime + 2.35f;
                viralTargetViewers += combo.result == "MEME" ? 5200 : 3100;
                viralTargetHype = Mathf.Clamp(viralTargetHype + 24f, 0f, 100f);
                reactionCount += 12;
            }
        }
        SpawnViralDanmaku(viralCurrentActionResult, reactionCount,
            !string.IsNullOrEmpty(viralCurrentCombo));
    }

    private void SpawnViralDanmaku(ViralActionResult result, int count,
        bool viralMoment)
    {
        var pool = result == ViralActionResult.Cool
            ? ViralCoolReactions
            : result == ViralActionResult.Meme
                ? ViralMemeReactions
                : ViralBadReactions;
        for (var i = 0; i < count; i++)
        {
            var color = result == ViralActionResult.Cool
                ? (i % 3 == 0 ? acid : Color.white)
                : result == ViralActionResult.Meme
                    ? (i % 2 == 0 ? beatRose : beatLavender)
                    : new Color(.64f, .62f, .68f);
            viralDanmaku.Add(new ViralDanmaku
            {
                text = pool[UnityEngine.Random.Range(0, pool.Length)],
                // The comments enter from the right edge of the center stage,
                // then travel beside the performers without leaving this page.
                x = 824f + i * UnityEngine.Random.Range(18f, 48f),
                y = UnityEngine.Random.Range(168f, 344f),
                speed = UnityEngine.Random.Range(
                    viralMoment ? 170f : 105f,
                    viralMoment ? 245f : 175f),
                bornAt = Time.unscaledTime + i * .03f,
                color = color
            });
        }
    }

    private void FinishViralChallenge()
    {
        var prediction = PredictViralChallenge();
        var type = prediction.type;
        var missedActions = 0;
        for (var slot = 0; slot < viralTimingGrades.Length; slot++)
            if (viralTimingGrades[slot] <= 0) missedActions++;
        if (missedActions >= 2) type = "FLOP";
        else if (missedActions == 1 && type == "MEME") type = "COOL";
        var baseViral = type == "MEME" ? 2400 : type == "COOL" ? 1250 : 110;
        var baseFans = type == "MEME" ? 420 : type == "COOL" ? 210 : 18;
        var streetGain = type == "MEME" ? -6 : type == "COOL" ? 7 : -3;
        var viralGain = Mathf.Max(20, baseViral + viralPeakViewers /
            (type == "MEME" ? 5 : type == "COOL" ? 9 : 34));
        var fansGain = Mathf.Max(4, baseFans + viralPeakViewers /
            (type == "MEME" ? 28 : type == "COOL" ? 45 : 160));

        internetTraffic += viralGain;
        fans += fansGain;
        streetReputation = Mathf.Max(0, streetReputation + streetGain);
        viralChallengeRecord = new ViralChallengeRecord
        {
            songId = viralSelectedSong,
            influencerId = "@WAVY_J",
            selectedActions = (int[])viralSelectedActions.Clone(),
            challengeType = type,
            peakViewers = viralPeakViewers,
            viralGain = viralGain,
            fansGain = fansGain,
            streetCredGain = streetGain,
            comboId = viralCurrentCombo ?? ""
        };
        viralChallengePhase = ViralChallengePhase.Results;
        StopViralChallengeAudio();
        SaveCareerProgress();
    }

    private ViralActionResult EvaluateViralAction(int song, int action,
        int previousAction)
    {
        if (action < 0 || action >= ViralActions.Length)
            return ViralActionResult.Flop;
        var mood = ViralSongMoodAt(song);
        var move = ViralActions[action];
        var coolScore = move.cool * (mood.cool + 2) +
                        move.aggressive * mood.aggressive +
                        move.weird * mood.weird + move.cute * mood.cute;
        var contrastScore = move.cute * mood.aggressive +
                            move.funny * mood.aggressive +
                            move.aggressive * mood.cute +
                            move.weird * mood.cool + move.funny * 2;
        if (previousAction >= 0 && previousAction < ViralActions.Length)
        {
            var previous = ViralActions[previousAction];
            if (previous.category != move.category) contrastScore += 2;
            if (previous.category == move.category && move.cool > 1)
                coolScore += 3;
        }
        if (contrastScore >= 17 && move.funny + move.weird + move.cute >= 3)
            return ViralActionResult.Meme;
        if (coolScore >= 17)
            return ViralActionResult.Cool;
        return ViralActionResult.Flop;
    }

    private ViralSongMood ViralSongMoodAt(int task)
    {
        switch (Mathf.Clamp(task, 0, 9))
        {
            case 0: return new ViralSongMood { cool = 3, aggressive = 5 };
            case 1: return new ViralSongMood { cool = 4, aggressive = 3,
                weird = 1 };
            case 2: return new ViralSongMood { cool = 3, aggressive = 2,
                weird = 3, cute = 1 };
            case 3: return new ViralSongMood { cool = 2, aggressive = 1,
                weird = 1, cute = 3 };
            case 4: return new ViralSongMood { cool = 5, aggressive = 2,
                weird = 2 };
            default: return new ViralSongMood { cool = 2, aggressive = 2,
                weird = 2, cute = 2 };
        }
    }

    private ViralComboDefinition ActiveViralCombo()
    {
        foreach (var combo in ViralCombos)
        {
            var match = true;
            for (var slot = 0; slot < viralSelectedActions.Length; slot++)
                if (viralSelectedActions[slot] != combo.actions[slot])
                    match = false;
            if (match) return combo;
        }
        return null;
    }

    private ViralPrediction PredictViralChallenge()
    {
        var cool = 0;
        var meme = 0;
        var flop = 0;
        for (var slot = 0; slot < viralSelectedActions.Length; slot++)
        {
            if (viralSelectedActions[slot] < 0) continue;
            var result = EvaluateViralAction(viralSelectedSong,
                viralSelectedActions[slot],
                slot > 0 ? viralSelectedActions[slot - 1] : -1);
            if (result == ViralActionResult.Cool) cool++;
            else if (result == ViralActionResult.Meme) meme++;
            else flop++;
        }

        var combo = ActiveViralCombo();
        var type = combo != null
            ? combo.result
            : meme >= 2 ? "MEME" : cool >= 2 ? "COOL" : "FLOP";
        return new ViralPrediction
        {
            type = type,
            comboId = combo == null ? "" : combo.id,
            viral = Mathf.Clamp(18 + meme * 23 + cool * 12 - flop * 8 +
                                (combo != null ? 18 : 0), 4, 96),
            fans = Mathf.Clamp(20 + meme * 15 + cool * 13 - flop * 6 +
                               (combo != null ? 10 : 0), 5, 90),
            street = Mathf.Clamp(45 + cool * 16 - meme * 10 - flop * 13 +
                                 (combo != null && combo.result == "COOL"
                                     ? 15 : 0), 5, 92)
        };
    }

    private int ChallengeSongPopularity(int task)
    {
        if (task < 0 || task >= completedTaskInternetTraffic.Length) return 0;
        return Mathf.Max(0, completedTaskInternetTraffic[task]);
    }

    private string ViralSongGenre(int task)
    {
        switch (task)
        {
            case 0: return "Dark Drill";
            case 1: return "Boom Bap";
            case 2: return "Hyperpop";
            case 3: return "Melodic Trap";
            case 4: return "Minimal Trap";
            default: return "Underground Rap";
        }
    }

    private string ViralSongMoodLabel(int task)
    {
        switch (task)
        {
            case 0: return SettingsText("黑暗 / 凶狠", "DARK / AGGRESSIVE");
            case 1: return SettingsText("街头 / 冷静", "STREET / COOL");
            case 2: return SettingsText("能量 / 怪诞", "ENERGETIC / WEIRD");
            case 3: return SettingsText("忧郁 / 柔软", "SAD / SOFT");
            case 4: return SettingsText("克制 / 冷酷", "MINIMAL / COLD");
            default: return SettingsText("地下 / 实验", "UNDERGROUND / EXPERIMENTAL");
        }
    }

    private static string ViralCompactNumber(int value)
    {
        if (value >= 1000000) return (value / 1000000f).ToString("0.0") + "M";
        if (value >= 1000) return (value / 1000f).ToString("0.0") + "K";
        return value.ToString("N0");
    }

    private void DrawViralChallenge()
    {
        DrawViralChallengeBackdrop();
        // The challenge is one continuous live-production desk. Publishing
        // changes the state of this page; it never navigates away from it.
        DrawViralChallengeSetup();
    }

    private void DrawViralChallengeBackdrop()
    {
        GUI.color = new Color(.015f, .012f, .025f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        var backdropTexture = viralChallengeRoomTexture != null
            ? viralChallengeRoomTexture
            : internetStudioTexture;
        if (backdropTexture != null)
        {
            GUI.color = new Color(.68f, .58f, .76f, .44f);
            GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f),
                backdropTexture, ScaleMode.ScaleAndCrop);
        }
        GUI.color = new Color(.006f, .004f, .013f, .72f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 760f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawViralChallengeHeader(bool showBack = true)
    {
        GUI.color = new Color(.025f, .021f, .040f, .96f);
        GUI.DrawTexture(new Rect(0f, 0f, 1180f, 72f), whiteTexture);
        GUI.color = beatLavender;
        GUI.DrawTexture(new Rect(0f, 70f, 1180f, 2f), whiteTexture);
        GUI.color = Color.white;

        if (showBack)
        {
            var back = new Rect(16f, 14f, 52f, 42f);
            DrawViralButton(back, "<", true, true);
            if (GUI.Button(back, GUIContent.none, GUIStyle.none))
                ExitViralChallenge();
        }
        var title = new GUIStyle(titleStyle)
        {
            fontSize = 25,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.Label(new Rect(82f, 9f, 330f, 34f),
            SettingsText("网红合作", "INFLUENCER CHALLENGE"), title);
        var tiny = new GUIStyle(phoneNavStyle)
        {
            fontSize = 10,
            alignment = TextAnchor.MiddleLeft
        };
        GUI.color = beatLavender;
        GUI.Label(new Rect(84f, 40f, 300f, 17f),
            "VIRAL CHALLENGE // @WAVY_J", tiny);
        GUI.color = Color.white;

        DrawViralHeaderStat(new Rect(760f, 10f, 122f, 50f),
            SettingsText("粉丝", "FANS"), ViralCompactNumber(fans), beatIce);
        DrawViralHeaderStat(new Rect(888f, 10f, 128f, 50f),
            SettingsText("街头声望", "STREET CRED"),
            streetReputation.ToString(), acid);
        DrawViralHeaderStat(new Rect(1022f, 10f, 142f, 50f),
            SettingsText("互联网流量", "VIRAL"),
            ViralCompactNumber(internetTraffic), beatRose);
    }

    private void DrawViralHeaderStat(Rect rect, string label, string value,
        Color color)
    {
        GUI.color = new Color(.045f, .038f, .065f, .94f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = color;
        GUI.DrawTexture(new Rect(rect.x, rect.y, 3f, rect.height), whiteTexture);
        var labelStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 10,
            alignment = TextAnchor.UpperLeft,
            normal = { textColor = new Color(.72f, .70f, .76f) }
        };
        var valueStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 17,
            alignment = TextAnchor.LowerLeft,
            normal = { textColor = Color.white }
        };
        GUI.Label(new Rect(rect.x + 10f, rect.y + 5f, rect.width - 14f, 17f),
            label, labelStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x + 10f, rect.y + 19f, rect.width - 14f, 25f),
            value, valueStyle);
    }

    private void DrawViralChallengeSetup()
    {
        DrawViralChallengeHeader();
        DrawViralSongPicker(new Rect(14f, 84f, 264f, 660f));
        DrawViralSetupCenter(new Rect(290f, 84f, 576f, 660f));
        DrawViralPredictionPanel(new Rect(878f, 84f, 288f, 660f));
    }

    private void DrawViralSongPicker(Rect panel)
    {
        DrawViralPanel(panel, new Color(.022f, .018f, .034f, .96f),
            new Color(.20f, .15f, .27f));
        var head = new GUIStyle(subtitleStyle)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = new Color(.86f, .84f, .90f) }
        };
        GUI.Label(new Rect(panel.x + 14f, panel.y + 10f,
            panel.width - 28f, 28f),
            SettingsText("选择一首已发布的歌", "CHOOSE A RELEASED SONG"), head);
        var y = panel.y + 45f;
        var released = 0;
        for (var task = 0; task < completedTasks.Length && task < briefs.Length;
             task++)
        {
            if (!completedTasks[task]) continue;
            DrawViralSongCard(new Rect(panel.x + 10f, y,
                panel.width - 20f, 60f), task);
            y += 66f;
            released++;
        }
        if (released == 0)
        {
            GUI.color = beatLavender;
            GUI.Label(new Rect(panel.x + 18f, panel.y + 88f,
                    panel.width - 36f, 90f),
                SettingsText("还没有可以参加 Challenge 的发行作品。",
                    "NO RELEASED TRACKS ARE READY FOR A CHALLENGE."),
                bodyStyle);
            GUI.color = Color.white;
        }

        if (viralSelectedSong >= 0)
        {
            var info = new Rect(panel.x + 10f, panel.yMax - 128f,
                panel.width - 20f, 116f);
            DrawViralPanel(info, new Color(.030f, .025f, .046f),
                new Color(.16f, .12f, .22f));
            GUI.color = beatLavender;
            GUI.Label(new Rect(info.x + 12f, info.y + 8f,
                    info.width - 24f, 20f),
                SettingsText("歌曲信息", "SONG INFO"), phoneNavStyle);
            GUI.color = Color.white;
            var infoStyle = new GUIStyle(smallStyle) { fontSize = 12 };
            GUI.Label(new Rect(info.x + 12f, info.y + 32f,
                info.width - 24f, 74f),
                SettingsText(
                    $"风格  {ViralSongGenre(viralSelectedSong)}\n情绪  {ViralSongMoodLabel(viralSelectedSong)}\n互联网流量  {ViralCompactNumber(ChallengeSongPopularity(viralSelectedSong))}",
                    $"GENRE  {ViralSongGenre(viralSelectedSong)}\nMOOD  {ViralSongMoodLabel(viralSelectedSong)}\nTRAFFIC  {ViralCompactNumber(ChallengeSongPopularity(viralSelectedSong))}"),
                infoStyle);
        }
    }

    private void DrawViralSongCard(Rect rect, int task)
    {
        var interactive = viralChallengePhase == ViralChallengePhase.Setup;
        var selected = viralSelectedSong == task;
        var hovered = rect.Contains(Event.current.mousePosition);
        DrawViralRoundedPanel(rect,
            selected ? new Color(.19f, .055f, .34f, .98f) :
            hovered ? new Color(.075f, .055f, .100f, .98f) :
                new Color(.036f, .030f, .052f, .98f),
            selected ? beatLavender : new Color(.12f, .10f, .16f));
        var accent = beatColors[task % beatColors.Length];
        GUI.color = accent;
        GUI.DrawTexture(new Rect(rect.x + 3f, rect.y + 3f, 4f,
            rect.height - 6f), whiteTexture);
        var nameStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 14,
            alignment = TextAnchor.UpperLeft,
            clipping = TextClipping.Clip,
            wordWrap = false,
            padding = new RectOffset(0, 0, 0, 0),
            normal = { textColor = Color.white }
        };
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x + 16f, rect.y + 7f,
            rect.width - 62f, 22f), BriefTitleAt(task),
            nameStyle);
        var traffic = ChallengeSongPopularity(task);
        var iconStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 22,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(0, 0, 0, 0),
            normal = { textColor = new Color(1f, .40f, .16f) }
        };
        var trafficStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 13,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = new Color(.72f, .66f, .76f) }
        };
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x + 14f, rect.y + 27f, 28f, 27f),
            "🔥", iconStyle);
        GUI.Label(new Rect(rect.x + 43f, rect.y + 31f,
            rect.width - 88f, 20f),
            traffic > 0 ? ViralCompactNumber(traffic) : "—", trafficStyle);
        GUI.color = Color.white;
        if (hovered && interactive) UseHandCursor(rect);
        var play = new Rect(rect.xMax - 49f, rect.y + 10f, 40f, 40f);
        var selectionHitRect = selected
            ? new Rect(rect.x, rect.y, rect.width - 55f, rect.height)
            : rect;
        if (interactive && GUI.Button(selectionHitRect, GUIContent.none,
                GUIStyle.none))
            SelectViralSongAndPreview(task);
        if (selected)
        {
            DrawViralSongPlayButton(play,
                archivedTaskPlaybackTask == task, interactive);
            if (interactive && GUI.Button(play, GUIContent.none,
                    GUIStyle.none))
            {
                if (archivedTaskPlaybackTask == task)
                    StopArchivedTaskPlayback();
                else
                    SelectViralSongAndPreview(task);
            }
        }
    }

    private void DrawViralSongPlayButton(Rect rect, bool playing,
        bool interactive)
    {
        EnsureViralSongCardTextures();
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        GUI.color = !interactive ? new Color(.5f, .48f, .54f) :
            hovered ? beatRose : Color.white;
        GUI.DrawTexture(rect,
            playing ? viralStopButtonTexture : viralPlayButtonTexture,
            ScaleMode.StretchToFill, true);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
    }

    private void DrawViralRoundedPanel(Rect rect, Color fill, Color border)
    {
        EnsureViralSongCardTextures();
        GUI.color = border;
        GUI.Box(rect, GUIContent.none, viralRoundedOuterStyle);
        GUI.color = fill;
        GUI.Box(new Rect(rect.x + 2f, rect.y + 2f,
            rect.width - 4f, rect.height - 4f), GUIContent.none,
            viralRoundedInnerStyle);
        GUI.color = Color.white;
    }

    private void EnsureViralSongCardTextures()
    {
        if (viralRoundedOuterMaskTexture != null) return;
        viralRoundedOuterMaskTexture = BuildViralRoundedMaskTexture(32, 9f,
            "Viral rounded card outer mask");
        viralRoundedInnerMaskTexture = BuildViralRoundedMaskTexture(32, 7f,
            "Viral rounded card inner mask");
        viralCircleMaskTexture = BuildViralRoundedMaskTexture(32, 16f,
            "Viral circle mask");
        viralPlayButtonTexture = BuildViralPlaybackButtonTexture(false);
        viralStopButtonTexture = BuildViralPlaybackButtonTexture(true);
        viralRoundedOuterStyle = new GUIStyle
        {
            normal = { background = viralRoundedOuterMaskTexture },
            border = new RectOffset(10, 10, 10, 10)
        };
        viralRoundedInnerStyle = new GUIStyle
        {
            normal = { background = viralRoundedInnerMaskTexture },
            border = new RectOffset(8, 8, 8, 8)
        };
    }

    private static Texture2D BuildViralRoundedMaskTexture(int size,
        float radius, string textureName)
    {
        const int samples = 4;
        var pixels = new Color32[size * size];
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var covered = 0;
            for (var sy = 0; sy < samples; sy++)
            for (var sx = 0; sx < samples; sx++)
            {
                var px = x + (sx + .5f) / samples;
                var py = y + (sy + .5f) / samples;
                var nearestX = Mathf.Clamp(px, radius, size - radius);
                var nearestY = Mathf.Clamp(py, radius, size - radius);
                var dx = px - nearestX;
                var dy = py - nearestY;
                if (dx * dx + dy * dy <= radius * radius) covered++;
            }
            pixels[y * size + x] = new Color32(255, 255, 255,
                (byte)Mathf.RoundToInt(255f * covered / (samples * samples)));
        }
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = textureName,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private static Texture2D BuildViralPlaybackButtonTexture(bool stop)
    {
        const int size = 64;
        const int samples = 4;
        const float center = size * .5f;
        const float radius = 28f;
        const float thickness = 3.25f;
        var pixels = new Color32[size * size];
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var covered = 0;
            for (var sy = 0; sy < samples; sy++)
            for (var sx = 0; sx < samples; sx++)
            {
                var px = x + (sx + .5f) / samples - center;
                var py = y + (sy + .5f) / samples - center;
                var distance = Mathf.Sqrt(px * px + py * py);
                var ring = distance <= radius &&
                           distance >= radius - thickness;
                var glyph = stop
                    ? Mathf.Abs(px) <= 7f && Mathf.Abs(py) <= 7f
                    : px >= -7f && px <= 12f &&
                      Mathf.Abs(py) <= 11f * (12f - px) / 19f;
                if (ring || glyph) covered++;
            }
            pixels[y * size + x] = new Color32(255, 255, 255,
                (byte)Mathf.RoundToInt(255f * covered / (samples * samples)));
        }
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = stop ? "Viral stop button" : "Viral play button",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }

    private void DisposeViralSongCardTextures()
    {
        if (viralRoundedOuterMaskTexture != null)
            Destroy(viralRoundedOuterMaskTexture);
        if (viralRoundedInnerMaskTexture != null)
            Destroy(viralRoundedInnerMaskTexture);
        if (viralCircleMaskTexture != null) Destroy(viralCircleMaskTexture);
        if (viralPlayButtonTexture != null) Destroy(viralPlayButtonTexture);
        if (viralStopButtonTexture != null) Destroy(viralStopButtonTexture);
        viralRoundedOuterMaskTexture = null;
        viralRoundedInnerMaskTexture = null;
        viralCircleMaskTexture = null;
        viralPlayButtonTexture = null;
        viralStopButtonTexture = null;
        viralRoundedOuterStyle = null;
        viralRoundedInnerStyle = null;
    }

    private void DrawViralSongCover(Rect rect, int task)
    {
        GUI.color = beatColors[task % beatColors.Length];
        GUI.DrawTexture(rect, whiteTexture);
        var inset = new Rect(rect.x + 3f, rect.y + 3f,
            rect.width - 6f, rect.height - 6f);
        GUI.color = Color.white;
        if (releaseCommentAvatarsTexture != null)
        {
            const int columns = 3;
            const int rows = 3;
            var index = (task * 2 + 1) % (columns * rows);
            var column = index % columns;
            var row = index / columns;
            var uv = new Rect(column / (float)columns,
                1f - (row + 1f) / rows, 1f / columns, 1f / rows);
            GUI.DrawTextureWithTexCoords(inset, releaseCommentAvatarsTexture,
                uv, true);
        }
        else
        {
            GUI.color = new Color(.018f, .012f, .026f, .82f);
            GUI.DrawTexture(inset, whiteTexture);
            var number = new GUIStyle(titleStyle)
            {
                fontSize = 16,
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };
            GUI.color = Color.white;
            GUI.Label(inset, (task + 1).ToString("00"), number);
        }
        GUI.color = new Color(0f, 0f, 0f, .18f);
        GUI.DrawTexture(new Rect(inset.x, inset.yMax - 14f,
            inset.width, 14f), whiteTexture);
        GUI.color = Color.white;
        var tiny = new GUIStyle(phoneNavStyle)
        {
            fontSize = 8,
            normal = { textColor = Color.white }
        };
        GUI.Label(new Rect(inset.x + 2f, inset.yMax - 14f,
            inset.width - 4f, 13f), "TRACK " + (task + 1), tiny);
    }

    private void DrawViralSetupCenter(Rect panel)
    {
        DrawViralPanel(panel, new Color(.018f, .014f, .030f, .95f),
            new Color(.19f, .13f, .26f));
        var room = new Rect(panel.x + 8f, panel.y + 8f,
            panel.width - 16f, 406f);
        var running = viralChallengePhase != ViralChallengePhase.Setup;
        DrawViralRoom(room, running);
        if (running)
        {
            DrawViralCompactPerformers(room);
        }
        if (viralDanmaku.Count > 0) DrawViralLiveDanmaku(room);
        DrawViralCompactLiveStatus(room);
        var bubble = new Rect(room.x + 10f, room.y + 12f, 352f, 58f);
        DrawViralRoundedPanel(bubble, new Color(.94f, .92f, .94f),
            Color.white);
        var bubbleStyle = new GUIStyle(smallStyle)
        {
            fontSize = 13,
            wordWrap = true,
            alignment = TextAnchor.MiddleLeft
        };
        bubbleStyle.normal.textColor = new Color(.12f, .08f, .16f);
        var bubbleCopy = viralChallengePhase == ViralChallengePhase.Live
            ? SettingsText("WAVY J：直播开了！动作跟上！",
                "WAVY J: WE'RE LIVE! HIT THE MOVES!")
            : viralChallengePhase == ViralChallengePhase.Results
                ? SettingsText("WAVY J：互联网已经替我们做出判断了。",
                    "WAVY J: THE INTERNET HAS MADE ITS DECISION.")
                : SettingsText("WAVY J：Yo！选首歌，我们把它拍成 Challenge。",
                    "WAVY J: YO! PICK A TRACK AND LET'S TURN IT INTO A CHALLENGE.");
        GUI.Label(new Rect(bubble.x + 14f, bubble.y + 5f,
            bubble.width - 26f, bubble.height - 10f), bubbleCopy, bubbleStyle);

        DrawViralActionBuilder(new Rect(panel.x + 8f, room.yMax + 8f,
            panel.width - 16f, panel.yMax - room.yMax - 16f));
    }

    private void DrawViralActionBuilder(Rect rect)
    {
        if (viralChallengePhase == ViralChallengePhase.Live)
        {
            DrawViralRhythmChallenge(rect);
            return;
        }
        var interactive = viralChallengePhase == ViralChallengePhase.Setup;
        DrawViralPanel(rect, new Color(.026f, .021f, .040f),
            new Color(.17f, .12f, .23f));
        var count = 0;
        for (var i = 0; i < viralSelectedActions.Length; i++)
            if (viralSelectedActions[i] >= 0) count++;
        var builderTitle = new GUIStyle(subtitleStyle)
        {
            fontSize = 14,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = new Color(.90f, .88f, .93f) }
        };
        GUI.Label(new Rect(rect.x + 12f, rect.y + 5f,
                rect.width - 24f, 24f),
            SettingsText($"选择 3 个动作组成挑战  ({count}/3)",
                $"BUILD A 3-ACTION CHALLENGE  ({count}/3)"), builderTitle);

        var tabs = new[]
        {
            SettingsText("全部", "ALL"), SettingsText("潮流", "TREND"),
            SettingsText("搞笑", "FUNNY"), SettingsText("说唱", "RAP"),
            SettingsText("抽象", "WEIRD")
        };
        var tabY = rect.y + 31f;
        var tabWidth = (rect.width - 24f) / tabs.Length;
        for (var tab = 0; tab < tabs.Length; tab++)
        {
            var tabRect = new Rect(rect.x + 12f + tab * tabWidth,
                tabY, tabWidth, 26f);
            var active = viralActionCategory == tab;
            GUI.color = active ? beatLavender : new Color(.12f, .10f, .16f);
            GUI.DrawTexture(tabRect, whiteTexture);
            GUI.color = active ? new Color(.04f, .02f, .06f) : Color.white;
            GUI.Label(tabRect, tabs[tab], phoneNavStyle);
            GUI.color = Color.white;
            if (interactive && tabRect.Contains(Event.current.mousePosition))
                UseHandCursor(tabRect);
            if (interactive && GUI.Button(tabRect, GUIContent.none,
                    GUIStyle.none))
                viralActionCategory = tab;
        }

        var shown = new List<int>();
        for (var action = 0; action < ViralActions.Length; action++)
            if (viralActionCategory == 0 ||
                ViralActions[action].category == viralActionCategory)
                shown.Add(action);
        var cardY = tabY + 30f;
        var cardGap = 4f;
        var cardWidth = (rect.width - 24f - cardGap * 7f) / 8f;
        for (var shownIndex = 0; shownIndex < shown.Count; shownIndex++)
        {
            var card = new Rect(rect.x + 12f + shownIndex *
                (cardWidth + cardGap), cardY, cardWidth, 72f);
            DrawViralActionCard(card, shown[shownIndex]);
        }

        var slotY = rect.yMax - 54f;
        var slotGap = 7f;
        var slotWidth = (rect.width - 24f - slotGap * 2f) / 3f;
        for (var slot = 0; slot < 3; slot++)
        {
            var slotRect = new Rect(rect.x + 12f + slot * (slotWidth + slotGap),
                slotY, slotWidth, 46f);
            DrawViralPanel(slotRect,
                viralSelectedActions[slot] >= 0
                    ? new Color(.105f, .045f, .155f)
                    : new Color(.035f, .030f, .050f),
                viralSelectedActions[slot] >= 0 ? beatLavender :
                    new Color(.10f, .08f, .14f));
            var label = viralSelectedActions[slot] >= 0
                ? ViralActionName(viralSelectedActions[slot])
                : SettingsText("选择动作", "SELECT ACTION");
            if (viralSelectedActions[slot] >= 0)
                DrawViralActionThumbnail(new Rect(slotRect.x + 28f,
                    slotRect.y + 4f, 35f, 38f), viralSelectedActions[slot]);
            var slotStyle = new GUIStyle(phoneContactNameStyle)
            {
                fontSize = 11,
                normal = { textColor = Color.white }
            };
            GUI.color = beatLavender;
            GUI.Label(new Rect(slotRect.x + 7f, slotRect.y + 4f,
                22f, slotRect.height - 8f), (slot + 1).ToString(), slotStyle);
            GUI.color = Color.white;
            GUI.Label(new Rect(slotRect.x + 66f, slotRect.y + 4f,
                slotRect.width - 90f, slotRect.height - 8f), label, slotStyle);
            if (viralSelectedActions[slot] >= 0)
            {
                var remove = new Rect(slotRect.xMax - 22f,
                    slotRect.y + 9f, 17f, 24f);
                if (interactive && GUI.Button(remove, "×"))
                    SelectViralAction(viralSelectedActions[slot]);
            }
        }
    }

    private void DrawViralRhythmChallenge(Rect rect)
    {
        DrawViralPanel(rect, new Color(.020f, .016f, .034f),
            new Color(.36f, .11f, .46f));
        var current = Mathf.Clamp(viralLiveActionIndex, 0,
            viralSelectedActions.Length - 1);
        var titleStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 14,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = Color.white }
        };
        GUI.Label(new Rect(rect.x + 14f, rect.y + 6f,
                rect.width - 150f, 24f),
            SettingsText($"点击动作 {current + 1}，卡准节奏点",
                $"HIT ACTION {current + 1} ON THE BEAT"), titleStyle);
        if (Time.unscaledTime < viralRhythmJudgementUntil)
        {
            var grade = viralTimingGrades[current];
            var judgementStyle = new GUIStyle(subtitleStyle)
            {
                fontSize = 16,
                alignment = TextAnchor.MiddleRight,
                normal =
                {
                    textColor = grade >= 3 ? acid :
                        grade >= 1 ? beatLavender : warning
                }
            };
            GUI.Label(new Rect(rect.xMax - 148f, rect.y + 5f,
                132f, 25f), viralRhythmJudgement, judgementStyle);
        }

        var rail = new Rect(rect.x + 24f, rect.y + 39f,
            rect.width - 48f, 32f);
        GUI.color = new Color(.045f, .036f, .065f, .98f);
        GUI.DrawTexture(rail, whiteTexture);
        var goodZone = new Rect(rail.center.x - rail.width * .22f,
            rail.y + 3f, rail.width * .44f, rail.height - 6f);
        GUI.color = new Color(beatLavender.r, beatLavender.g,
            beatLavender.b, .22f);
        GUI.DrawTexture(goodZone, whiteTexture);
        var greatZone = new Rect(rail.center.x - rail.width * .12f,
            rail.y + 3f, rail.width * .24f, rail.height - 6f);
        GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, .30f);
        GUI.DrawTexture(greatZone, whiteTexture);
        var perfectZone = new Rect(rail.center.x - rail.width * .055f,
            rail.y + 1f, rail.width * .11f, rail.height - 2f);
        var beatPulse = .62f + Mathf.Sin(Time.unscaledTime * 10f) * .20f;
        GUI.color = new Color(acid.r, acid.g, acid.b, beatPulse);
        GUI.DrawTexture(perfectZone, whiteTexture);
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(rail.center.x - 1.5f, rail.y - 4f,
            3f, rail.height + 8f), whiteTexture);

        var cursor = ViralRhythmCursorPosition();
        var cursorX = Mathf.Lerp(rail.x + 2f, rail.xMax - 2f, cursor);
        GUI.color = viralTimingGrades[current] >= 0
            ? new Color(.60f, .56f, .65f) : Color.white;
        GUI.DrawTexture(new Rect(cursorX - 2f, rail.y - 7f,
            4f, rail.height + 14f), whiteTexture);
        GUI.color = Color.white;

        var slotGap = 8f;
        var slotY = rect.y + 86f;
        var slotWidth = (rect.width - 28f - slotGap * 2f) / 3f;
        for (var slot = 0; slot < viralSelectedActions.Length; slot++)
        {
            var slotRect = new Rect(rect.x + 14f +
                slot * (slotWidth + slotGap), slotY, slotWidth, 86f);
            var grade = viralTimingGrades[slot];
            var isCurrent = slot == viralLiveActionIndex && grade < 0;
            var border = isCurrent ? acid : grade >= 3 ? acid :
                grade >= 1 ? beatLavender : grade == 0 ? warning :
                new Color(.11f, .09f, .15f);
            DrawViralRoundedPanel(slotRect,
                isCurrent ? new Color(.095f, .070f, .115f) :
                new Color(.040f, .034f, .058f), border);
            DrawViralActionThumbnail(new Rect(slotRect.x + 7f,
                slotRect.y + 7f, 48f, 48f), viralSelectedActions[slot]);
            var slotStyle = new GUIStyle(phoneContactNameStyle)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                normal = { textColor = Color.white }
            };
            GUI.Label(new Rect(slotRect.x + 61f, slotRect.y + 8f,
                slotRect.width - 68f, 25f),
                $"{slot + 1}  {ViralActionName(viralSelectedActions[slot])}",
                slotStyle);
            var status = grade >= 3 ? "PERFECT" : grade == 2 ? "GREAT" :
                grade == 1 ? "GOOD" : grade == 0 ? "MISS" :
                isCurrent ? SettingsText("现在点击", "HIT NOW") : "NEXT";
            var statusStyle = new GUIStyle(phoneNavStyle)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleLeft,
                normal = { textColor = border }
            };
            GUI.Label(new Rect(slotRect.x + 61f, slotRect.y + 38f,
                slotRect.width - 68f, 22f), status, statusStyle);
            if (isCurrent && slotRect.Contains(Event.current.mousePosition))
                UseHandCursor(slotRect);
            if (isCurrent && GUI.Button(slotRect, GUIContent.none,
                    GUIStyle.none))
                TryHitViralRhythmAction(slot);
        }

        GUI.color = new Color(.72f, .68f, .78f);
        GUI.Label(new Rect(rect.x + 14f, rect.yMax - 31f,
                rect.width - 28f, 22f),
            SettingsText("点击高亮动作，或按 1 / 2 / 3",
                "CLICK THE HIGHLIGHTED ACTION OR PRESS 1 / 2 / 3"),
            phoneNavStyle);
        GUI.color = Color.white;
    }

    private void DrawViralActionCard(Rect rect, int action)
    {
        var interactive = viralChallengePhase == ViralChallengePhase.Setup;
        var selected = Array.IndexOf(viralSelectedActions, action) >= 0;
        var hovered = rect.Contains(Event.current.mousePosition);
        DrawViralPanel(rect,
            selected ? new Color(.18f, .055f, .29f) :
            hovered ? new Color(.075f, .055f, .105f) :
                new Color(.040f, .034f, .058f),
            selected ? beatRose : new Color(.11f, .09f, .15f));
        DrawViralActionThumbnail(new Rect(rect.x + 5f, rect.y + 4f,
            rect.width - 10f, 46f), action);
        var style = new GUIStyle(phoneContactNameStyle)
        {
            fontSize = 9,
            alignment = TextAnchor.MiddleCenter,
            wordWrap = false,
            clipping = TextClipping.Clip,
            normal = { textColor = Color.white }
        };
        GUI.Label(new Rect(rect.x + 3f, rect.yMax - 21f,
            rect.width - 6f, 18f), ViralActionName(action), style);
        if (hovered && interactive) UseHandCursor(rect);
        if (interactive && GUI.Button(rect, GUIContent.none, GUIStyle.none))
            SelectViralAction(action);
    }

    private void DrawViralActionThumbnail(Rect rect, int action)
    {
        GUI.color = new Color(.020f, .018f, .030f, .96f);
        GUI.DrawTexture(rect, whiteTexture);
        if (dissPlayerFramesTexture != null)
        {
            var frame = Mathf.Abs(action) % 4;
            var pose = rect;
            pose.x += action % 2 == 0 ? 1f : 5f;
            pose.width -= 6f;
            GUI.color = action == 2 || action == 3
                ? new Color(1f, .72f, .88f) : Color.white;
            GUI.DrawTextureWithTexCoords(pose, dissPlayerFramesTexture,
                new Rect(frame * .25f, 0f, .25f, 1f), true);
        }
        GUI.color = Color.white;
    }

    private void DrawViralInfluencerPortrait(Rect rect)
    {
        DrawViralPanel(rect, new Color(.020f, .014f, .030f), beatLavender);
        if (viralInfluencerFramesTexture == null)
        {
            DrawReleaseCommentAvatar(new Rect(rect.x + 3f, rect.y + 3f,
                rect.width - 6f, rect.height - 6f), "@WAVY_J", beatLavender);
            return;
        }
        GUI.color = Color.white;
        // Crop the head and shoulders from the first quarter of the sheet.
        GUI.DrawTextureWithTexCoords(new Rect(rect.x + 4f, rect.y + 4f,
                rect.width - 8f, rect.height - 8f),
            viralInfluencerFramesTexture,
            new Rect(.045f, .47f, .155f, .48f), true);
        GUI.color = Color.white;
    }

    private string ViralActionName(int action)
    {
        if (action < 0 || action >= ViralActions.Length) return "—";
        return SettingsText(ViralActions[action].zh, ViralActions[action].en);
    }

    private void DrawViralPredictionPanel(Rect panel)
    {
        if (viralChallengePhase == ViralChallengePhase.Live)
        {
            DrawViralLiveSidePanel(panel);
            return;
        }
        if (viralChallengePhase == ViralChallengePhase.Results)
        {
            DrawViralResultSidePanel(panel);
            return;
        }
        DrawViralPanel(panel, new Color(.018f, .015f, .030f, .97f),
            new Color(.18f, .13f, .24f));
        var panelTitle = new GUIStyle(subtitleStyle)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = Color.white }
        };
        GUI.Label(new Rect(panel.x + 16f, panel.y + 12f,
            panel.width - 32f, 28f),
            SettingsText("为这首歌设计 Viral Challenge",
                "DESIGN A VIRAL CHALLENGE"), panelTitle);
        GUI.color = beatLavender;
        GUI.Label(new Rect(panel.x + 16f, panel.y + 49f,
            panel.width - 32f, 20f),
            SettingsText("挑战预览", "CHALLENGE PREVIEW"), phoneNavStyle);
        GUI.color = Color.white;
        var preview = new Rect(panel.x + 16f, panel.y + 75f,
            panel.width - 32f, 116f);
        DrawViralPanel(preview, new Color(.035f, .030f, .050f),
            new Color(.12f, .10f, .16f));
        for (var slot = 0; slot < 3; slot++)
        {
            var frame = new Rect(preview.x + 9f + slot * 81f,
                preview.y + 10f, 72f, 72f);
            DrawViralPanel(frame,
                viralSelectedActions[slot] >= 0
                    ? new Color(.10f, .045f, .15f)
                    : new Color(.025f, .022f, .035f),
                new Color(.17f, .11f, .22f));
            if (viralSelectedActions[slot] >= 0)
                DrawViralActionThumbnail(new Rect(frame.x + 5f,
                    frame.y + 4f, frame.width - 10f, frame.height - 8f),
                    viralSelectedActions[slot]);
            GUI.color = beatLavender;
            GUI.Label(new Rect(frame.x, frame.yMax + 4f, frame.width, 20f),
                (slot + 1).ToString(), phoneNavStyle);
            GUI.color = Color.white;
        }

        var prediction = PredictViralChallenge();
        var resultY = panel.y + 210f;
        GUI.color = prediction.type == "MEME" ? beatRose :
            prediction.type == "COOL" ? acid : beatLavender;
        var predictionStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 16,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = Color.white }
        };
        GUI.Label(new Rect(panel.x + 16f, resultY,
            panel.width - 32f, 34f),
            ViralChallengeReady()
                ? SettingsText($"预测：{prediction.type}",
                    $"PREDICTION: {prediction.type}")
                : SettingsText("选择三个动作后生成预测",
                    "PICK THREE ACTIONS TO PREDICT"), predictionStyle);
        GUI.color = Color.white;
        if (!string.IsNullOrEmpty(prediction.comboId))
        {
            var combo = ActiveViralCombo();
            GUI.color = beatRose;
            GUI.Label(new Rect(panel.x + 16f, resultY + 34f,
                panel.width - 32f, 24f),
                combo == null ? "" : SettingsText(combo.zh, combo.en),
                phoneContactNameStyle);
            GUI.color = Color.white;
        }

        var barsY = resultY + 76f;
        DrawViralPredictionBar(panel.x + 16f, barsY,
            panel.width - 32f, SettingsText("传播", "VIRAL"),
            prediction.viral, beatRose);
        DrawViralPredictionBar(panel.x + 16f, barsY + 48f,
            panel.width - 32f, SettingsText("粉丝", "FANS"),
            prediction.fans, beatIce);
        DrawViralPredictionBar(panel.x + 16f, barsY + 96f,
            panel.width - 32f, SettingsText("街头声望", "STREET CRED"),
            prediction.street, acid);

        GUI.color = beatLavender;
        GUI.Label(new Rect(panel.x + 16f, barsY + 154f,
            panel.width - 32f, 20f),
            SettingsText("可能的评论", "POSSIBLE COMMENTS"), phoneNavStyle);
        GUI.color = Color.white;
        var reactions = prediction.type == "MEME" ? ViralMemeReactions :
            prediction.type == "COOL" ? ViralCoolReactions : ViralBadReactions;
        for (var i = 0; i < 3; i++)
        {
            var comment = new Rect(panel.x + 16f, barsY + 180f + i * 42f,
                panel.width - 32f, 36f);
            DrawViralPanel(comment, new Color(.040f, .035f, .055f),
                new Color(.10f, .08f, .14f));
            DrawReleaseCommentAvatar(new Rect(comment.x + 5f,
                comment.y + 5f, 26f, 26f), "@viewer" + (117 + i * 83),
                i == 0 ? beatRose : beatLavender);
            GUI.Label(new Rect(comment.x + 38f, comment.y + 4f,
                comment.width - 44f, comment.height - 8f),
                "@viewer" + (117 + i * 83) + "  " +
                reactions[(i * 2 + viralSelectedSong + 8) % reactions.Length],
                phoneNavStyle);
        }

        var publish = new Rect(panel.x + 16f, panel.yMax - 72f,
            panel.width - 32f, 52f);
        var ready = ViralChallengeReady();
        if (DrawViralButton(publish,
                SettingsText("发布挑战", "PUBLISH CHALLENGE"), ready, false) &&
            GUI.Button(publish, GUIContent.none, GUIStyle.none))
            BeginViralChallengeLive();
    }

    private void DrawViralPredictionBar(float x, float y, float width,
        string label, int value, Color color)
    {
        GUI.Label(new Rect(x, y, 84f, 22f), label, phoneContactNameStyle);
        var bar = new Rect(x + 84f, y + 5f, width - 126f, 12f);
        GUI.color = new Color(.08f, .07f, .11f);
        GUI.DrawTexture(bar, whiteTexture);
        GUI.color = color;
        GUI.DrawTexture(new Rect(bar.x, bar.y,
            bar.width * Mathf.Clamp01(value / 100f), bar.height), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(x + width - 38f, y, 38f, 22f),
            value + "%", phoneNavStyle);
    }

    private void DrawViralLiveSidePanel(Rect panel)
    {
        DrawViralPanel(panel, new Color(.018f, .015f, .030f, .97f),
            beatRose);
        GUI.color = warning;
        GUI.DrawTexture(new Rect(panel.x + 16f, panel.y + 19f, 11f, 11f),
            whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 36f, panel.y + 10f,
            panel.width - 52f, 30f),
            SettingsText("正在直播", "LIVE NOW"), new GUIStyle(subtitleStyle)
            {
                normal = { textColor = Color.white }
            });

        var viewers = new Rect(panel.x + 16f, panel.y + 54f,
            panel.width - 32f, 92f);
        DrawViralPanel(viewers, new Color(.040f, .030f, .056f),
            new Color(.20f, .13f, .28f));
        GUI.color = beatLavender;
        GUI.Label(new Rect(viewers.x, viewers.y + 8f, viewers.width, 20f),
            SettingsText("实时观看", "LIVE VIEWERS"), phoneNavStyle);
        GUI.color = Color.white;
        var numberStyle = new GUIStyle(titleStyle)
        {
            fontSize = 31,
            alignment = TextAnchor.MiddleCenter
        };
        GUI.Label(new Rect(viewers.x, viewers.y + 28f, viewers.width, 50f),
            ViralCompactNumber(viralViewers), numberStyle);

        GUI.Label(new Rect(panel.x + 16f, panel.y + 166f,
            panel.width - 32f, 24f), "HYPE", phoneContactNameStyle);
        var hypeBar = new Rect(panel.x + 16f, panel.y + 198f,
            panel.width - 70f, 18f);
        GUI.color = new Color(.08f, .07f, .11f);
        GUI.DrawTexture(hypeBar, whiteTexture);
        GUI.color = viralHype >= 70f ? beatRose : beatLavender;
        GUI.DrawTexture(new Rect(hypeBar.x, hypeBar.y,
            hypeBar.width * viralHype / 100f, hypeBar.height), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(hypeBar.xMax + 7f, hypeBar.y - 3f, 42f, 24f),
            Mathf.RoundToInt(viralHype) + "%", phoneNavStyle);

        GUI.color = beatLavender;
        GUI.Label(new Rect(panel.x + 16f, panel.y + 246f,
            panel.width - 32f, 20f),
            SettingsText("当前观众反应", "AUDIENCE RIGHT NOW"), phoneNavStyle);
        GUI.color = Color.white;
        var pool = viralCurrentActionResult == ViralActionResult.Meme
            ? ViralMemeReactions
            : viralCurrentActionResult == ViralActionResult.Cool
                ? ViralCoolReactions : ViralBadReactions;
        for (var i = 0; i < 5; i++)
        {
            var row = new Rect(panel.x + 16f, panel.y + 275f + i * 48f,
                panel.width - 32f, 40f);
            DrawViralPanel(row, new Color(.040f, .035f, .055f),
                new Color(.10f, .08f, .14f));
            DrawReleaseCommentAvatar(new Rect(row.x + 5f,
                row.y + 5f, 30f, 30f), "@live" + (302 + i * 71),
                viralCurrentActionResult == ViralActionResult.Meme
                    ? beatRose : beatLavender);
            GUI.Label(new Rect(row.x + 42f, row.y + 4f,
                row.width - 48f, row.height - 8f),
                "@live" + (302 + i * 71) + "  " +
                pool[(i + Mathf.Max(0, viralLiveActionIndex)) % pool.Length],
                phoneNavStyle);
        }

        var actionY = panel.yMax - 94f;
        GUI.color = acid;
        GUI.Label(new Rect(panel.x + 16f, actionY,
            panel.width - 32f, 24f),
            viralLiveActionIndex >= 0 && viralLiveActionIndex < 3
                ? $"ACTION {viralLiveActionIndex + 1} / 3  " +
                  ViralActionName(viralSelectedActions[viralLiveActionIndex])
                : SettingsText("直播准备中……", "GETTING THE LIVE READY..."),
            phoneContactNameStyle);
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 16f, actionY + 30f,
            panel.width - 32f, 22f),
            SettingsText($"峰值观看  {ViralCompactNumber(viralPeakViewers)}",
                $"PEAK  {ViralCompactNumber(viralPeakViewers)}"), phoneNavStyle);
    }

    private void DrawViralResultSidePanel(Rect panel)
    {
        var typeColor = viralChallengeRecord.challengeType == "MEME"
            ? beatRose : viralChallengeRecord.challengeType == "COOL"
                ? acid : beatLavender;
        DrawViralPanel(panel, new Color(.018f, .015f, .030f, .97f),
            typeColor);
        GUI.Label(new Rect(panel.x + 16f, panel.y + 12f,
            panel.width - 32f, 28f), "CHALLENGE RESULTS",
            new GUIStyle(subtitleStyle)
            {
                normal = { textColor = Color.white }
            });
        var typeStyle = new GUIStyle(titleStyle)
        {
            fontSize = 29,
            alignment = TextAnchor.MiddleCenter
        };
        GUI.color = typeColor;
        GUI.Label(new Rect(panel.x + 16f, panel.y + 48f,
            panel.width - 32f, 48f), viralChallengeRecord.challengeType,
            typeStyle);
        GUI.color = Color.white;

        var peak = new Rect(panel.x + 16f, panel.y + 112f,
            panel.width - 32f, 86f);
        DrawViralPanel(peak, new Color(.040f, .030f, .056f),
            new Color(.20f, .13f, .28f));
        GUI.color = beatLavender;
        GUI.Label(new Rect(peak.x, peak.y + 7f, peak.width, 18f),
            SettingsText("最高同时观看", "PEAK VIEWERS"), phoneNavStyle);
        GUI.color = Color.white;
        var peakStyle = new GUIStyle(titleStyle)
        {
            fontSize = 29,
            alignment = TextAnchor.MiddleCenter
        };
        GUI.Label(new Rect(peak.x, peak.y + 24f, peak.width, 50f),
            ViralCompactNumber(viralChallengeRecord.peakViewers), peakStyle);

        var rowY = panel.y + 218f;
        DrawViralResultRow(panel.x + 16f, rowY, panel.width - 32f,
            SettingsText("互联网流量", "VIRAL"),
            "+" + ViralCompactNumber(viralChallengeRecord.viralGain), beatRose);
        DrawViralResultRow(panel.x + 16f, rowY + 50f, panel.width - 32f,
            SettingsText("粉丝", "FANS"),
            "+" + ViralCompactNumber(viralChallengeRecord.fansGain), beatIce);
        DrawViralResultRow(panel.x + 16f, rowY + 100f, panel.width - 32f,
            SettingsText("街头声望", "STREET CRED"),
            (viralChallengeRecord.streetCredGain >= 0 ? "+" : "") +
            viralChallengeRecord.streetCredGain,
            viralChallengeRecord.streetCredGain >= 0 ? acid : warning);

        var verdict = viralChallengeRecord.challengeType == "MEME"
            ? SettingsText("你失去了街头，但得到了互联网。",
                "YOU LOST THE STREETS, BUT GAINED THE INTERNET.")
            : viralChallengeRecord.challengeType == "COOL"
                ? SettingsText("街头认可了这次表演。", "THE STREETS APPROVE.")
                : SettingsText("没人知道你到底想做什么。",
                    "NOBODY KNOWS WHAT YOU WERE TRYING TO DO.");
        GUI.color = beatLavender;
        GUI.Label(new Rect(panel.x + 16f, rowY + 162f,
            panel.width - 32f, 58f), verdict, subtitleStyle);
        GUI.color = Color.white;

        var again = new Rect(panel.x + 16f, panel.yMax - 116f,
            panel.width - 32f, 44f);
        var back = new Rect(panel.x + 16f, panel.yMax - 62f,
            panel.width - 32f, 44f);
        if (DrawViralButton(again, SettingsText("重新设计",
                "DESIGN ANOTHER"), true, false) &&
            GUI.Button(again, GUIContent.none, GUIStyle.none))
        {
            viralChallengePhase = ViralChallengePhase.Setup;
            for (var slot = 0; slot < viralSelectedActions.Length; slot++)
                viralSelectedActions[slot] = -1;
            viralDanmaku.Clear();
        }
        if (DrawViralButton(back, SettingsText("返回互联网",
                "BACK TO INTERNET"), true, true) &&
            GUI.Button(back, GUIContent.none, GUIStyle.none))
            ExitViralChallenge();
    }

    private void DrawViralChallengeLive()
    {
        DrawViralChallengeHeader(false);
        var live = new Rect(56f, 86f, 1068f, 642f);
        DrawViralPanel(live, new Color(.010f, .008f, .018f, .98f),
            beatRose);
        DrawViralRoom(new Rect(live.x + 8f, live.y + 8f,
            live.width - 16f, live.height - 16f), true);

        GUI.color = warning;
        GUI.DrawTexture(new Rect(live.x + 20f, live.y + 18f, 12f, 12f),
            whiteTexture);
        GUI.color = Color.white;
        var liveStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 17,
            alignment = TextAnchor.MiddleLeft
        };
        GUI.Label(new Rect(live.x + 40f, live.y + 10f, 140f, 30f),
            "LIVE", liveStyle);
        GUI.Label(new Rect(live.xMax - 205f, live.y + 10f, 180f, 30f),
            "VIEWERS  " + ViralCompactNumber(viralViewers), liveStyle);

        DrawViralPerformers(live);
        DrawViralLiveDanmaku(live);
        DrawViralLiveHud(live);
    }

    private void DrawViralCompactPerformers(Rect room)
    {
        var elapsed = Mathf.Max(0f, Time.unscaledTime - viralActionStartedAt);
        var action = viralLiveActionIndex >= 0 &&
                     viralLiveActionIndex < viralSelectedActions.Length &&
                     viralTimingGrades[viralLiveActionIndex] >= 0
            ? viralSelectedActions[viralLiveActionIndex]
            : -1;
        var beat = Mathf.Sin(elapsed * 7.4f);
        var doubleBeat = Mathf.Sin(elapsed * 14.8f);
        var playerX = 0f;
        var playerY = beat * 4f;
        var influencerX = 0f;
        var influencerY = -beat * 3f;
        var playerTilt = 0f;

        switch (action)
        {
            case 0: // Sunglasses: confident lean and nod.
                playerX = 10f + beat * 5f;
                playerY = Mathf.Abs(doubleBeat) * -6f;
                break;
            case 1: // Finger gun: repeated forward hit.
                playerX = Mathf.Max(0f, doubleBeat) * 18f;
                influencerX = -Mathf.Max(0f, doubleBeat) * 6f;
                break;
            case 2: // Fall: visibly drops during the action.
                playerTilt = Mathf.Clamp01(elapsed / 1.25f);
                playerX = playerTilt * 34f;
                playerY = playerTilt * 42f;
                break;
            case 3: // Fake cry: small trembling movement.
                playerX = Mathf.Sin(elapsed * 18f) * 4f;
                playerY = Mathf.Abs(beat) * 5f;
                break;
            case 4: // Freestyle pose: large rhythmic bounce.
                playerY = beat * 10f;
                influencerY = -beat * 8f;
                break;
            case 5: // Slow turn: wide slow sway.
                playerX = Mathf.Sin(elapsed * 2.2f) * 30f;
                influencerX = Mathf.Sin(elapsed * 2.2f + 1.4f) * 12f;
                break;
            case 6: // Zombie walk: stiff alternating steps.
                playerX = Mathf.PingPong(elapsed * 34f, 38f) - 19f;
                playerY = Mathf.Sign(beat) * 6f;
                break;
            case 7: // Cute dance: both performers bounce together.
                playerX = beat * 12f;
                influencerX = -beat * 12f;
                playerY = Mathf.Abs(doubleBeat) * -10f;
                influencerY = Mathf.Abs(doubleBeat) * -8f;
                break;
        }

        var player = new Rect(room.center.x - 148f + playerX,
            room.y + 102f + playerY, 134f + playerTilt * 22f,
            214f - playerTilt * 42f);
        var influencer = new Rect(room.center.x + 28f + influencerX,
            room.y + 94f + influencerY, 138f, 222f);
        DrawViralPerformer(player, true);
        DrawViralPerformer(influencer, false);
        DrawViralPhoneRig(new Rect(room.center.x - 112f,
            room.yMax - 142f, 224f, 134f));

        if (action >= 0)
        {
            var actionStyle = new GUIStyle(phoneContactNameStyle)
            {
                fontSize = 13,
                alignment = TextAnchor.MiddleCenter
            };
            GUI.color = viralCurrentActionResult == ViralActionResult.Meme
                ? beatRose : viralCurrentActionResult == ViralActionResult.Cool
                    ? acid : beatLavender;
            GUI.Label(new Rect(room.center.x - 170f, room.y + 76f,
                340f, 24f),
                $"ACTION {viralLiveActionIndex + 1} / 3  //  " +
                ViralActionName(action) + "  //  " +
                viralRhythmJudgement, actionStyle);
            GUI.color = Color.white;
        }

        if (Time.unscaledTime < viralMomentUntil)
        {
            var combo = ActiveViralCombo();
            var pulse = .72f + Mathf.Sin(Time.unscaledTime * 14f) * .22f;
            var banner = new Rect(room.center.x - 185f,
                room.yMax - 39f, 370f, 31f);
            GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, pulse);
            GUI.DrawTexture(banner, whiteTexture);
            GUI.color = Color.white;
            GUI.Label(banner, "🔥 VIRAL MOMENT // " +
                (combo == null ? "COMBO" : SettingsText(combo.zh, combo.en)),
                phoneContactNameStyle);
        }
    }

    private void DrawViralCompactLiveStatus(Rect room)
    {
        var live = new Rect(room.xMax - 142f, room.y + 9f, 132f, 48f);
        GUI.color = Color.white;
        var labelStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = 11,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = new Color(.88f, .86f, .91f) }
        };
        GUI.Label(new Rect(live.x + 2f, live.y,
            live.width - 8f, 19f), "Fans", labelStyle);
        DrawViralAudienceIcon(new Rect(live.x, live.y + 22f, 24f, 20f));
        var audienceStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 17,
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = Color.white }
        };
        GUI.Label(new Rect(live.x + 29f, live.y + 19f,
            live.width - 35f, 27f),
            ViralCompactNumber(CurrentViralAudienceCount()), audienceStyle);
        GUI.color = new Color(1f, 1f, 1f, .13f);
        GUI.DrawTexture(new Rect(live.xMax - 1f, live.y + 5f,
            1f, 38f), whiteTexture);
        GUI.color = Color.white;

        if (viralChallengePhase != ViralChallengePhase.Live) return;
        var bar = new Rect(room.x + 12f, room.yMax - 18f,
            room.width - 24f, 8f);
        GUI.color = new Color(.06f, .045f, .08f, .92f);
        GUI.DrawTexture(bar, whiteTexture);
        GUI.color = viralHype >= 70f ? beatRose : beatLavender;
        GUI.DrawTexture(new Rect(bar.x, bar.y,
            bar.width * viralHype / 100f, bar.height), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawViralAudienceIcon(Rect rect)
    {
        EnsureViralSongCardTextures();
        GUI.color = beatLavender;
        GUI.DrawTexture(new Rect(rect.x + 4f, rect.y, 8f, 8f),
            viralCircleMaskTexture, ScaleMode.StretchToFill, true);
        GUI.DrawTexture(new Rect(rect.x + 1f, rect.y + 8f, 14f, 11f),
            viralCircleMaskTexture, ScaleMode.StretchToFill, true);
        GUI.color = new Color(.91f, .72f, 1f);
        GUI.DrawTexture(new Rect(rect.x + 14f, rect.y + 2f, 7f, 7f),
            viralCircleMaskTexture, ScaleMode.StretchToFill, true);
        GUI.DrawTexture(new Rect(rect.x + 11f, rect.y + 9f, 12f, 10f),
            viralCircleMaskTexture, ScaleMode.StretchToFill, true);
        GUI.color = Color.white;
    }

    private int CurrentViralAudienceCount()
    {
        if (viralChallengePhase == ViralChallengePhase.Live)
            return Mathf.Max(0, viralViewers);
        if (viralChallengePhase == ViralChallengePhase.Results)
            return Mathf.Max(0, viralChallengeRecord.peakViewers);
        return PredictViralAudienceCount();
    }

    private int PredictViralAudienceCount()
    {
        var audience = Mathf.Max(480, 620 + fans * 7 +
            internetTraffic / 26);
        var songHeat = ChallengeSongPopularity(viralSelectedSong);
        var archiveScore = viralSelectedSong >= 0 &&
                           viralSelectedSong < completedTaskScores.Length
            ? completedTaskScores[viralSelectedSong] : 0;
        audience += Mathf.Max(songHeat / 18,
            archiveScore * 18 + Mathf.Max(0, viralSelectedSong) * 83);
        for (var slot = 0; slot < viralSelectedActions.Length; slot++)
        {
            var action = viralSelectedActions[slot];
            if (action < 0) continue;
            var result = EvaluateViralAction(viralSelectedSong, action,
                slot > 0 ? viralSelectedActions[slot - 1] : -1);
            switch (result)
            {
                case ViralActionResult.Cool:
                    audience += 420 + songHeat / 24 + slot * 170;
                    break;
                case ViralActionResult.Meme:
                    audience += 1100 + songHeat / 12 + slot * 520;
                    break;
                default:
                    audience = Mathf.Max(120,
                        audience - 160 - slot * 90);
                    break;
            }
        }
        if (viralSelectedActions[2] >= 0)
        {
            var combo = ActiveViralCombo();
            if (combo != null)
                audience += combo.result == "MEME" ? 5200 : 3100;
        }
        return Mathf.Max(0, audience);
    }

    private void DrawViralRoom(Rect rect, bool live)
    {
        var roomTexture = viralChallengeRoomTexture != null
            ? viralChallengeRoomTexture
            : internetStudioTexture;
        if (roomTexture != null)
        {
            GUI.color = live
                ? new Color(1f, .94f, 1f, 1f)
                : new Color(.88f, .82f, .92f, 1f);
            GUI.DrawTexture(rect, roomTexture, ScaleMode.ScaleAndCrop);
        }
        GUI.color = new Color(.015f, .010f, .025f, live ? .08f : .14f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = Color.white;
        if (!live)
        {
            DrawViralPerformer(new Rect(rect.center.x - 150f,
                rect.y + 104f, 136f, 218f), true);
            DrawViralPerformer(new Rect(rect.center.x + 28f,
                rect.y + 96f, 140f, 226f), false);
            DrawViralPhoneRig(new Rect(rect.center.x - 112f,
                rect.yMax - 142f, 224f, 134f));
        }
    }

    private void DrawViralPerformers(Rect live)
    {
        var elapsed = Time.unscaledTime - viralActionStartedAt;
        var bounce = Mathf.Sin(elapsed * 8.2f) * 7f;
        var currentAction = viralLiveActionIndex >= 0 &&
                            viralLiveActionIndex < viralSelectedActions.Length
            ? viralSelectedActions[viralLiveActionIndex]
            : -1;
        var sway = currentAction == 2 ? Mathf.Min(1f, elapsed / 1.4f) * 56f :
            currentAction == 5 ? Mathf.Sin(elapsed * 2.4f) * 28f :
            currentAction == 6 ? Mathf.Sin(elapsed * 4f) * 18f : 0f;
        var player = new Rect(live.center.x - 250f + sway,
            live.y + 150f + (currentAction == 2 ? elapsed * 24f : bounce),
            210f, 310f);
        var influencer = new Rect(live.center.x + 42f - sway * .25f,
            live.y + 142f - bounce * .6f, 210f, 318f);
        DrawViralPerformer(player, true);
        DrawViralPerformer(influencer, false);
        DrawViralPhoneRig(new Rect(live.center.x - 64f,
            live.yMax - 238f, 128f, 214f));

        if (currentAction >= 0)
        {
            var actionStyle = new GUIStyle(titleStyle)
            {
                fontSize = 24,
                alignment = TextAnchor.MiddleCenter
            };
            GUI.color = viralCurrentActionResult == ViralActionResult.Meme
                ? beatRose : viralCurrentActionResult == ViralActionResult.Cool
                    ? acid : beatLavender;
            GUI.Label(new Rect(live.center.x - 210f, live.y + 76f,
                420f, 46f),
                $"ACTION {viralLiveActionIndex + 1} // " +
                ViralActionName(currentAction), actionStyle);
            GUI.color = Color.white;
        }
        if (Time.unscaledTime < viralMomentUntil)
        {
            var combo = ActiveViralCombo();
            var pulse = .78f + Mathf.Sin(Time.unscaledTime * 15f) * .22f;
            GUI.color = new Color(beatRose.r, beatRose.g, beatRose.b, pulse);
            GUI.DrawTexture(new Rect(live.center.x - 250f, live.y + 116f,
                500f, 50f), whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(live.center.x - 250f, live.y + 116f,
                500f, 50f),
                "🔥 VIRAL MOMENT! // " +
                (combo == null ? "COMBO" : SettingsText(combo.zh, combo.en)),
                titleStyle);
        }
    }

    private void DrawViralPerformer(Rect rect, bool player)
    {
        var sheet = player ? dissPlayerFramesTexture :
            viralInfluencerFramesTexture != null
                ? viralInfluencerFramesTexture : dissOpponentFramesTexture;
        if (sheet != null)
        {
            var frame = player
                ? Mathf.FloorToInt((Time.unscaledTime * 5f) % 4f)
                : viralChallengePhase == ViralChallengePhase.Setup ||
                  viralLiveActionIndex < 0
                    ? 0
                    : Mathf.Abs(viralSelectedActions[
                        Mathf.Clamp(viralLiveActionIndex, 0, 2)]) % 4;
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(rect, sheet,
                new Rect(frame * .25f, 0f, .25f, 1f), true);
            GUI.color = Color.white;
            return;
        }
        DrawDissAvatar(rect, player);
    }

    private void DrawViralPhoneRig(Rect rect)
    {
        var body = new Rect(rect.x, rect.y, rect.width, rect.height * .61f);
        GUI.color = new Color(.010f, .009f, .014f, .98f);
        GUI.DrawTexture(body, whiteTexture);
        GUI.color = new Color(.23f, .19f, .28f, .96f);
        GUI.DrawTexture(new Rect(body.x + 3f, body.y + 3f,
            body.width - 6f, 2f), whiteTexture);
        var screen = new Rect(body.x + 12f, body.y + 8f,
            body.width - 36f, body.height - 16f);
        var roomTexture = viralChallengeRoomTexture != null
            ? viralChallengeRoomTexture
            : internetStudioTexture;
        if (roomTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(screen, roomTexture,
                ScaleMode.ScaleAndCrop);
        }
        GUI.color = new Color(.010f, .008f, .018f, .28f);
        GUI.DrawTexture(screen, whiteTexture);
        if (dissPlayerFramesTexture != null)
        {
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(new Rect(screen.x + 34f,
                    screen.y + 7f, 42f, screen.height - 8f),
                dissPlayerFramesTexture, new Rect(0f, 0f, .25f, 1f), true);
        }
        var influencerSheet = viralInfluencerFramesTexture != null
            ? viralInfluencerFramesTexture : dissOpponentFramesTexture;
        if (influencerSheet != null)
        {
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(new Rect(screen.x + 102f,
                    screen.y + 5f, 44f, screen.height - 6f),
                influencerSheet, new Rect(0f, 0f, .25f, 1f), true);
        }
        GUI.color = beatRose;
        GUI.DrawTexture(new Rect(screen.x + 4f, screen.y + 4f,
            34f, 3f), whiteTexture);
        GUI.color = warning;
        GUI.DrawTexture(new Rect(body.xMax - 19f, body.center.y - 5f,
            10f, 10f),
            whiteTexture);
        GUI.color = new Color(.07f, .06f, .09f);
        GUI.DrawTexture(new Rect(rect.center.x - 5f,
            body.yMax, 10f, rect.height * .31f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.center.x - rect.width * .28f,
            rect.yMax - 6f, rect.width * .56f, 6f), whiteTexture);
        GUI.color = Color.white;
    }

    private void DrawViralLiveDanmaku(Rect live)
    {
        var style = new GUIStyle(subtitleStyle)
        {
            fontSize = 15,
            alignment = TextAnchor.MiddleLeft,
            fontStyle = FontStyle.Bold
        };
        foreach (var item in viralDanmaku)
        {
            var alpha = Mathf.Clamp01(1f -
                (Time.unscaledTime - item.bornAt - 4.5f) / 1.5f);
            GUI.color = new Color(item.color.r, item.color.g,
                item.color.b, alpha);
            var width = Mathf.Clamp(style.CalcSize(new GUIContent(item.text)).x +
                                    18f, 68f, 250f);
            GUI.Label(new Rect(item.x, item.y, width, 28f), item.text, style);
        }
        GUI.color = Color.white;
    }

    private void DrawViralLiveHud(Rect live)
    {
        var hud = new Rect(live.x + 24f, live.yMax - 86f,
            live.width - 48f, 62f);
        DrawViralPanel(hud, new Color(.018f, .014f, .028f, .93f),
            new Color(.17f, .12f, .23f));
        GUI.Label(new Rect(hud.x + 14f, hud.y + 9f, 72f, 22f),
            "HYPE", phoneContactNameStyle);
        var bar = new Rect(hud.x + 86f, hud.y + 13f,
            hud.width - 164f, 16f);
        GUI.color = new Color(.09f, .07f, .12f);
        GUI.DrawTexture(bar, whiteTexture);
        GUI.color = viralHype >= 70f ? beatRose : beatLavender;
        GUI.DrawTexture(new Rect(bar.x, bar.y,
            bar.width * viralHype / 100f, bar.height), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(hud.xMax - 68f, hud.y + 8f, 54f, 24f),
            Mathf.RoundToInt(viralHype) + "%", phoneContactNameStyle);
        for (var slot = 0; slot < 3; slot++)
        {
            var active = slot == viralLiveActionIndex;
            var done = slot < viralLiveActionIndex;
            GUI.color = active ? acid : done ? beatIce : beatLavender;
            GUI.Label(new Rect(hud.x + 92f + slot * 244f,
                hud.y + 35f, 230f, 19f),
                $"{slot + 1}  {ViralActionName(viralSelectedActions[slot])}",
                phoneNavStyle);
        }
        GUI.color = Color.white;
    }

    private void DrawViralChallengeResults()
    {
        DrawViralChallengeHeader(false);
        var panel = new Rect(244f, 104f, 692f, 584f);
        DrawViralPanel(panel, new Color(.018f, .014f, .030f, .98f),
            viralChallengeRecord.challengeType == "MEME" ? beatRose :
            viralChallengeRecord.challengeType == "COOL" ? acid : beatLavender);
        var title = new GUIStyle(titleStyle)
        {
            fontSize = 30,
            alignment = TextAnchor.MiddleCenter
        };
        GUI.Label(new Rect(panel.x + 30f, panel.y + 24f,
            panel.width - 60f, 44f), "CHALLENGE RESULTS", title);
        GUI.color = viralChallengeRecord.challengeType == "MEME" ? beatRose :
            viralChallengeRecord.challengeType == "COOL" ? acid : beatLavender;
        GUI.Label(new Rect(panel.x + 30f, panel.y + 75f,
            panel.width - 60f, 42f), viralChallengeRecord.challengeType,
            title);
        GUI.color = Color.white;
        if (!string.IsNullOrEmpty(viralChallengeRecord.comboId))
        {
            var combo = ActiveViralCombo();
            GUI.Label(new Rect(panel.x + 30f, panel.y + 118f,
                panel.width - 60f, 28f),
                "🔥 " + (combo == null ? viralChallengeRecord.comboId :
                    SettingsText(combo.zh, combo.en)), subtitleStyle);
        }
        var peak = new Rect(panel.x + 54f, panel.y + 164f,
            panel.width - 108f, 108f);
        DrawViralPanel(peak, new Color(.040f, .030f, .056f),
            new Color(.20f, .13f, .28f));
        GUI.color = beatLavender;
        GUI.Label(new Rect(peak.x, peak.y + 10f, peak.width, 22f),
            SettingsText("最高同时观看", "PEAK VIEWERS"), phoneNavStyle);
        GUI.color = Color.white;
        var peakStyle = new GUIStyle(titleStyle)
        {
            fontSize = 39,
            alignment = TextAnchor.MiddleCenter
        };
        GUI.Label(new Rect(peak.x, peak.y + 30f, peak.width, 62f),
            ViralCompactNumber(viralChallengeRecord.peakViewers), peakStyle);

        var rowY = panel.y + 294f;
        DrawViralResultRow(panel.x + 54f, rowY, panel.width - 108f,
            SettingsText("互联网流量", "VIRAL"),
            "+" + ViralCompactNumber(viralChallengeRecord.viralGain), beatRose);
        DrawViralResultRow(panel.x + 54f, rowY + 50f, panel.width - 108f,
            SettingsText("粉丝", "FANS"),
            "+" + ViralCompactNumber(viralChallengeRecord.fansGain), beatIce);
        DrawViralResultRow(panel.x + 54f, rowY + 100f, panel.width - 108f,
            SettingsText("街头声望", "STREET CRED"),
            (viralChallengeRecord.streetCredGain >= 0 ? "+" : "") +
            viralChallengeRecord.streetCredGain,
            viralChallengeRecord.streetCredGain >= 0 ? acid : warning);

        var verdict = viralChallengeRecord.challengeType == "MEME"
            ? SettingsText("你失去了街头，但得到了互联网。",
                "YOU LOST THE STREETS, BUT GAINED THE INTERNET.")
            : viralChallengeRecord.challengeType == "COOL"
                ? SettingsText("街头认可了这次表演。",
                    "THE STREETS APPROVE.")
                : SettingsText("没人知道你到底想做什么。",
                    "NOBODY KNOWS WHAT YOU WERE TRYING TO DO.");
        GUI.color = beatLavender;
        GUI.Label(new Rect(panel.x + 54f, rowY + 158f,
            panel.width - 108f, 44f), verdict, subtitleStyle);
        GUI.color = Color.white;

        var again = new Rect(panel.x + 54f, panel.yMax - 62f, 270f, 44f);
        var back = new Rect(panel.xMax - 324f, panel.yMax - 62f, 270f, 44f);
        if (DrawViralButton(again,
                SettingsText("再设计一个", "DESIGN ANOTHER"), true, false) &&
            GUI.Button(again, GUIContent.none, GUIStyle.none))
        {
            viralChallengePhase = ViralChallengePhase.Setup;
            for (var slot = 0; slot < viralSelectedActions.Length; slot++)
                viralSelectedActions[slot] = -1;
            viralDanmaku.Clear();
        }
        if (DrawViralButton(back,
                SettingsText("返回互联网", "BACK TO INTERNET"), true, false) &&
            GUI.Button(back, GUIContent.none, GUIStyle.none))
            ExitViralChallenge();
    }

    private void DrawViralResultRow(float x, float y, float width,
        string label, string value, Color color)
    {
        var row = new Rect(x, y, width, 42f);
        DrawViralPanel(row, new Color(.035f, .029f, .050f),
            new Color(.10f, .08f, .14f));
        GUI.Label(new Rect(row.x + 14f, row.y + 5f,
            row.width - 120f, row.height - 10f), label, phoneContactNameStyle);
        var valueStyle = new GUIStyle(subtitleStyle)
        {
            fontSize = 19,
            alignment = TextAnchor.MiddleRight
        };
        GUI.color = color;
        GUI.Label(new Rect(row.x + row.width - 150f, row.y + 3f,
            132f, row.height - 6f), value, valueStyle);
        GUI.color = Color.white;
    }

    private void DrawViralPanel(Rect rect, Color fill, Color border)
    {
        GUI.color = border;
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = fill;
        GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f,
            rect.width - 4f, rect.height - 4f), whiteTexture);
        GUI.color = Color.white;
    }

    private bool DrawViralButton(Rect rect, string label, bool enabled,
        bool subtle)
    {
        var hovered = enabled && rect.Contains(Event.current.mousePosition);
        var color = !enabled ? new Color(.11f, .09f, .13f) :
            subtle ? hovered ? new Color(.15f, .11f, .19f) :
                new Color(.065f, .052f, .082f) :
            hovered ? new Color(.72f, .20f, .91f) :
                new Color(.52f, .10f, .76f);
        DrawViralPanel(rect, color,
            enabled ? (hovered ? beatRose : beatLavender) :
                new Color(.16f, .13f, .18f));
        var style = new GUIStyle(subtitleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = rect.height >= 42f ? 16 : 12,
            normal = { textColor = Color.white }
        };
        GUI.color = enabled ? Color.white : new Color(.40f, .37f, .43f);
        GUI.Label(rect, label, style);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return enabled;
    }
}
