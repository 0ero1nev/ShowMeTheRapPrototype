using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    // Prototype tuning lives here. The DSP clock and all target times are
    // derived from these values; no accumulated deltaTime is used.
    private const float BpmRhythmBpm = 140f;
    // Combat actions now land on every 140 BPM music beat; target times still
    // come from the same DSP clock as the background and hi-hat layers.
    private const float BpmRhythmCombatBeatMultiplier = 1f;
    private const float BpmRhythmJudgementWindow = .20f;
    // Visual approach speed only. Beat targets, input cadence and audio stay
    // locked to the 140 BPM DSP clock throughout the fight.
    private const float BpmRhythmScrollSpeedStart = 235f;
    private const float BpmRhythmScrollSpeedEnd = 360f;
    private const float BpmRhythmScrollSpeedRampSeconds = 12f;
    private const int BpmRhythmBeatsPerRound = 8;
    private const double BpmRhythmIntroSeconds = 5d;
    // At 235 px/s the first tile needs roughly this long to travel from the
    // right edge of the lane to the judgement line. Keep that travel entirely
    // after the controls countdown, not hidden behind it.
    private const double BpmRhythmApproachSeconds = 3.5d;
    private const double BpmRhythmAttackAnimationDuration = .34d;
    private const double BpmRhythmDodgeAnimationDuration = .34d;
    private const double BpmRhythmEnemyAttackDuration = .38d;
    private const double BpmRhythmEnemyTelegraphLead = .14d;
    private const int BpmRhythmPlayerMaxHealth = 100;
    private const int BpmRhythmEnemyMaxHealth = 200;
    private const int BpmRhythmAttackDamage = 10;
    private const int BpmRhythmEnemyDamage = 15;
    private const int BpmRhythmWinStreetReputation = 10;
    private const int BpmRhythmLossStreetReputation = -5;
    private const byte BpmRhythmPending = 0;
    private const byte BpmRhythmSuccess = 1;
    private const byte BpmRhythmFailure = 2;

    private static readonly bool[][] BpmRhythmPatterns =
    {
        // A: Attack / Dodge / Attack / Attack / Dodge / Attack / Dodge / Attack
        new[] { true, false, true, true, false, true, false, true },
        // B: Attack / Attack / Dodge / Attack / Attack / Dodge / Attack / Dodge
        new[] { true, true, false, true, true, false, true, false }
    };

    // The authored sheets have slightly uneven frame widths. These are the
    // actual pixel boundaries, not five equal 20% slices; equal slicing cuts
    // across the cap and limbs during the enemy's attack and hit reaction.
    private static readonly int[] BpmRhythmEnemyCombatFrameEdges =
        { 0, 400, 816, 1208, 1620, 1983 };
    // Hit poses overlap slightly in the authored sheet: the large recoil
    // pose's left hand/red aura begins before the previous cell ends. Keep
    // independent source ranges instead of shared edges so that pose is not
    // clipped on its left side.
    private static readonly int[] BpmRhythmEnemyHitFrameStarts =
        { 0, 382, 770, 1248, 1618 };
    private static readonly int[] BpmRhythmEnemyHitFrameEnds =
        { 382, 775, 1250, 1618, 1983 };

    private sealed class BpmRhythmRoundState
    {
        public int patternIndex;
        public readonly byte[] beatResults = new byte[BpmRhythmBeatsPerRound];
        public bool offBeatInput;
        public bool finalised;
        public bool succeeded;
    }

    private bool bpmRhythmPrototypeOpen;
    private double bpmRhythmIntroEndDspTime;
    private double bpmRhythmMusicStartDspTime;
    private double bpmRhythmSongStartDspTime;
    private int bpmRhythmLastScheduledBeat;
    private int bpmRhythmLastReportedRound = -1;
    private string bpmRhythmFeedback = "";
    private double bpmRhythmFeedbackUntil;
    private bool bpmRhythmFeedbackPositive;
    private int bpmRhythmPlayerHealth = BpmRhythmPlayerMaxHealth;
    private int bpmRhythmEnemyHealth = BpmRhythmEnemyMaxHealth;
    private bool bpmRhythmBattleOver;
    private bool bpmRhythmPlayerWon;
    private int bpmRhythmStreetReputationDelta;
    private float bpmRhythmResultAvailableAt;
    private double bpmRhythmBattleEndSongTime;
    private double bpmRhythmAttackAnimationStart = double.NegativeInfinity;
    private double bpmRhythmDodgeAnimationStart = double.NegativeInfinity;
    private double bpmRhythmPlayerHitAnimationStart =
        double.NegativeInfinity;
    private int bpmRhythmDodgeDirection = 1;
    private List<BpmRhythmRoundState> bpmRhythmRounds =
        new List<BpmRhythmRoundState>();
    private AudioSource[] bpmRhythmTickSources;
    private AudioClip bpmRhythmTickClip;
    private AudioSource bpmRhythmAttackSource;
    private AudioSource bpmRhythmAttack808Source;
    private AudioSource bpmRhythmDodgeSource;
    private AudioSource bpmRhythmDodgePercSource;
    private AudioSource bpmRhythmDodgeWhooshSource;
    private AudioSource bpmRhythmBackgroundSource;
    private AudioClip bpmRhythmAttackClip;
    private AudioClip bpmRhythmAttack808Clip;
    private AudioClip bpmRhythmDodgeClip;
    private AudioClip bpmRhythmDodgePercClip;
    private AudioClip bpmRhythmCombatWhooshClip;
    private AudioClip bpmRhythmBackgroundClip;
    private Texture2D bpmRhythmArenaTexture;
    private Texture2D bpmRhythmOpponentTexture;
    private Texture2D bpmRhythmOpponentHitTexture;
    private Texture2D bpmRhythmPlayerPunchTexture;

    private static double BpmRhythmBeatDuration
    {
        get
        {
            return 60d / BpmRhythmBpm *
                   BpmRhythmCombatBeatMultiplier;
        }
    }

    private static double BpmRhythmRoundDuration
    {
        get { return BpmRhythmBeatDuration * BpmRhythmBeatsPerRound; }
    }

    private void StartBpmRhythmPrototype()
    {
        bpmRhythmPrototypeOpen = true;
        settingsOpen = false;
        titleNewGameConfirm = false;
        ResetBpmRhythmSession();
    }

    private void DrawBpmRhythmDebugLauncher(bool studioPlacement = false)
    {
        var rect = studioPlacement
            ? new Rect(816f, 88f, 220f, 48f)
            : new Rect(925f, 28f, 225f, 48f);
        var hovered = rect.Contains(Event.current.mousePosition);
        DrawTitleCutPanel(rect, hovered
            ? new Color(.78f, .10f, .30f, .98f)
            : new Color(.055f, .018f, .075f, .97f));
        DrawTitlePixelRect(new Rect(rect.x + 10f, rect.y,
            rect.width - 20f, 3f), hovered ? acid : beatRose);

        var style = new GUIStyle(phoneButtonLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 17,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(6, 6, 0, 0)
        };
        style.normal.textColor = hovered ? Color.white : acid;
        GUI.color = Color.white;
        GUI.Label(rect, SettingsText("节奏战斗", "RHYTHM BATTLE"), style);
        if (hovered) UseHandCursor(rect);
        if (UiButton(rect, GUIContent.none, GUIStyle.none))
            StartBpmRhythmPrototype();
        GUI.color = Color.white;
    }

    private void ResetBpmRhythmSession()
    {
        StopBpmRhythmTickSources();
        if (bpmRhythmRounds == null)
            bpmRhythmRounds = new List<BpmRhythmRoundState>();
        else
            bpmRhythmRounds.Clear();
        bpmRhythmLastReportedRound = -1;
        bpmRhythmPlayerHealth = BpmRhythmPlayerMaxHealth;
        bpmRhythmEnemyHealth = BpmRhythmEnemyMaxHealth;
        bpmRhythmBattleOver = false;
        bpmRhythmPlayerWon = false;
        bpmRhythmStreetReputationDelta = 0;
        bpmRhythmResultAvailableAt = 0f;
        bpmRhythmBattleEndSongTime = 0d;
        bpmRhythmAttackAnimationStart = double.NegativeInfinity;
        bpmRhythmDodgeAnimationStart = double.NegativeInfinity;
        bpmRhythmPlayerHitAnimationStart = double.NegativeInfinity;
        bpmRhythmDodgeDirection = 1;
        bpmRhythmFeedback = SettingsText("准备", "GET READY");
        bpmRhythmFeedbackPositive = true;
        // AudioSettings.dspTime is the rhythm clock. AudioListener.pause must
        // remain false because Unity freezes DSP time while the listener is
        // globally paused.
        AudioListener.pause = false;

        EnsureBpmRhythmRound(2);
        EnsureBpmRhythmAudio();
        EnsureBpmRhythmCombatVisuals();
        if (lobbyBgmSource != null) lobbyBgmSource.Stop();

        var dspNow = AudioSettings.dspTime;
        // Start the Rage background immediately on entry, including during
        // the controls countdown. The combat downbeat is snapped to the same
        // 140 BPM DSP grid after the countdown and visual approach, so early
        // BGM playback never introduces timing drift.
        bpmRhythmMusicStartDspTime = dspNow + .03d;
        bpmRhythmIntroEndDspTime = dspNow + BpmRhythmIntroSeconds;
        var earliestCombatStart = bpmRhythmIntroEndDspTime +
                                  BpmRhythmApproachSeconds;
        var musicBeatsToCombat = Math.Ceiling(
            (earliestCombatStart - bpmRhythmMusicStartDspTime) /
            BpmRhythmBeatDuration);
        bpmRhythmSongStartDspTime = bpmRhythmMusicStartDspTime +
                                    musicBeatsToCombat *
                                    BpmRhythmBeatDuration;
        bpmRhythmFeedbackUntil = bpmRhythmSongStartDspTime;
        bpmRhythmLastScheduledBeat = -1;
        ScheduleBpmRhythmBackground();
        ScheduleBpmRhythmTicks();
    }

    private void ExitBpmRhythmPrototype()
    {
        bpmRhythmPrototypeOpen = false;
        StopBpmRhythmTickSources();
        if (titleScreenOpen)
            StartTitleScreenMusicImmediately();
    }

    private void UpdateBpmRhythmPrototype()
    {
        // Also repairs an already-open prototype after a script hot reload
        // from the earlier implementation that paused the global listener.
        if (AudioListener.pause) AudioListener.pause = false;
        if (bpmRhythmRounds == null)
            ResetBpmRhythmSession();

        if (bpmRhythmBattleOver)
        {
            if (Time.unscaledTime >= bpmRhythmResultAvailableAt &&
                (Input.GetKeyDown(KeyCode.Escape) ||
                 Input.GetKeyDown(KeyCode.Return) ||
                 Input.GetKeyDown(KeyCode.Space)))
                ReturnFromBpmRhythmBattle();
            return;
        }
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            ExitBpmRhythmPrototype();
            return;
        }

        var songTime = AudioSettings.dspTime - bpmRhythmSongStartDspTime;
        var requiredRound = Mathf.Max(0,
            Mathf.FloorToInt((float)(Math.Max(0d, songTime) /
                                     BpmRhythmRoundDuration)) + 2);
        EnsureBpmRhythmRound(requiredRound);
        ResolveExpiredBpmRhythmBeats(songTime);
        if (bpmRhythmBattleOver) return;
        FinaliseBpmRhythmRounds(songTime);
        ScheduleBpmRhythmTicks();

        var attackInput = Input.GetMouseButtonDown(0);
        var dodgeInput = Input.GetMouseButtonDown(1);
        // The controls overlay is the only period where clicks are ignored.
        // Once it disappears, even an early/off-beat click must produce MISS
        // feedback instead of looking like the controls stopped working.
        if (AudioSettings.dspTime >= bpmRhythmIntroEndDspTime &&
            (attackInput || dodgeInput))
            JudgeBpmRhythmInput(songTime, attackInput, dodgeInput);
    }

    private void EnsureBpmRhythmRound(int roundIndex)
    {
        if (bpmRhythmRounds == null)
            ResetBpmRhythmSession();
        while (bpmRhythmRounds.Count <= roundIndex)
        {
            bpmRhythmRounds.Add(new BpmRhythmRoundState
            {
                // A → B → C → D, then repeat. All timing still comes from the
                // same round/beat DSP timeline.
                patternIndex = bpmRhythmRounds.Count % BpmRhythmPatterns.Length
            });
        }
    }

    private void JudgeBpmRhythmInput(double songTime, bool attackInput,
        bool dodgeInput)
    {
        var estimatedRound = Mathf.FloorToInt((float)(songTime /
            BpmRhythmRoundDuration));
        var bestRound = -1;
        var bestBeat = -1;
        var bestDistance = double.MaxValue;

        for (var round = Math.Max(0, estimatedRound - 1);
             round <= estimatedRound + 1; round++)
        {
            EnsureBpmRhythmRound(round);
            for (var beat = 0; beat < BpmRhythmBeatsPerRound; beat++)
            {
                var target = round * BpmRhythmRoundDuration +
                             beat * BpmRhythmBeatDuration;
                var distance = Math.Abs(songTime - target);
                if (distance <= BpmRhythmJudgementWindow &&
                    distance < bestDistance)
                {
                    bestDistance = distance;
                    bestRound = round;
                    bestBeat = beat;
                }
            }
        }

        if (bestRound < 0)
        {
            var activeRound = Mathf.Max(0, Mathf.FloorToInt((float)
                (songTime / BpmRhythmRoundDuration)));
            EnsureBpmRhythmRound(activeRound);
            // After Beat 4's window has closed, the previous round has
            // already been reported. Attribute stray input in the short gap
            // before the next downbeat to the upcoming round instead.
            if (bpmRhythmRounds[activeRound].finalised)
            {
                activeRound++;
                EnsureBpmRhythmRound(activeRound);
            }
            bpmRhythmRounds[activeRound].offBeatInput = true;
            SetBpmRhythmFeedback(SettingsText("MISS · 不在判定窗口",
                "MISS · OUTSIDE WINDOW"), false);
            return;
        }

        var state = bpmRhythmRounds[bestRound];
        var attackBeat = BpmRhythmPatterns[state.patternIndex][bestBeat];
        var correctInput = attackBeat
            ? attackInput && !dodgeInput
            : dodgeInput && !attackInput;
        var wasPending = state.beatResults[bestBeat] == BpmRhythmPending;
        if (wasPending && correctInput)
        {
            state.beatResults[bestBeat] = BpmRhythmSuccess;
            var targetSongTime = bestRound * BpmRhythmRoundDuration +
                                 bestBeat * BpmRhythmBeatDuration;
            PlayBpmRhythmCorrectHit(attackBeat, targetSongTime);
            if (attackBeat)
            {
                bpmRhythmEnemyHealth = Mathf.Max(0,
                    bpmRhythmEnemyHealth - BpmRhythmAttackDamage);
                if (bpmRhythmEnemyHealth == 0)
                    EndBpmRhythmBattle(true, songTime);
            }
            SetBpmRhythmFeedback(attackBeat ? "ATTACK" : "DODGE", true);
        }
        else
        {
            state.beatResults[bestBeat] = BpmRhythmFailure;
            if (wasPending && !attackBeat)
            {
                var targetSongTime = bestRound * BpmRhythmRoundDuration +
                                     bestBeat * BpmRhythmBeatDuration;
                TriggerBpmRhythmFailedDodgeVisual(targetSongTime);
            }
            SetBpmRhythmFeedback("MISS", false);
        }
    }

    private void ResolveExpiredBpmRhythmBeats(double songTime)
    {
        for (var round = 0; round < bpmRhythmRounds.Count; round++)
        {
            var state = bpmRhythmRounds[round];
            for (var beat = 0; beat < BpmRhythmBeatsPerRound; beat++)
            {
                if (state.beatResults[beat] != BpmRhythmPending) continue;
                var target = round * BpmRhythmRoundDuration +
                             beat * BpmRhythmBeatDuration;
                if (songTime <= target + BpmRhythmJudgementWindow) continue;
                // Both Attack and Dodge beats now require an explicit input.
                state.beatResults[beat] = BpmRhythmFailure;
                if (!BpmRhythmPatterns[state.patternIndex][beat])
                    TriggerBpmRhythmFailedDodgeVisual(target);
                SetBpmRhythmFeedback("MISS", false);
                if (bpmRhythmBattleOver) return;
            }
        }
    }

    private void FinaliseBpmRhythmRounds(double songTime)
    {
        for (var round = 0; round < bpmRhythmRounds.Count; round++)
        {
            var state = bpmRhythmRounds[round];
            if (state.finalised) continue;
            var finalWindowEnd = round * BpmRhythmRoundDuration +
                                 (BpmRhythmBeatsPerRound - 1d) *
                                 BpmRhythmBeatDuration +
                                 BpmRhythmJudgementWindow;
            if (songTime <= finalWindowEnd) continue;

            state.finalised = true;
            state.succeeded = !state.offBeatInput;
            for (var beat = 0; beat < BpmRhythmBeatsPerRound; beat++)
                state.succeeded &= state.beatResults[beat] == BpmRhythmSuccess;

            if (round >= bpmRhythmLastReportedRound)
            {
                bpmRhythmLastReportedRound = round;
                SetBpmRhythmFeedback(state.succeeded ? "SUCCESS" : "FAIL",
                    state.succeeded, .52d);
            }
        }
    }

    private void SetBpmRhythmFeedback(string message, bool positive,
        double duration = .42d)
    {
        bpmRhythmFeedback = message;
        bpmRhythmFeedbackPositive = positive;
        bpmRhythmFeedbackUntil = AudioSettings.dspTime + duration;
    }

    private void EnsureBpmRhythmAudio()
    {
        // A Unity hot reload can preserve this runtime array as an empty
        // collection. Treat that the same as an uninitialised pool; otherwise
        // the hi-hat scheduler divides by zero before input is read.
        if (bpmRhythmTickSources == null ||
            bpmRhythmTickSources.Length < 2)
        {
            bpmRhythmTickSources = new AudioSource[12];
        }
        for (var index = 0; index < bpmRhythmTickSources.Length; index++)
        {
            if (bpmRhythmTickSources[index] != null) continue;
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.volume = .14f;
            source.priority = 4;
            source.ignoreListenerPause = true;
            bpmRhythmTickSources[index] = source;
        }
        if (bpmRhythmAttackSource == null)
            bpmRhythmAttackSource = CreateBpmRhythmHitSource(.92f);
        if (bpmRhythmAttack808Source == null)
            bpmRhythmAttack808Source = CreateBpmRhythmHitSource(.72f);
        if (bpmRhythmDodgeSource == null)
            bpmRhythmDodgeSource = CreateBpmRhythmHitSource(.82f);
        if (bpmRhythmDodgePercSource == null)
            bpmRhythmDodgePercSource = CreateBpmRhythmHitSource(.48f);
        if (bpmRhythmDodgeWhooshSource == null)
            bpmRhythmDodgeWhooshSource = CreateBpmRhythmHitSource(.30f);
        if (bpmRhythmBackgroundSource == null)
        {
            bpmRhythmBackgroundSource = CreateBpmRhythmHitSource(.24f);
            bpmRhythmBackgroundSource.loop = true;
            bpmRhythmBackgroundSource.priority = 3;
        }

        if (bpmRhythmTickClip == null)
            bpmRhythmTickClip = Resources.Load<AudioClip>(
                "Audio/BpmRhythm/RageHiHat");
        if (bpmRhythmAttackClip == null)
            bpmRhythmAttackClip = Resources.Load<AudioClip>(
                "Audio/BpmRhythm/AttackKick");
        if (bpmRhythmAttack808Clip == null)
            bpmRhythmAttack808Clip = Resources.Load<AudioClip>(
                "Audio/BpmRhythm/Attack808");
        if (bpmRhythmDodgeClip == null)
            bpmRhythmDodgeClip = Resources.Load<AudioClip>(
                "Audio/BpmRhythm/DodgeSnare");
        if (bpmRhythmDodgePercClip == null)
            bpmRhythmDodgePercClip = Resources.Load<AudioClip>(
                "Audio/BpmRhythm/DodgePerc");
        if (bpmRhythmCombatWhooshClip == null)
            bpmRhythmCombatWhooshClip = Resources.Load<AudioClip>(
                "Audio/Viral/Splice/" +
                "ESM_FG2_FX_combat_one_shot_hit_whoosh_punch_02");
        if (bpmRhythmBackgroundClip == null)
            bpmRhythmBackgroundClip = Resources.Load<AudioClip>(
                "Audio/BpmRhythm/RageBackground140");
    }

    private AudioSource CreateBpmRhythmHitSource(float volume)
    {
        var source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = 0f;
        source.volume = volume;
        source.priority = 2;
        source.ignoreListenerPause = true;
        return source;
    }

    private void EnsureBpmRhythmCombatVisuals()
    {
        if (bpmRhythmArenaTexture == null ||
            bpmRhythmArenaTexture.name != "RageBattleArenaV1")
            bpmRhythmArenaTexture = Resources.Load<Texture2D>(
                "UI/BpmRhythm/RageBattleArenaV1");
        if (bpmRhythmOpponentTexture == null ||
            bpmRhythmOpponentTexture.name != "RustyKidCombatSpriteSheetV1")
            bpmRhythmOpponentTexture = Resources.Load<Texture2D>(
                "UI/BpmRhythm/RustyKidCombatSpriteSheetV1");
        if (bpmRhythmOpponentHitTexture == null ||
            bpmRhythmOpponentHitTexture.name !=
            "RustyKidHitReactionSpriteSheetV3")
            bpmRhythmOpponentHitTexture = Resources.Load<Texture2D>(
                "UI/BpmRhythm/RustyKidHitReactionSpriteSheetV3");
        if (bpmRhythmPlayerPunchTexture == null)
            bpmRhythmPlayerPunchTexture = Resources.Load<Texture2D>(
                "UI/BpmRhythm/PlayerPunchSpriteSheetV2");
    }

    private void PlayBpmRhythmCorrectHit(bool attack,
        double targetSongTime)
    {
        EnsureBpmRhythmAudio();
        var targetDspTime = bpmRhythmSongStartDspTime + targetSongTime;
        // Early hits wait for the exact beat. Late-but-valid hits cannot be
        // scheduled in the past, so play at the nearest safe DSP instant.
        var playAt = Math.Max(targetDspTime, AudioSettings.dspTime + .005d);
        if (attack)
        {
            var animationAt = Math.Max(targetDspTime - .065d,
                AudioSettings.dspTime + .005d);
            bpmRhythmAttackAnimationStart = animationAt;
            ScheduleBpmRhythmOneShot(bpmRhythmAttackSource,
                bpmRhythmAttackClip, playAt);
            ScheduleBpmRhythmOneShot(bpmRhythmAttack808Source,
                bpmRhythmAttack808Clip, playAt);
        }
        else
        {
            var whooshAt = Math.Max(targetDspTime - .045d,
                AudioSettings.dspTime + .005d);
            bpmRhythmDodgeAnimationStart = whooshAt;
            bpmRhythmDodgeDirection *= -1;
            ScheduleBpmRhythmOneShot(bpmRhythmDodgeWhooshSource,
                bpmRhythmCombatWhooshClip, whooshAt, 1.28f);
            ScheduleBpmRhythmOneShot(bpmRhythmDodgeSource,
                bpmRhythmDodgeClip, playAt);
            ScheduleBpmRhythmOneShot(bpmRhythmDodgePercSource,
                bpmRhythmDodgePercClip, playAt);
        }
    }

    private void TriggerBpmRhythmFailedDodgeVisual(double targetSongTime)
    {
        if (bpmRhythmBattleOver) return;
        var targetDspTime = bpmRhythmSongStartDspTime + targetSongTime;
        bpmRhythmPlayerHitAnimationStart = Math.Max(targetDspTime,
            AudioSettings.dspTime + .005d);
        bpmRhythmPlayerHealth = Mathf.Max(0,
            bpmRhythmPlayerHealth - BpmRhythmEnemyDamage);
        if (bpmRhythmPlayerHealth == 0)
            EndBpmRhythmBattle(false,
                AudioSettings.dspTime - bpmRhythmSongStartDspTime);
    }

    private void EndBpmRhythmBattle(bool playerWon, double songTime)
    {
        if (bpmRhythmBattleOver) return;
        bpmRhythmBattleOver = true;
        bpmRhythmPlayerWon = playerWon;
        bpmRhythmBattleEndSongTime = songTime;
        bpmRhythmResultAvailableAt = Time.unscaledTime + .7f;
        var previousReputation = streetReputation;
        streetReputation = Mathf.Clamp(streetReputation +
            (playerWon ? BpmRhythmWinStreetReputation :
                BpmRhythmLossStreetReputation), 0, 999);
        bpmRhythmStreetReputationDelta = streetReputation -
                                            previousReputation;
        SaveCareerProgress();
        // Stop the ongoing rhythm without cutting off the final attack or
        // player-hit one-shot that triggered the result.
        if (bpmRhythmTickSources != null)
            foreach (var source in bpmRhythmTickSources)
                if (source != null) source.Stop();
        if (bpmRhythmBackgroundSource != null)
            bpmRhythmBackgroundSource.Stop();
    }

    private void ReturnFromBpmRhythmBattle()
    {
        status = SettingsText(
            $"对抗结束 · 街头声望 {FormatSignedDissDelta(bpmRhythmStreetReputationDelta)}",
            $"BATTLE COMPLETE · STREET REP {FormatSignedDissDelta(bpmRhythmStreetReputationDelta)}");
        ExitBpmRhythmPrototype();
    }

    private static void ScheduleBpmRhythmOneShot(AudioSource source,
        AudioClip clip, double dspTime, float pitch = 1f)
    {
        if (source == null || clip == null) return;
        source.clip = clip;
        source.pitch = pitch;
        source.PlayScheduled(dspTime);
    }

    private void ScheduleBpmRhythmBackground()
    {
        if (bpmRhythmBackgroundSource == null ||
            bpmRhythmBackgroundClip == null) return;
        bpmRhythmBackgroundSource.Stop();
        bpmRhythmBackgroundSource.clip = bpmRhythmBackgroundClip;
        bpmRhythmBackgroundSource.pitch = 1f;
        bpmRhythmBackgroundSource.PlayScheduled(bpmRhythmMusicStartDspTime);
    }

    private void ScheduleBpmRhythmTicks()
    {
        if (bpmRhythmTickSources == null ||
            bpmRhythmTickSources.Length < 2)
            EnsureBpmRhythmAudio();
        if (bpmRhythmTickSources == null ||
            bpmRhythmTickSources.Length < 2 ||
            bpmRhythmTickClip == null) return;
        var dspNow = AudioSettings.dspTime;
        var horizon = dspNow + 1.1d;
        var hatStepDuration = 60d / BpmRhythmBpm * .5d;
        while (true)
        {
            var nextBeat = bpmRhythmLastScheduledBeat + 1;
            var scheduledTime = bpmRhythmSongStartDspTime +
                                nextBeat * hatStepDuration;
            if (scheduledTime > horizon) break;
            if (scheduledTime > dspNow + .02d)
            {
                var stepInBar = nextBeat % 16;
                var gap = stepInBar == 6 || stepInBar == 14;
                if (!gap)
                {
                    var source = bpmRhythmTickSources[(nextBeat * 2) %
                        bpmRhythmTickSources.Length];
                    source.clip = bpmRhythmTickClip;
                    source.volume = .10f + (nextBeat % 4 == 0 ? .07f :
                        nextBeat % 2 == 0 ? .035f : 0f);
                    source.pitch = .96f + (nextBeat % 5) * .022f;
                    source.PlayScheduled(scheduledTime);

                    // A short 1/16 double-hit adds occasional Rage/Drill roll
                    // beneath the independent half-time combat action grid.
                    if (stepInBar == 3 || stepInBar == 11)
                    {
                        var roll = bpmRhythmTickSources[(nextBeat * 2 + 1) %
                            bpmRhythmTickSources.Length];
                        roll.clip = bpmRhythmTickClip;
                        roll.volume = .085f;
                        roll.pitch = 1.08f;
                        roll.PlayScheduled(scheduledTime +
                            hatStepDuration * .5d);
                    }
                }
            }
            bpmRhythmLastScheduledBeat = nextBeat;
        }
    }

    private void StopBpmRhythmTickSources()
    {
        if (bpmRhythmTickSources != null)
            foreach (var source in bpmRhythmTickSources)
                if (source != null) source.Stop();
        if (bpmRhythmAttackSource != null) bpmRhythmAttackSource.Stop();
        if (bpmRhythmAttack808Source != null)
            bpmRhythmAttack808Source.Stop();
        if (bpmRhythmDodgeSource != null) bpmRhythmDodgeSource.Stop();
        if (bpmRhythmDodgePercSource != null)
            bpmRhythmDodgePercSource.Stop();
        if (bpmRhythmDodgeWhooshSource != null)
            bpmRhythmDodgeWhooshSource.Stop();
        if (bpmRhythmBackgroundSource != null)
            bpmRhythmBackgroundSource.Stop();
    }

    private void DisposeBpmRhythmPrototype()
    {
        StopBpmRhythmTickSources();
        // Drum clips are Resources assets owned by Unity, not runtime clips.
        bpmRhythmTickClip = null;
        bpmRhythmAttackClip = null;
        bpmRhythmAttack808Clip = null;
        bpmRhythmDodgeClip = null;
        bpmRhythmDodgePercClip = null;
        bpmRhythmCombatWhooshClip = null;
        bpmRhythmBackgroundClip = null;
        bpmRhythmOpponentTexture = null;
        bpmRhythmPlayerPunchTexture = null;
    }

    private void DrawBpmRhythmPrototype()
    {
        var oldMatrix = GUI.matrix;
        var scale = Mathf.Min(Screen.width / TitleCanvasWidth,
            Screen.height / TitleCanvasHeight);
        GUI.matrix = Matrix4x4.TRS(
            new Vector3((Screen.width - TitleCanvasWidth * scale) * .5f,
                (Screen.height - TitleCanvasHeight * scale) * .5f, 0f),
            Quaternion.identity, new Vector3(scale, scale, 1f));

        GUI.color = new Color(.008f, .006f, .018f, 1f);
        GUI.DrawTexture(new Rect(0f, 0f, TitleCanvasWidth,
            TitleCanvasHeight), whiteTexture);
        DrawBpmRhythmCombatScene();
        DrawBpmRhythmHeader();

        var songTime = bpmRhythmBattleOver
            ? bpmRhythmBattleEndSongTime
            : AudioSettings.dspTime - bpmRhythmSongStartDspTime;
        // The countdown is an actual hold: the lane remains at its initial
        // position until the overlay ends, then begins moving from the right.
        if (!bpmRhythmBattleOver &&
            AudioSettings.dspTime < bpmRhythmIntroEndDspTime)
            songTime = -BpmRhythmApproachSeconds;
        // Reveal the next pattern as soon as its early judgement window
        // opens, so an input at -0.20s never targets an unseen pattern.
        var focusRound = songTime < -BpmRhythmJudgementWindow ? 0 : Mathf.Max(0,
            Mathf.FloorToInt((float)((songTime + BpmRhythmJudgementWindow) /
                                     BpmRhythmRoundDuration)));
        EnsureBpmRhythmRound(focusRound + 1);
        DrawBpmRhythmPattern(focusRound, songTime);
        DrawBpmRhythmHealthBars();
        DrawBpmRhythmTimeline(songTime);
        if (AudioSettings.dspTime >= bpmRhythmIntroEndDspTime)
            DrawBpmRhythmStatus(songTime, focusRound);
        else
            DrawBpmRhythmInputIntro(bpmRhythmIntroEndDspTime -
                                    AudioSettings.dspTime);

        DrawBpmRhythmFullScreenHitGlow();
        GUI.matrix = oldMatrix;
    }

    private void DrawBpmRhythmCombatScene()
    {
        var dspNow = AudioSettings.dspTime;
        var attackProgress = BpmRhythmAnimationProgress(dspNow,
            bpmRhythmAttackAnimationStart, BpmRhythmAttackAnimationDuration);
        var dodgeProgress = BpmRhythmAnimationProgress(dspNow,
            bpmRhythmDodgeAnimationStart, BpmRhythmDodgeAnimationDuration);
        var songTime = dspNow - bpmRhythmSongStartDspTime;
        var enemyAttackProgress = bpmRhythmBattleOver ? -1f :
            BpmRhythmEnemyTimelineAttackProgress(songTime);
        var playerHitProgress = BpmRhythmAnimationProgress(dspNow,
            bpmRhythmPlayerHitAnimationStart,
            BpmRhythmDodgeAnimationDuration);
        var attackImpact = BpmRhythmAttackImpactCurve(attackProgress);

        var dodgeStrength = BpmRhythmDodgeCurve(dodgeProgress);
        var cameraOffset = bpmRhythmDodgeDirection * dodgeStrength * 168f;
        var cameraDrop = dodgeStrength * 30f;
        var cameraTilt = -bpmRhythmDodgeDirection * dodgeStrength * 7.2f;
        var cameraZoom = 1f + dodgeStrength * .065f;
        var hitStrength = BpmRhythmPlayerHitCurve(playerHitProgress);
        var hitShake = Mathf.Sin(playerHitProgress * 48f) * hitStrength * 13f;
        var attackShake = Mathf.Sin(attackProgress * 96f) * attackImpact * 9f;
        cameraOffset += hitShake + attackShake;
        cameraDrop += attackImpact * 5f;
        cameraTilt += hitShake * .13f + attackShake * .10f;
        cameraZoom += attackImpact * .035f;

        var scene = new Rect(44f, 300f, 1092f, 385f);
        GUI.color = new Color(.018f, .008f, .028f, .98f);
        GUI.DrawTexture(scene, whiteTexture);

        var previousMatrix = GUI.matrix;
        var pivot = new Vector3(600f, 470f, 0f);
        GUI.matrix = previousMatrix *
                     Matrix4x4.Translate(new Vector3(cameraOffset,
                         cameraDrop, 0f)) *
                     Matrix4x4.TRS(pivot,
                         Quaternion.Euler(0f, 0f, cameraTilt),
                         new Vector3(cameraZoom, cameraZoom, 1f)) *
                     Matrix4x4.Translate(-pivot);
        DrawBpmRhythmCombatArena();
        DrawBpmRhythmEnemy(enemyAttackProgress, attackProgress);
        GUI.matrix = previousMatrix;

        if (dodgeProgress >= 0f && dodgeProgress <= 1f)
            DrawBpmRhythmDodgeMotion(dodgeProgress, dodgeStrength);
        if (attackProgress >= 0f && attackProgress <= 1f)
            DrawBpmRhythmPlayerPunch(attackProgress);
        if (playerHitProgress >= 0f && playerHitProgress <= 1f)
            DrawBpmRhythmPlayerHit(playerHitProgress);
        GUI.color = Color.white;
    }

    private void DrawBpmRhythmCombatArena()
    {
        EnsureBpmRhythmCombatVisuals();
        if (bpmRhythmArenaTexture == null) return;

        // The image moves with the enemy under the existing dodge camera
        // transform. Extra width keeps the artwork covering the viewport at
        // the largest lateral dodge, while matching its aspect ratio.
        GUI.color = Color.white;
        GUI.DrawTexture(new Rect(-175f, 140f, 1530f, 683f),
            bpmRhythmArenaTexture, ScaleMode.ScaleAndCrop, true);
    }

    private void DrawBpmRhythmDodgeMotion(float progress, float strength)
    {
        if (strength <= 0f) return;
        var direction = bpmRhythmDodgeDirection;
        var leadingEdgeX = direction > 0 ? 44f : 1054f;
        GUI.color = new Color(.015f, .008f, .025f, strength * .48f);
        GUI.DrawTexture(new Rect(leadingEdgeX, 300f, 82f, 385f),
            whiteTexture);

        var streakColor = new Color(.72f, 1f, .14f, strength * .34f);
        var travel = BpmRhythmEaseOut(Mathf.Clamp01(progress / .30f));
        for (var index = 0; index < 6; index++)
        {
            var y = 342f + index * 54f;
            var length = 62f + index % 3 * 34f;
            var originX = direction > 0
                ? 110f + travel * 115f
                : 1070f - travel * 115f;
            var from = new Vector2(originX, y);
            var to = new Vector2(originX - direction * length,
                y + direction * 8f);
            DrawBpmRhythmLimb(from, to, 3f, streakColor);
        }

        GUI.color = new Color(.76f, .66f, .92f, strength * .20f);
        var sideX = direction > 0 ? 50f : 1124f;
        GUI.DrawTexture(new Rect(sideX, 318f, 8f, 345f), whiteTexture);
    }

    private void DrawBpmRhythmEnemy(float enemyAttackProgress,
        float playerAttackProgress)
    {
        var idle = Mathf.Sin((float)AudioSettings.dspTime * 2.4f) * 3f;
        var punch = BpmRhythmEnemyPunchCurve(enemyAttackProgress);
        var telegraph = BpmRhythmEnemyTelegraphCurve(enemyAttackProgress);
        var centerX = 600f;
        var bodyY = 252f + idle + telegraph * 10f;
        EnsureBpmRhythmCombatVisuals();

        var showingHit = bpmRhythmOpponentHitTexture != null &&
                         playerAttackProgress >= .14f &&
                         playerAttackProgress <= 1f;
        var texture = showingHit
            ? bpmRhythmOpponentHitTexture
            : bpmRhythmOpponentTexture;
        if (texture != null)
        {
            int frame;
            float bodyScale;
            if (showingHit)
            {
                frame = playerAttackProgress < .19f ? 0
                    : playerAttackProgress < .32f ? 1
                    : playerAttackProgress < .56f ? 2
                    : playerAttackProgress < .82f ? 3 : 4;
                bodyScale = 1f +
                    BpmRhythmAttackImpactCurve(playerAttackProgress) * .12f;
            }
            else
            {
                frame = enemyAttackProgress < 0f ? 0
                    : enemyAttackProgress < .30f ? 1
                    : enemyAttackProgress < .42f ? 2
                    : enemyAttackProgress < .60f ? 3 : 4;
                // The authored impact frame already contains the oversized
                // foreground fist, so scaling the whole sprite gives it an
                // additional first-person camera push without drawing a
                // second procedural arm on top.
                bodyScale = 1f + telegraph * .025f + punch * .18f;
            }

            const float baseWidth = 220f;
            const float baseHeight = 440f;
            var drawnWidth = baseWidth * bodyScale;
            if (showingHit)
            {
                // Preserve the wider silhouette of recoil poses instead of
                // squeezing every source frame into the idle-pose width.
                var sourceWidth = BpmRhythmEnemyHitFrameEnds[frame] -
                                  BpmRhythmEnemyHitFrameStarts[frame];
                drawnWidth *= sourceWidth / 382f;
            }
            var bodyRect = new Rect(centerX - drawnWidth * .5f,
                bodyY - (bodyScale - 1f) * 90f,
                drawnWidth, baseHeight * bodyScale);
            Rect source;
            if (showingHit)
            {
                var sourceStart = BpmRhythmEnemyHitFrameStarts[frame];
                source = new Rect(sourceStart / (float)texture.width, 0f,
                    (BpmRhythmEnemyHitFrameEnds[frame] - sourceStart) /
                    (float)texture.width, 1f);
            }
            else
            {
                source = new Rect(
                    BpmRhythmEnemyCombatFrameEdges[frame] /
                    (float)texture.width, 0f,
                    (BpmRhythmEnemyCombatFrameEdges[frame + 1] -
                     BpmRhythmEnemyCombatFrameEdges[frame]) /
                    (float)texture.width, 1f);
            }
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(bodyRect, texture,
                source, true);
        }
        else
        {
            GUI.color = new Color(.76f, .16f, .26f, .92f);
            GUI.DrawTexture(new Rect(centerX - 60f, bodyY, 120f, 250f),
                whiteTexture);
        }
    }

    private void DrawBpmRhythmPlayerPunch(float progress)
    {
        EnsureBpmRhythmCombatVisuals();
        if (bpmRhythmPlayerPunchTexture == null) return;

        // The generated sheet contains guard, wind-up, extension, impact and
        // recovery in five equal horizontal cells. Holding frame 3 preserves
        // the existing 65ms DSP-aligned impact freeze.
        if (progress < .07f) return;
        var frame = progress < .11f ? 0
            : progress < .15f ? 1
            : progress < .20f ? 2
            : progress < .39f ? 3 : 4;
        var source = new Rect(frame * .20f, 0f, .20f, 1f);
        var destination = new Rect(560f, 8f, 434f, 724f);
        GUI.color = Color.white;
        GUI.DrawTextureWithTexCoords(destination,
            bpmRhythmPlayerPunchTexture, source, true);
    }

    private void DrawBpmRhythmPixelFist(Vector2 center, float size,
        Color skin, Color outline)
    {
        var pixel = Mathf.Max(3f, Mathf.Round(size * .075f));
        GUI.color = outline;
        GUI.DrawTexture(new Rect(center.x - size * .46f,
            center.y - size * .42f, size * .92f, size * .82f), whiteTexture);
        GUI.DrawTexture(new Rect(center.x - size * .38f,
            center.y - size * .50f, size * .76f, size), whiteTexture);

        GUI.color = skin;
        GUI.DrawTexture(new Rect(center.x - size * .36f,
            center.y - size * .32f, size * .72f, size * .65f), whiteTexture);
        GUI.DrawTexture(new Rect(center.x - size * .29f,
            center.y - size * .40f, size * .58f, size * .78f), whiteTexture);

        // Four separated knuckles keep the silhouette readable when the fist
        // scales up close to the first-person camera.
        for (var index = 0; index < 4; index++)
        {
            var knuckleX = center.x - size * .36f +
                           index * size * .18f;
            GUI.color = outline;
            GUI.DrawTexture(new Rect(knuckleX, center.y - size * .45f,
                size * .17f, size * .18f), whiteTexture);
            GUI.color = Color.Lerp(skin, Color.white, .18f);
            GUI.DrawTexture(new Rect(knuckleX + pixel,
                center.y - size * .45f + pixel,
                size * .17f - pixel * 2f,
                size * .18f - pixel * 2f), whiteTexture);
        }

        GUI.color = new Color(outline.r, outline.g, outline.b, .55f);
        GUI.DrawTexture(new Rect(center.x - size * .30f,
            center.y + size * .21f, size * .60f, pixel), whiteTexture);
    }

    private void DrawBpmRhythmPlayerHit(float progress)
    {
        var strength = BpmRhythmPlayerHitCurve(progress);
        if (strength <= 0f) return;
        var center = new Vector2(600f, 455f);
        GUI.color = new Color(1f, .72f, .35f, strength * .82f);
        GUI.DrawTexture(new Rect(center.x - 145f, center.y - 6f, 290f, 12f),
            whiteTexture);
        GUI.DrawTexture(new Rect(center.x - 6f, center.y - 118f, 12f, 236f),
            whiteTexture);
        DrawBpmRhythmRotatedRect(new Rect(center.x - 125f,
                center.y - 5f, 250f, 10f), 42f, center,
            new Color(1f, .30f, .12f, strength * .72f));
        DrawBpmRhythmRotatedRect(new Rect(center.x - 125f,
                center.y - 5f, 250f, 10f), -42f, center,
            new Color(1f, .30f, .12f, strength * .72f));
    }

    private void DrawBpmRhythmFullScreenHitGlow()
    {
        var progress = BpmRhythmAnimationProgress(AudioSettings.dspTime,
            bpmRhythmPlayerHitAnimationStart,
            BpmRhythmDodgeAnimationDuration);
        var strength = BpmRhythmPlayerHitCurve(progress);
        if (strength <= 0f) return;

        // The arena artwork extends 100 logical pixels beyond each side of
        // the centered HUD canvas, so the flash must cover that visible area.
        const float left = -100f;
        const float right = TitleCanvasWidth + 100f;
        const float width = right - left;
        // Draw above the combat HUD so a failed dodge flashes the whole
        // player's view, while the translucent wash keeps cues readable.
        DrawTitlePixelRect(new Rect(left, 0f, width,
            TitleCanvasHeight),
            new Color(1f, .025f, .07f, strength * .28f));
        var edge = new Color(.94f, .005f, .055f, strength * .29f);
        DrawTitlePixelRect(new Rect(left, 0f, 132f, TitleCanvasHeight), edge);
        DrawTitlePixelRect(new Rect(right - 132f, 0f,
            132f, TitleCanvasHeight), edge);
        DrawTitlePixelRect(new Rect(left, 0f, width, 94f), edge);
        DrawTitlePixelRect(new Rect(left, TitleCanvasHeight - 114f,
            width, 114f), edge);
        var rim = new Color(1f, .11f, .17f, strength * .33f);
        DrawTitlePixelRect(new Rect(left, 0f, 27f, TitleCanvasHeight), rim);
        DrawTitlePixelRect(new Rect(right - 27f, 0f,
            27f, TitleCanvasHeight), rim);
        DrawTitlePixelRect(new Rect(left, 0f, width, 20f), rim);
        DrawTitlePixelRect(new Rect(left, TitleCanvasHeight - 24f,
            width, 24f), rim);
        GUI.color = Color.white;
    }

    private void DrawBpmRhythmLimb(Vector2 from, Vector2 to, float width,
        Color color)
    {
        var delta = to - from;
        var length = delta.magnitude;
        if (length <= .01f) return;
        var angle = Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg;
        var rect = new Rect(from.x, from.y - width * .5f, length, width);
        DrawBpmRhythmRotatedRect(rect, angle, from, color);
    }

    private void DrawBpmRhythmRotatedRect(Rect rect, float angle,
        Vector2 pivot, Color color)
    {
        var previousMatrix = GUI.matrix;
        var pivot3 = new Vector3(pivot.x, pivot.y, 0f);
        GUI.matrix = previousMatrix * Matrix4x4.TRS(pivot3,
            Quaternion.Euler(0f, 0f, angle), Vector3.one) *
            Matrix4x4.Translate(-pivot3);
        GUI.color = color;
        GUI.DrawTexture(rect, whiteTexture);
        GUI.matrix = previousMatrix;
    }

    private static float BpmRhythmAnimationProgress(double now,
        double start, double duration)
    {
        if (double.IsNegativeInfinity(start) || now < start) return -1f;
        return (float)((now - start) / duration);
    }

    private float BpmRhythmEnemyTimelineAttackProgress(double songTime)
    {
        var currentGlobalBeat = Mathf.FloorToInt((float)
            (songTime / BpmRhythmBeatDuration));
        for (var globalBeat = Math.Max(0, currentGlobalBeat - 1);
             globalBeat <= currentGlobalBeat + 2; globalBeat++)
        {
            var round = globalBeat / BpmRhythmBeatsPerRound;
            var beat = globalBeat % BpmRhythmBeatsPerRound;
            EnsureBpmRhythmRound(round);
            if (BpmRhythmPatterns[bpmRhythmRounds[round].patternIndex][beat])
                continue;
            var target = globalBeat * BpmRhythmBeatDuration;
            var progress = (float)((songTime -
                (target - BpmRhythmEnemyTelegraphLead)) /
                BpmRhythmEnemyAttackDuration);
            if (progress >= 0f && progress <= 1f) return progress;
        }
        return -1f;
    }

    private static float BpmRhythmDodgeCurve(float progress)
    {
        if (progress < 0f || progress > 1f) return 0f;
        if (progress < .20f)
            return BpmRhythmEaseOut(progress / .20f);
        if (progress < .58f) return 1f;
        return 1f - BpmRhythmEaseInOut((progress - .58f) / .42f);
    }

    private static float BpmRhythmEnemyPunchCurve(float progress)
    {
        if (progress < 0f || progress > 1f) return 0f;
        if (progress < .30f) return 0f;
        if (progress < .37f)
            return BpmRhythmEaseOut((progress - .30f) / .07f);
        if (progress < .53f) return 1f;
        return 1f - BpmRhythmEaseInOut((progress - .53f) / .47f);
    }

    private static float BpmRhythmEnemyTelegraphCurve(float progress)
    {
        if (progress < 0f || progress > 1f) return 0f;
        if (progress < .30f)
            return BpmRhythmEaseOut(progress / .30f);
        if (progress < .37f) return 1f;
        if (progress < .56f)
            return 1f - BpmRhythmEaseOut((progress - .37f) / .19f);
        return 0f;
    }

    private static float BpmRhythmAttackImpactCurve(float progress)
    {
        if (progress < .15f || progress > .39f) return 0f;
        if (progress < .20f)
            return BpmRhythmEaseOut((progress - .15f) / .05f);
        if (progress < .30f)
            return Mathf.Lerp(1f, .22f,
                BpmRhythmEaseOut((progress - .20f) / .10f));
        return .22f * (1f - BpmRhythmEaseInOut(
            (progress - .30f) / .09f));
    }

    private static float BpmRhythmPlayerHitCurve(float progress)
    {
        if (progress < 0f || progress > 1f) return 0f;
        if (progress < .18f)
            return BpmRhythmEaseOut(progress / .18f);
        return 1f - BpmRhythmEaseInOut((progress - .18f) / .82f);
    }

    private static float BpmRhythmEaseOut(float value)
    {
        value = Mathf.Clamp01(value);
        return 1f - Mathf.Pow(1f - value, 3f);
    }

    private static float BpmRhythmEaseInOut(float value)
    {
        value = Mathf.Clamp01(value);
        return value * value * (3f - 2f * value);
    }

    private void DrawBpmRhythmInputIntro(double remainingSeconds)
    {
        DrawTitlePixelRect(new Rect(0f, 0f, TitleCanvasWidth,
            TitleCanvasHeight), new Color(.005f, .003f, .012f, .58f));
        var panel = new Rect(245f, 194f, 690f, 380f);
        DrawTitleCutPanel(panel, new Color(.018f, .009f, .03f, .98f));
        DrawTitlePixelRect(new Rect(panel.x + 20f, panel.y + 1f,
            panel.width - 40f, 4f), new Color(1f, .19f, .40f));

        var title = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 32,
            fontStyle = FontStyle.Bold
        };
        title.normal.textColor = Color.white;
        GUI.color = Color.white;
        GUI.Label(new Rect(275f, 216f, 630f, 54f),
            SettingsText("操作说明", "CONTROLS"), title);

        var action = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 29,
            fontStyle = FontStyle.Bold
        };
        DrawTitlePixelRect(new Rect(286f, 300f, 38f, 38f),
            new Color(.95f, .15f, .34f));
        action.normal.textColor = new Color(1f, .40f, .56f);
        GUI.color = Color.white;
        GUI.Label(new Rect(344f, 290f, 550f, 58f),
            SettingsText("攻击 · 鼠标左键", "ATTACK · LEFT CLICK"), action);

        DrawTitlePixelRect(new Rect(286f, 384f, 38f, 38f),
            new Color(1f, .74f, .17f));
        action.normal.textColor = new Color(1f, .83f, .36f);
        GUI.color = Color.white;
        GUI.Label(new Rect(344f, 374f, 550f, 58f),
            SettingsText("闪避 · 鼠标右键", "DODGE · RIGHT CLICK"), action);

        var seconds = Math.Max(1, Mathf.CeilToInt((float)remainingSeconds));
        var countdown = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 27,
            fontStyle = FontStyle.Bold
        };
        countdown.normal.textColor = acid;
        GUI.Label(new Rect(275f, 479f, 630f, 56f),
            SettingsText(seconds + " 秒后开始",
                "STARTS IN " + seconds + "s"), countdown);
        GUI.color = Color.white;
    }

    private void DrawBpmRhythmHeader()
    {
        var heading = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = 36,
            fontStyle = FontStyle.Bold
        };
        GUI.color = Color.white;
        GUI.Label(new Rect(60f, 36f, 620f, 56f),
            SettingsText("节奏战斗", "RHYTHM BATTLE"),
            heading);
    }

    private void DrawBpmRhythmPattern(int roundIndex, double songTime)
    {
        var state = bpmRhythmRounds[roundIndex];
        var pattern = BpmRhythmPatterns[state.patternIndex];
        var labelStyle = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 21,
            fontStyle = FontStyle.Bold
        };
        GUI.Label(new Rect(60f, 124f, 1060f, 34f),
            "PATTERN " + (char)('A' + state.patternIndex) +
            "   ·   ROUND " + (roundIndex + 1), labelStyle);

        const float cardWidth = 112f;
        const float gap = 12f;
        const float startX = 100f;
        for (var beat = 0; beat < BpmRhythmBeatsPerRound; beat++)
        {
            var rect = new Rect(startX + beat * (cardWidth + gap), 205f,
                cardWidth, 112f);
            var target = roundIndex * BpmRhythmRoundDuration +
                         beat * BpmRhythmBeatDuration;
            var distance = Math.Abs(songTime - target);
            var active = distance <= BpmRhythmJudgementWindow;
            DrawBpmRhythmActionTile(rect, pattern[beat], active, false);
            var numberStyle = new GUIStyle(titleStyle)
            {
                alignment = TextAnchor.MiddleLeft,
                fontSize = 18,
                fontStyle = FontStyle.Bold
            };
            numberStyle.normal.textColor = pattern[beat]
                ? new Color(1f, .26f, .43f)
                : new Color(1f, .83f, .36f);
            GUI.color = Color.white;
            GUI.Label(new Rect(rect.x + 3f, rect.y - 25f, 35f, 25f),
                (beat + 1).ToString(), numberStyle);
            if (active) DrawBpmRhythmFocusCorners(rect);
        }
        GUI.color = Color.white;
    }

    private void DrawBpmRhythmHealthBars()
    {
        DrawBpmRhythmHealthBar(new Rect(60f, 120f, 368f, 40f),
            SettingsText("敌人 HP", "ENEMY HP"), bpmRhythmEnemyHealth,
            BpmRhythmEnemyMaxHealth, new Color(1f, .19f, .39f), false);
        DrawBpmRhythmHealthBar(new Rect(752f, 690f, 368f, 40f),
            SettingsText("玩家 HP", "PLAYER HP"), bpmRhythmPlayerHealth,
            BpmRhythmPlayerMaxHealth, new Color(.73f, .96f, .23f), true);
    }

    private void DrawBpmRhythmHealthBar(Rect rect, string label,
        int health, int maxHealth, Color fill, bool fillFromRight)
    {
        DrawTitleCutPanel(rect, new Color(.025f, .012f, .038f, .94f));
        var track = new Rect(rect.x + 7f, rect.y + 22f,
            rect.width - 14f, 12f);
        DrawTitlePixelRect(track, new Color(.22f, .14f, .24f, .95f));
        var fillWidth = track.width * Mathf.Clamp01(
            health / (float)maxHealth);
        if (fillWidth > 0f)
            DrawTitlePixelRect(new Rect(fillFromRight
                    ? track.xMax - fillWidth : track.x,
                track.y, fillWidth, track.height), fill);

        var style = new GUIStyle(phoneNavStyle)
        {
            alignment = fillFromRight ? TextAnchor.MiddleRight :
                TextAnchor.MiddleLeft,
            fontSize = 15,
            fontStyle = FontStyle.Bold
        };
        style.normal.textColor = Color.white;
        GUI.color = Color.white;
        GUI.Label(new Rect(rect.x + 8f, rect.y + 1f,
            rect.width - 16f, 19f),
            label + "  " + health + " / " + maxHealth, style);
    }

    private void DrawBpmRhythmTimeline(double songTime)
    {
        const float lineY = 430f;
        const float judgeX = 270f;
        var battleProgress = Mathf.Clamp01((float)(Math.Max(0d, songTime) /
            BpmRhythmScrollSpeedRampSeconds));
        var pixelsPerSecond = Mathf.Lerp(BpmRhythmScrollSpeedStart,
            BpmRhythmScrollSpeedEnd,
            Mathf.SmoothStep(0f, 1f, battleProgress));
        DrawTitlePixelRect(new Rect(80f, lineY - 10f, 1020f, 24f),
            new Color(.035f, .015f, .055f, .88f));
        DrawTitlePixelRect(new Rect(80f, lineY - 2f, 1020f, 5f),
            new Color(.78f, .57f, .78f, .48f));
        DrawTitlePixelRect(new Rect(80f, lineY, 1020f, 2f),
            new Color(1f, .88f, .93f, .58f));

        var firstGlobalBeat = Mathf.Max(0,
            Mathf.FloorToInt((float)(songTime / BpmRhythmBeatDuration)) - 1);
        for (var globalBeat = firstGlobalBeat;
             globalBeat < firstGlobalBeat + 9; globalBeat++)
        {
            var round = globalBeat / BpmRhythmBeatsPerRound;
            var beat = globalBeat % BpmRhythmBeatsPerRound;
            EnsureBpmRhythmRound(round);
            var target = globalBeat * BpmRhythmBeatDuration;
            var x = judgeX + (float)(target - songTime) * pixelsPerSecond;
            if (x < 55f || x > 1135f) continue;
            var attack = BpmRhythmPatterns[
                bpmRhythmRounds[round].patternIndex][beat];
            var active = Math.Abs(songTime - target) <=
                         BpmRhythmJudgementWindow;
            DrawBpmRhythmActionTile(new Rect(x - 27f, lineY - 27f,
                54f, 54f), attack, active, true);
            var beatStyle = new GUIStyle(titleStyle)
            {
                alignment = TextAnchor.UpperLeft,
                fontSize = 11,
                fontStyle = FontStyle.Bold
            };
            beatStyle.normal.textColor = new Color(.06f, .035f, .05f);
            GUI.color = Color.white;
            GUI.Label(new Rect(x - 22f, lineY - 24f, 18f, 16f),
                (beat + 1).ToString(), beatStyle);
        }

        // Draw the hit line last so it stays visible across moving blocks.
        DrawTitlePixelRect(new Rect(judgeX - 19f, lineY - 84f, 38f, 168f),
            new Color(1f, .05f, .31f, .10f));
        DrawTitlePixelRect(new Rect(judgeX - 9f, lineY - 84f, 18f, 168f),
            new Color(1f, .06f, .34f, .27f));
        DrawTitlePixelRect(new Rect(judgeX - 4f, lineY - 84f, 8f, 168f),
            new Color(1f, .14f, .41f, .90f));
        DrawTitlePixelRect(new Rect(judgeX - 1f, lineY - 84f, 2f, 168f),
            new Color(1f, .91f, .94f));
        var markerColor = new Color(1f, .22f, .46f);
        DrawBpmRhythmLimb(new Vector2(judgeX - 24f, lineY - 9f),
            new Vector2(judgeX - 13f, lineY), 4f, markerColor);
        DrawBpmRhythmLimb(new Vector2(judgeX - 24f, lineY + 9f),
            new Vector2(judgeX - 13f, lineY), 4f, markerColor);
        DrawBpmRhythmLimb(new Vector2(judgeX + 24f, lineY - 9f),
            new Vector2(judgeX + 13f, lineY), 4f, markerColor);
        DrawBpmRhythmLimb(new Vector2(judgeX + 24f, lineY + 9f),
            new Vector2(judgeX + 13f, lineY), 4f, markerColor);

        var nowStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 15,
            fontStyle = FontStyle.Bold
        };
        nowStyle.normal.textColor = new Color(1f, .35f, .56f);
        GUI.color = Color.white;
        GUI.Label(new Rect(judgeX - 78f, lineY + 88f, 156f, 28f),
            SettingsText("命中区", "HIT ZONE"), nowStyle);
    }

    private void DrawBpmRhythmActionTile(Rect rect, bool attack,
        bool active, bool moving)
    {
        var face = attack
            ? new Color(.93f, .13f, .31f)
            : new Color(1f, .72f, .17f);
        var edge = attack
            ? new Color(1f, .34f, .50f)
            : new Color(1f, .86f, .39f);
        var ink = new Color(.075f, .035f, .075f);
        var glow = new Color(edge.r, edge.g, edge.b,
            active ? .36f : .15f);
        DrawTitlePixelRect(new Rect(rect.x - 5f, rect.y - 5f,
            rect.width + 10f, rect.height + 10f), glow);
        DrawTitleCutPanel(new Rect(rect.x + 4f, rect.y + 5f,
            rect.width, rect.height),
            new Color(.015f, .008f, .025f, .92f));
        DrawTitleCutPanel(rect, active
            ? Color.Lerp(face, Color.white, .18f) : face);
        DrawTitlePixelRect(new Rect(rect.x + 8f, rect.y + 4f,
            rect.width - 16f, 3f), new Color(1f, .92f, .79f, .34f));
        DrawTitlePixelRect(new Rect(rect.x + 5f, rect.yMax - 7f,
            rect.width * .28f, 3f), ink);
        DrawTitlePixelRect(new Rect(rect.xMax - rect.width * .23f - 5f,
            rect.y + 11f, rect.width * .23f, 3f), ink);

        var iconSide = moving ? rect.width * .60f : rect.width * .48f;
        var icon = new Rect(rect.center.x - iconSide * .5f,
            rect.y + (moving ? 10f : 17f), iconSide, iconSide);
        if (attack)
            DrawBpmRhythmAttackIcon(icon, ink);
        else
            DrawBpmRhythmDodgeIcon(icon, ink);

        if (!moving)
        {
            var labelStyle = new GUIStyle(titleStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 14,
                fontStyle = FontStyle.Bold
            };
            labelStyle.normal.textColor = ink;
            GUI.color = Color.white;
            GUI.Label(new Rect(rect.x + 3f, rect.yMax - 33f,
                rect.width - 6f, 17f), attack ? "ATTACK" : "DODGE",
                labelStyle);
            labelStyle.fontSize = 11;
            GUI.Label(new Rect(rect.x + 3f, rect.yMax - 18f,
                rect.width - 6f, 15f), attack ? "LEFT CLICK" :
                "RIGHT CLICK", labelStyle);
        }
        GUI.color = Color.white;
    }

    private void DrawBpmRhythmAttackIcon(Rect rect, Color color)
    {
        var unit = rect.width / 12f;
        for (var finger = 0; finger < 4; finger++)
            DrawTitlePixelRect(new Rect(rect.x + (1f + finger * 2.5f) * unit,
                rect.y + (finger == 0 ? 1.7f : 1f) * unit,
                2.1f * unit, 4.7f * unit), color);
        DrawTitlePixelRect(new Rect(rect.x + 1.5f * unit,
            rect.y + 4.5f * unit, 9f * unit, 4.5f * unit), color);
        DrawTitlePixelRect(new Rect(rect.x + .3f * unit,
            rect.y + 5.2f * unit, 3.3f * unit, 3.4f * unit), color);
        DrawTitlePixelRect(new Rect(rect.x + 3f * unit,
            rect.y + 8.4f * unit, 6.5f * unit, 2.7f * unit), color);
    }

    private void DrawBpmRhythmDodgeIcon(Rect rect, Color color)
    {
        var unit = rect.width / 12f;
        // An open C-shaped path ending in a right-facing sidestep arrow.
        DrawTitlePixelRect(new Rect(rect.x + 3f * unit,
            rect.y + 1.4f * unit, 4.8f * unit, 1.4f * unit), color);
        DrawTitlePixelRect(new Rect(rect.x + 1.5f * unit,
            rect.y + 2.8f * unit, 1.5f * unit, 4f * unit), color);
        DrawTitlePixelRect(new Rect(rect.x + 3f * unit,
            rect.y + 6.7f * unit, 5f * unit, 1.4f * unit), color);
        DrawTitlePixelRect(new Rect(rect.x + 7.1f * unit,
            rect.y + 4.8f * unit, 1.5f * unit, 1.5f * unit), color);
        DrawTitlePixelRect(new Rect(rect.x + 8.5f * unit,
            rect.y + 6.2f * unit, 1.7f * unit, 1.6f * unit), color);
        DrawTitlePixelRect(new Rect(rect.x + 7.1f * unit,
            rect.y + 7.6f * unit, 1.5f * unit, 1.5f * unit), color);
    }

    private void DrawBpmRhythmFocusCorners(Rect rect)
    {
        var color = new Color(1f, .96f, .94f);
        const float extension = 5f;
        const float length = 18f;
        const float thickness = 3f;
        DrawTitlePixelRect(new Rect(rect.x - extension, rect.y - extension,
            length, thickness), color);
        DrawTitlePixelRect(new Rect(rect.x - extension, rect.y - extension,
            thickness, length), color);
        DrawTitlePixelRect(new Rect(rect.xMax + extension - length,
            rect.y - extension, length, thickness), color);
        DrawTitlePixelRect(new Rect(rect.xMax + extension - thickness,
            rect.y - extension, thickness, length), color);
        DrawTitlePixelRect(new Rect(rect.x - extension,
            rect.yMax + extension - thickness, length, thickness), color);
        DrawTitlePixelRect(new Rect(rect.x - extension,
            rect.yMax + extension - length, thickness, length), color);
        DrawTitlePixelRect(new Rect(rect.xMax + extension - length,
            rect.yMax + extension - thickness, length, thickness), color);
        DrawTitlePixelRect(new Rect(rect.xMax + extension - thickness,
            rect.yMax + extension - length, thickness, length), color);
    }

    private void DrawBpmRhythmStatus(double songTime, int focusRound)
    {
        var statusStyle = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 38,
            fontStyle = FontStyle.Bold
        };
        string message;
        Color color;
        if (bpmRhythmBattleOver)
        {
            color = bpmRhythmPlayerWon ? acid : warning;
            message = bpmRhythmPlayerWon
                ? SettingsText("胜利", "VICTORY")
                : SettingsText("失败", "DEFEAT");
            DrawTitleCutPanel(new Rect(340f, 505f, 500f, 225f),
                new Color(.018f, .009f, .03f, .90f));
            DrawTitlePixelRect(new Rect(359f, 506f, 462f, 4f), color);
        }
        else if (songTime < 0d)
        {
            message = SettingsText("准备  ", "GET READY  ") +
                      Math.Max(1, Mathf.CeilToInt((float)
                          (-songTime / BpmRhythmBeatDuration)));
            color = beatLavender;
        }
        else if (AudioSettings.dspTime < bpmRhythmFeedbackUntil)
        {
            message = bpmRhythmFeedback;
            color = bpmRhythmFeedbackPositive ? acid : warning;
        }
        else
        {
            var beatPosition = songTime / BpmRhythmBeatDuration;
            var nextBeat = Math.Ceiling(beatPosition);
            var seconds = Math.Max(0d,
                nextBeat * BpmRhythmBeatDuration - songTime);
            message = SettingsText("下一拍 ", "NEXT BEAT ") +
                      seconds.ToString("0.00") + "s";
            color = Color.white;
        }
        statusStyle.normal.textColor = color;
        GUI.color = Color.white;
        GUI.Label(new Rect(120f, 545f, 940f, 62f), message, statusStyle);

        if (bpmRhythmBattleOver)
        {
            var settlementStyle = new GUIStyle(bodyStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 18,
                fontStyle = FontStyle.Bold
            };
            settlementStyle.normal.textColor = Color.white;
            GUI.Label(new Rect(365f, 610f, 450f, 30f), SettingsText(
                $"街头声望 {FormatSignedDissDelta(bpmRhythmStreetReputationDelta)}  ·  当前 {streetReputation}",
                $"STREET REP {FormatSignedDissDelta(bpmRhythmStreetReputationDelta)}  ·  TOTAL {streetReputation}"),
                settlementStyle);

            var returnRect = new Rect(455f, 657f, 270f, 52f);
            var ready = Time.unscaledTime >= bpmRhythmResultAvailableAt;
            DrawTitleCutPanel(returnRect,
                new Color(color.r, color.g, color.b, ready ? .92f : .48f));
            var returnStyle = new GUIStyle(buttonStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 19,
                fontStyle = FontStyle.Bold
            };
            returnStyle.normal.textColor = new Color(.045f, .02f, .05f);
            GUI.Label(returnRect, SettingsText("返回主页面", "BACK TO STUDIO"),
                returnStyle);
            if (ready)
            {
                UseHandCursor(returnRect);
                if (UiButton(returnRect, GUIContent.none, GUIStyle.none))
                    ReturnFromBpmRhythmBattle();
            }
            GUI.color = Color.white;
            return;
        }

        var instructionStyle = new GUIStyle(bodyStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 18,
            wordWrap = true
        };
        instructionStyle.normal.textColor = new Color(.78f, .74f, .84f);
        GUI.Label(new Rect(140f, 620f, 900f, 58f),
            SettingsText("攻击：鼠标左键\n闪避：鼠标右键",
                "ATTACK: LEFT CLICK\nDODGE: RIGHT CLICK"),
            instructionStyle);
        GUI.color = Color.white;
    }
}
