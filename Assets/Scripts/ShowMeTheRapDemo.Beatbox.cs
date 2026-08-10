using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo : MonoBehaviour
{
    private struct BeatEvent
    {
        public int track; // 0=kick 1=snare 2=hat
        public float time;
    }

    private sealed class BeatAnalysisResult
    {
        public int kickCount;
        public int snareCount;
        public int hatCount;
        public float density;
        public float energy;
        public float backbeatScore;
        public float kickSyncopation;
        public bool repeatsSecondHalf;
        public string grooveStyle = "BALANCED";
        public string suggestion = "";
    }

    private sealed class BossComment
    {
        public string title = "";
        public string comment = "";
        public string advice = "";
    }

    private bool beatboxMode;
    private float beatPadStartTime;
    private int beatPadBpm = 90;
    private readonly List<BeatEvent> beatEvents = new List<BeatEvent>();
    private int beatPreviewHitCount;
    private int beatBossLastTrack = -1;
    private float beatBossPocket;
    private float beatPadInputLevel;
    private float beatBossFeedbackChangedAt;
    private string beatBossFeedback =
        "键盘上 J 是 Kick，K 是 Snare，L 是 Hi-Hat。先随便敲几下，找到你想要的节奏。\n" +
        "觉得对了，就按 RECORD DRUMS，把它录进来。";

    private AudioClip _kickClip;
    private AudioClip _snareClip;
    private AudioClip _hatClip;

    private void StartBeatboxRecording()
    {
        beatSource.Stop();
        beatSource.clip = null;
        for (var track = 0; track < 5; track++)
        for (var step = 0; step < 16; step++)
            pattern[track, step] = false;
        for (var step = 0; step < 16; step++)
            melodyPitches[step] = -1;
        RebuildBeat();

        beatboxMode = true;
        beatEvents.Clear();
        beatPadStartTime = Time.time;
        beatPadBpm = Mathf.Clamp(beatBpms[beatIndex], 60, 200);
        beatBossPocket = 0f;
        beatPadInputLevel = 0f;
        beatBossLastTrack = -1;
        SetBeatBossFeedback(SettingsText(
            "行，我听着。照刚才的感觉来。",
            "I'M LISTENING. PLAY IT THE WAY YOU JUST FELT IT."));
        status = SettingsText(
            "● 正在录制鼓点",
            "● RECORDING DRUMS");
    }

    private void StopBeatboxRecording()
    {
        if (!beatboxMode) return;
        beatboxMode = false;
        beatPadInputLevel = 0f;

        beatBpms[beatIndex] = beatPadBpm;
        ConvertEventsToPattern();
        RebuildBeat();
        beatSource.time = 0f;
        beatSource.Play();

        var result = AnalyzeBeat();
        var comment = BuildBossComment(result);
        SetBeatBossFeedback($"{comment.comment}\n{comment.advice}");
        status = SettingsText(
            $"鼓点已写入 16 格 · {comment.title}",
            $"DRUMS WRITTEN TO 16 STEPS · {result.grooveStyle}");
    }

    private void UpdateBeatPad()
    {
        beatPadInputLevel = Mathf.MoveTowards(beatPadInputLevel, 0f,
            Time.unscaledDeltaTime * 2.8f);
        if (showingPrologue || stage != Stage.Beat || phoneOpen || storeOpen ||
            settingsOpen || customMelodyRecorderOpen)
            return;

        HandleBeatPadKey(KeyCode.J, 0);
        HandleBeatPadKey(KeyCode.K, 1);
        HandleBeatPadKey(KeyCode.L, 2);
    }

    private void HandleBeatPadKey(KeyCode key, int track)
    {
        if (!Input.GetKeyDown(key)) return;

        beatBossLastTrack = track;
        PlayOneShot(track);
        if (beatboxMode)
        {
            beatPadInputLevel = track == 0 ? 1f : track == 1 ? .82f : .62f;
            var time = Time.time - beatPadStartTime;
            beatEvents.Add(new BeatEvent { track = track, time = time });
            beatBossPocket = CalculateBeatPadPocket();
            var feedback = BuildLiveRecordingFeedback();
            if (!string.IsNullOrEmpty(feedback))
                SetBeatBossFeedback(feedback);
            return;
        }

        beatPreviewHitCount++;
        if (beatPreviewHitCount == 1)
            SetBeatBossFeedback(SettingsText(
                "对，先听听这三种声音怎么搭在一起。",
                "GOOD. FIRST HEAR HOW THE THREE SOUNDS FIT TOGETHER."));
        else if (beatPreviewHitCount == 4)
            SetBeatBossFeedback(SettingsText(
                "差不多了。觉得顺了，就按 RECORD DRUMS，把这段录进来。",
                "WHEN IT FEELS RIGHT, PRESS RECORD DRUMS AND CAPTURE IT."));
    }

    private string BuildLiveRecordingFeedback()
    {
        var kick = 0;
        var snare = 0;
        var hat = 0;
        foreach (var beatEvent in beatEvents)
        {
            if (beatEvent.track == 0) kick++;
            else if (beatEvent.track == 1) snare++;
            else hat++;
        }

        if (beatEvents.Count < 4)
            return SettingsText(
                "继续，先把一小节的骨架说完整。",
                "KEEP GOING. GIVE ME THE WHOLE BAR." );
        if (kick == 0)
            return SettingsText(
                "上面有声音，下面还没重心。用 J 给我一颗 Kick。",
                "THE TOP IS MOVING, BUT IT NEEDS WEIGHT. GIVE ME A KICK ON J.");
        if (snare == 0)
            return SettingsText(
                "Kick 已经往前走了，再用 K 加一颗 Snare，让节奏有个回答。",
                "THE KICK IS MOVING. ADD A SNARE ON K SO THE RHYTHM ANSWERS BACK.");
        if (hat == 0 && beatEvents.Count >= 7)
            return SettingsText(
                "骨架站住了。用 L 加一点 Hi-Hat，把速度带出来。",
                "THE FRAME IS SOLID. ADD HI-HAT ON L TO BRING OUT THE MOTION.");
        if (beatEvents.Count >= 3)
        {
            var last = beatEvents[beatEvents.Count - 1].time;
            var previous = beatEvents[beatEvents.Count - 2].time;
            if (last - previous < .075f)
                return SettingsText(
                    "别把声音都挤在一起。留一点空，下一下才有重量。",
                    "DON'T CROWD EVERY HIT. LEAVE SPACE SO THE NEXT ONE HAS WEIGHT.");
        }
        if (beatBossPocket >= .78f)
            return SettingsText(
                "对，就在这个 Pocket 里。稳住，别突然抢拍。",
                "THAT'S THE POCKET. HOLD IT AND DON'T RUSH.");
        if (beatBossPocket >= .52f)
            return SettingsText(
                "开始像一段 Beat 了。下一下别追着上一下跑。",
                "IT'S STARTING TO FEEL LIKE A BEAT. DON'T CHASE THE LAST HIT.");
        return SettingsText(
            "我听见想法了。把每一下放得再果断一点。",
            "I HEAR THE IDEA. PLACE EACH HIT WITH MORE INTENT.");
    }

    private float CalculateBeatPadPocket()
    {
        if (beatEvents.Count < 3) return beatEvents.Count / 6f;

        var targetStep = 60f / Mathf.Max(60, beatPadBpm) / 4f;
        var quality = 0f;
        var comparisons = 0;
        for (var index = 1; index < beatEvents.Count; index++)
        {
            var interval = beatEvents[index].time - beatEvents[index - 1].time;
            if (interval <= .025f) continue;
            var steps = Mathf.Max(1, Mathf.RoundToInt(interval / targetStep));
            var snapped = steps * targetStep;
            var error = Mathf.Abs(interval - snapped) / targetStep;
            quality += 1f - Mathf.Clamp01(error / .48f);
            comparisons++;
        }
        return comparisons > 0 ? quality / comparisons : 0f;
    }

    private void PlayOneShot(int track)
    {
        var sample = track == 0 ? kitKick : track == 1 ? kitSnare : kitHat;
        if (sample == null || sample.Length < 32) return;
        var clip = track == 0 ? (_kickClip ??= MakeClip(kitKick))
                 : track == 1 ? (_snareClip ??= MakeClip(kitSnare))
                              : (_hatClip ??= MakeClip(kitHat));
        if (clip != null) padSource.PlayOneShot(clip, .85f);
    }

    private static AudioClip MakeClip(float[] mono)
    {
        var clip = AudioClip.Create("oneshot", mono.Length, 1,
            MicrophoneSampleRate, false);
        clip.SetData(mono, 0);
        return clip;
    }

    private void ConvertEventsToPattern()
    {
        for (var track = 0; track < 3; track++)
        for (var step = 0; step < 16; step++)
            pattern[track, step] = false;

        if (beatEvents.Count == 0) return;

        var firstTime = beatEvents[0].time;
        var lastTime = beatEvents[beatEvents.Count - 1].time;
        var span = lastTime - firstTime;
        if (span < .10f) span = 1f;

        foreach (var beatEvent in beatEvents)
        {
            var relative = beatEvent.time - firstTime;
            var step = Mathf.Clamp(
                Mathf.RoundToInt(relative / span * 15f), 0, 15);
            pattern[beatEvent.track, step] = true;
        }
    }

    private BeatAnalysisResult AnalyzeBeat()
    {
        var result = new BeatAnalysisResult();
        var kickOffGrid = 0;
        for (var step = 0; step < 16; step++)
        {
            if (pattern[0, step])
            {
                result.kickCount++;
                if (step % 4 != 0) kickOffGrid++;
            }
            if (pattern[1, step]) result.snareCount++;
            if (pattern[2, step]) result.hatCount++;
        }

        var total = result.kickCount + result.snareCount + result.hatCount;
        result.density = total / 48f;
        var kickActivity = Mathf.Clamp01(result.kickCount / 8f);
        var snareActivity = Mathf.Clamp01(result.snareCount / 4f);
        var hatActivity = Mathf.Clamp01(result.hatCount / 16f);
        var tempoEnergy = Mathf.InverseLerp(70f, 160f, beatBpms[beatIndex]);
        result.energy = kickActivity * .35f + snareActivity * .25f +
                        hatActivity * .25f + tempoEnergy * .15f;
        result.backbeatScore = ((pattern[1, 4] ? 1f : 0f) +
                                (pattern[1, 12] ? 1f : 0f)) * .5f;
        result.kickSyncopation = result.kickCount > 0
            ? kickOffGrid / (float)result.kickCount : 0f;
        result.repeatsSecondHalf = PatternHalvesRepeat();

        if (result.backbeatScore >= .75f && beatBpms[beatIndex] <= 115)
            result.grooveStyle = "BOOM BAP";
        else if (result.hatCount >= 10 && beatBpms[beatIndex] >= 120)
            result.grooveStyle = "TRAP";
        else if (result.kickSyncopation > .5f && result.kickCount >= 3)
            result.grooveStyle = "EXPERIMENTAL";

        result.suggestion = BuildBeatSuggestion(result);
        return result;
    }

    private bool PatternHalvesRepeat()
    {
        for (var track = 0; track < 3; track++)
        for (var step = 0; step < 8; step++)
            if (pattern[track, step] != pattern[track, step + 8])
                return false;
        return true;
    }

    private string BuildBeatSuggestion(BeatAnalysisResult result)
    {
        if (result.kickCount == 0)
            return SettingsText("加一颗 Kick，把重心压下来。",
                "ADD A KICK TO GIVE THE BEAT SOME WEIGHT.");
        if (result.snareCount == 0)
            return SettingsText("在第二拍或第四拍试一颗 Snare，让节奏有个回答。",
                "TRY A SNARE ON BEAT TWO OR FOUR SO THE RHYTHM ANSWERS BACK.");
        if (result.hatCount == 0)
            return SettingsText("加一点 Hi-Hat，把速度感带出来。",
                "ADD SOME HI-HAT TO BRING OUT THE MOTION.");
        if (result.density > .60f)
            return SettingsText("删掉几颗声音，给 Kick 和 Snare 留点空气。",
                "REMOVE A FEW HITS AND GIVE THE KICK AND SNARE SOME AIR.");
        if (result.repeatsSecondHalf)
            return SettingsText("后八格别完全照抄，最后四格换一颗 Kick。",
                "CHANGE ONE KICK IN THE LAST FOUR STEPS SO THE LOOP CAN TURN AROUND.");
        if (result.hatCount >= 8 && result.hatCount % 2 == 0)
            return SettingsText("Hi-Hat 很规整，可以在最后四格做一次变化。",
                "THE HI-HAT IS STEADY. TRY A SMALL CHANGE IN THE LAST FOUR STEPS.");
        return SettingsText("先别继续加。播放一遍，听听现在的留白。",
            "DON'T ADD MORE YET. PLAY IT BACK AND LISTEN TO THE SPACE.");
    }

    private BossComment BuildBossComment(BeatAnalysisResult result)
    {
        var comment = new BossComment
        {
            title = SettingsText("老板把循环听了两遍", "THE BOSS PLAYS THE LOOP TWICE")
        };

        if (result.kickCount + result.snareCount + result.hatCount == 0)
            comment.comment = SettingsText("现在还是空的，我还听不出方向。",
                "IT'S STILL EMPTY. I CAN'T HEAR A DIRECTION YET.");
        else if (result.grooveStyle == "BOOM BAP")
            comment.comment = SettingsText(
                "第二拍和第四拍的 Snare 很稳，这个鼓点有经典 Hip-Hop 的骨架。",
                "THE SNARE IS SOLID ON TWO AND FOUR. THIS HAS A CLASSIC HIP-HOP FRAME.");
        else if (result.grooveStyle == "TRAP")
            comment.comment = SettingsText(
                "高速 Hi-Hat 把速度感撑起来了，这个 Beat 已经有明显的 Trap 方向。",
                "THE FAST HI-HAT CARRIES THE MOTION. THIS BEAT IS LEANING INTO TRAP.");
        else if (result.grooveStyle == "EXPERIMENTAL")
            comment.comment = SettingsText(
                "Kick 没有走直线，这个错位挺有意思，节奏有自己的想法。",
                "THE KICK DOESN'T WALK A STRAIGHT LINE. THAT OFFSET GIVES IT A VOICE.");
        else if (result.energy < .38f)
            comment.comment = SettingsText(
                "这个鼓点留了不少空间，比较松弛，适合叙事型 Rap。",
                "THIS BEAT LEAVES ROOM. IT FEELS RELAXED AND SUITS STORYTELLING.");
        else if (result.energy >= .68f)
            comment.comment = SettingsText(
                "鼓的能量很直接，放在 Battle 或现场里会比较有冲击力。",
                "THE DRUM ENERGY IS DIRECT. THIS COULD HIT HARD IN A BATTLE OR LIVE SET.");
        else
            comment.comment = SettingsText(
                "Kick、Snare 和 Hi-Hat 各自都有位置，节奏已经站住了。",
                "KICK, SNARE, AND HI-HAT EACH HAVE A PLACE. THE GROOVE IS STANDING UP.");

        comment.advice = result.suggestion;
        return comment;
    }

    private void OnBeatPatternEdited()
    {
        if (beatboxMode) return;
        var result = AnalyzeBeat();
        var comment = BuildBossComment(result);
        SetBeatBossFeedback($"{comment.comment}\n{comment.advice}");
    }

    private void SetBeatBossFeedback(string feedback)
    {
        if (string.IsNullOrWhiteSpace(feedback) || feedback == beatBossFeedback)
            return;
        beatBossFeedback = feedback;
        beatBossFeedbackChangedAt = Time.unscaledTime;
    }

    private string VisibleBeatBossFeedback()
    {
        var elapsed = Mathf.Max(0f, Time.unscaledTime - beatBossFeedbackChangedAt);
        var visibleCharacters = Mathf.Clamp(
            Mathf.FloorToInt(elapsed * 34f), 0, beatBossFeedback.Length);
        return beatBossFeedback.Substring(0, visibleCharacters);
    }

    private void DrawBeatBossHeader()
    {
        var rack = BeatPlateRect(78f, 108f, 1502f, 122f);
        GUI.color = new Color(.012f, .012f, .025f, .98f);
        GUI.DrawTexture(rack, whiteTexture);
        GUI.color = new Color(.40f, .28f, .48f, .68f);
        GUI.DrawTexture(new Rect(rack.x, rack.y, rack.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rack.x, rack.yMax - 2f, rack.width, 2f), whiteTexture);

        var portrait = BeatPlateRect(86f, 114f, 174f, 110f);
        GUI.color = new Color(.035f, .024f, .052f, .98f);
        GUI.DrawTexture(portrait, whiteTexture);
        if (openingComicPanels[2] != null)
        {
            GUI.color = Color.white;
            GUI.DrawTextureWithTexCoords(
                new Rect(portrait.x + 3f, portrait.y + 18f,
                    portrait.width - 6f, portrait.height - 21f),
                openingComicPanels[2], new Rect(.08f, .14f, .48f, .72f), true);
        }
        GUI.color = beatboxMode ? beatRose : beatIce;
        GUI.DrawTexture(new Rect(portrait.x, portrait.y, portrait.width, 3f), whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(portrait.x + 7f, portrait.y + 2f,
            portrait.width - 14f, 18f), "BOSS // LIVE", beatHardwareSmallLabelStyle);

        var feedback = BeatPlateRect(270f, 114f, 726f, 110f);
        GUI.color = new Color(.006f, .008f, .016f, .98f);
        GUI.DrawTexture(feedback, whiteTexture);
        GUI.color = new Color(.92f, .88f, .95f);
        GUI.Label(new Rect(feedback.x + 12f, feedback.y + 5f,
            feedback.width - 150f, 20f), "UNDERGO // BEAT LAB",
            beatHardwareSmallLabelStyle);
        if (beatboxMode)
        {
            DrawBeatRecordingInput(new Rect(feedback.xMax - 178f,
                feedback.y + 4f, 166f, 22f));
        }
        else if (beatEvents.Count >= 3)
        {
            GUI.color = beatRose;
            GUI.Label(new Rect(feedback.xMax - 126f, feedback.y + 5f,
                114f, 20f), $"POCKET {Mathf.RoundToInt(beatBossPocket * 100f):00}%",
                beatHardwareSmallLabelStyle);
        }
        var feedbackStyle = new GUIStyle(smallStyle)
        {
            fontSize = 12,
            wordWrap = true,
            clipping = TextClipping.Clip,
            alignment = TextAnchor.UpperLeft
        };
        GUI.color = Color.white;
        GUI.Label(new Rect(feedback.x + 12f, feedback.y + 29f,
            feedback.width - 24f, feedback.height - 34f),
            VisibleBeatBossFeedback(), feedbackStyle);

        DrawBeatHeaderBpmControl(BeatPlateRect(1006f, 114f, 278f, 110f));

        var patternReadout = BeatPlateRect(1294f, 114f, 278f, 110f);
        GUI.color = new Color(.010f, .008f, .020f, .98f);
        GUI.DrawTexture(patternReadout, whiteTexture);
        GUI.color = producerCollabActive ? acid : beatLavender;
        GUI.Label(new Rect(patternReadout.x + 10f, patternReadout.y + 32f,
            patternReadout.width - 20f, 34f),
            producerCollabActive ? "PRODUCER LOCK" : "PATTERN 01", phoneNavStyle);
        GUI.color = Color.white;
    }

    private void DrawBeatRecordingInput(Rect rect)
    {
        var labelWidth = 64f;
        GUI.color = beatRose;
        GUI.Label(new Rect(rect.x, rect.y, labelWidth, rect.height),
            $"REC {beatEvents.Count:000}", beatHardwareSmallLabelStyle);

        const int segmentCount = 8;
        const float gap = 2f;
        var meterX = rect.x + labelWidth;
        var segmentWidth = (rect.xMax - meterX - gap * (segmentCount - 1)) /
                           segmentCount;
        var activeSegments = Mathf.CeilToInt(beatPadInputLevel * segmentCount);
        for (var index = 0; index < segmentCount; index++)
        {
            var active = index < activeSegments;
            GUI.color = active
                ? (index >= 6 ? beatRose : beatIce)
                : new Color(.18f, .13f, .24f, .72f);
            GUI.DrawTexture(new Rect(meterX + index * (segmentWidth + gap),
                rect.y + 6f, segmentWidth, 10f), whiteTexture);
        }
        GUI.color = Color.white;
    }

    private void DrawBeatHeaderBpmControl(Rect rect)
    {
        GUI.color = new Color(.010f, .008f, .020f, .98f);
        GUI.DrawTexture(rect, whiteTexture);

        var minus = new Rect(rect.x + 9f, rect.y + 20f, 42f, rect.height - 40f);
        var plus = new Rect(rect.xMax - 51f, rect.y + 20f, 42f, rect.height - 40f);
        var value = new Rect(minus.xMax + 5f, rect.y + 20f,
            plus.x - minus.xMax - 10f, rect.height - 40f);
        var wasEnabled = GUI.enabled;
        GUI.enabled = wasEnabled && !beatboxMode;
        if (DrawBeatHeaderStepButton(minus, "-"))
            ChangeBeatBpm(-5);
        if (DrawBeatHeaderStepButton(plus, "+"))
            ChangeBeatBpm(5);
        GUI.enabled = wasEnabled;

        GUI.color = beatLavender;
        GUI.Label(value, $"{beatBpms[beatIndex]} BPM", phoneNavStyle);
        GUI.color = Color.white;
    }

    private bool DrawBeatHeaderStepButton(Rect rect, string label)
    {
        var interactive = GUI.enabled;
        var hovered = interactive && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown &&
                      Event.current.button == 0;
        var drawn = new Rect(rect.x, rect.y + (pressed ? 2f : 0f), rect.width,
            rect.height - (pressed ? 2f : 0f));

        GUI.color = new Color(.008f, .006f, .018f, 1f);
        GUI.DrawTexture(new Rect(drawn.x + 3f, drawn.y + 5f,
            drawn.width, drawn.height), whiteTexture);
        GUI.color = hovered
            ? new Color(.18f, .15f, .28f, 1f)
            : new Color(.065f, .052f, .115f, 1f);
        GUI.DrawTexture(drawn, whiteTexture);
        GUI.color = hovered ? beatIce : beatLavender;
        GUI.DrawTexture(new Rect(drawn.x + 2f, drawn.y + 2f,
            drawn.width - 4f, 3f), whiteTexture);

        var glyphStyle = new GUIStyle(beatButtonLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 18
        };
        GUI.color = interactive ? Color.white : new Color(.38f, .37f, .42f);
        GUI.Label(drawn, label, glyphStyle);
        GUI.color = Color.white;
        if (hovered) UseHandCursor(rect);
        return GUI.Button(rect, GUIContent.none, GUIStyle.none);
    }

    private void ChangeBeatBpm(int delta)
    {
        var next = Mathf.Clamp(beatBpms[beatIndex] + delta, 60, 200);
        if (next == beatBpms[beatIndex]) return;
        beatBpms[beatIndex] = next;
        beatPadBpm = next;
        RebuildBeat();
        SetBeatBossFeedback(SettingsText(
            $"好，{next} BPM。现在听听鼓点是更从容，还是更着急。",
            $"{next} BPM. NOW LISTEN: DOES THE GROOVE BREATHE, OR DOES IT RUSH?"));
        status = $"TEMPO · {next} BPM";
    }

    private void DrawBeatPadButton()
    {
        // The physical RECORD DRUMS key is baked into BeatHardwarePlateBaked.
        // Runtime drawing is limited to interaction/recording feedback so the
        // control remains part of the machine instead of looking like an overlay.
        var rect = BeatPlateRect(208f, 784f, 156f, 138f);
        var face = BeatPlateRect(226f, 806f, 126f, 82f);
        var hovered = GUI.enabled && rect.Contains(Event.current.mousePosition);
        var pressed = hovered && Event.current.type == EventType.MouseDown &&
                      Event.current.button == 0;
        if (studioLampGlowTexture != null && (hovered || beatboxMode))
        {
            GUI.color = new Color(1f, .08f, .20f, hovered ? .18f : .12f);
            GUI.DrawTexture(new Rect(face.x - 5f, face.y - 4f,
                face.width + 10f, face.height + 8f), studioLampGlowTexture);
        }
        if (hovered && !beatboxMode)
        {
            GUI.color = new Color(1f, .34f, .42f, .55f);
            GUI.DrawTexture(new Rect(face.x + 2f, face.y + 2f,
                face.width - 4f, 2f), whiteTexture);
        }
        if (beatboxMode)
        {
            var drawnFace = new Rect(face.x, face.y + (pressed ? 2f : 0f),
                face.width, face.height - (pressed ? 2f : 0f));
            GUI.color = new Color(.62f, .025f, .085f, .92f);
            GUI.DrawTexture(drawnFace, whiteTexture);
            var inputPulse = Mathf.Lerp(.55f, 1f, beatPadInputLevel);
            GUI.color = new Color(1f, .35f, .42f, inputPulse);
            GUI.DrawTexture(new Rect(drawnFace.x + 2f, drawnFace.y + 2f,
                drawnFace.width - 4f, 2f), whiteTexture);
            var lampSize = 8f + beatPadInputLevel * 3f;
            GUI.DrawTexture(new Rect(drawnFace.x + 10f - beatPadInputLevel * 1.5f,
                drawnFace.center.y - lampSize * .5f, lampSize, lampSize), whiteTexture);
            var recordingLabelStyle = new GUIStyle(beatButtonLabelStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 11
            };
            GUI.color = Color.white;
            GUI.Label(new Rect(drawnFace.x + 20f, drawnFace.y,
                drawnFace.width - 24f, drawnFace.height), "STOP\nDRUMS",
                recordingLabelStyle);
        }
        GUI.color = Color.white;

        if (hovered) UseHandCursor(rect);
        if (GUI.Button(rect, new GUIContent("", SettingsText(
                beatboxMode ? "停止录制并写入 16 格" : "录制键盘鼓点并写入 16 格",
                beatboxMode ? "Stop and write to 16 steps" : "Record drums to 16 steps")),
                GUIStyle.none))
        {
            if (beatboxMode) StopBeatboxRecording();
            else StartBeatboxRecording();
        }
    }
}
