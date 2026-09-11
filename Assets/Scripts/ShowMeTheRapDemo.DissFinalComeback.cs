using System;
using System.Collections;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private enum DissComebackState
    {
        None,
        Frozen,
        Prompt,
        Awakening,
        FinalVerse,
        Resolving,
        GameOver
    }

    private DissComebackState dissComebackState;
    private bool dissComebackOffered;
    private bool dissFinalComebackActive;
    private bool dissComebackFailedFinalVerse;
    private float dissComebackFrozenAt;
    private float dissComebackStateStartedAt;
    private int dissComebackLastBlipCount;
    private AudioSource dissComebackNoiseSource;
    private AudioClip dissComebackNoiseClip;

    private bool DissComebackBlocksBattleUi =>
        dissComebackState == DissComebackState.Frozen ||
        dissComebackState == DissComebackState.Prompt ||
        dissComebackState == DissComebackState.Awakening ||
        dissComebackState == DissComebackState.GameOver;

    private float DissBattleVisualTime => DissComebackBlocksBattleUi
        ? dissComebackFrozenAt : Time.unscaledTime;

    private string DissBattleRoundHeader()
    {
        if (dissBattlePhase == 2) return SettingsText("结果", "RESULT");
        if (dissComebackState == DissComebackState.Awakening ||
            dissComebackState == DissComebackState.FinalVerse ||
            dissComebackState == DissComebackState.Resolving)
            return "LAST VERSE";
        if (dissComebackState == DissComebackState.Frozen ||
            dissComebackState == DissComebackState.Prompt ||
            dissComebackState == DissComebackState.GameOver)
            return "FINAL";
        return $"ROUND {dissBattleRound + 1}";
    }

    private void ResetDissFinalComeback()
    {
        dissComebackState = DissComebackState.None;
        dissComebackOffered = false;
        dissFinalComebackActive = false;
        dissComebackFailedFinalVerse = false;
        dissComebackLastBlipCount = 0;
        StopDissComebackFloorNoise();
        if (beatSource != null)
        {
            beatSource.pitch = 1f;
            beatSource.volume = .55f;
        }
    }

    private bool TryBeginDissFinalComeback()
    {
        if (!DissFinalComebackPolicy.ShouldOffer(oddOneBattleActive,
                oddOneCurrentRound, OddOneBettingPolicy.RoundCount,
                dissPlayerCrowd, dissComebackOffered))
            return false;

        dissComebackOffered = true;
        dissComebackState = DissComebackState.Frozen;
        dissComebackFrozenAt = Time.unscaledTime;
        dissComebackStateStartedAt = dissComebackFrozenAt;
        dissComebackLastBlipCount = 0;
        dissBattlePhase = 1;
        dissScoreBreakdownActive = false;
        StopOpponentDissVoice();
        if (beatSource != null) beatSource.Stop();
        StartDissComebackFloorNoise();
        StartCoroutine(RevealDissComebackPromptRoutine(dissBattleGeneration));
        return true;
    }

    private IEnumerator RevealDissComebackPromptRoutine(int generation)
    {
        yield return new WaitForSecondsRealtime(.78f);
        if (!dissBattleOpen || generation != dissBattleGeneration ||
            dissComebackState != DissComebackState.Frozen)
            yield break;
        dissComebackState = DissComebackState.Prompt;
        dissComebackStateStartedAt = Time.unscaledTime;
    }

    private void StartDissAnimeComeback()
    {
        if (dissComebackState != DissComebackState.Prompt) return;
        dissComebackState = DissComebackState.Awakening;
        dissComebackStateStartedAt = Time.unscaledTime;
        dissComebackFrozenAt = Time.unscaledTime;
        dissComebackLastBlipCount = 0;
        dissPlayerCrowd = 1;
        dissPlayerHitUntil = Time.unscaledTime + 1.25f;
        StopDissComebackFloorNoise();
        ResumeDissComebackMusic();
        PlayDissSettlementSfx(dissDamageConfirmClip, .72f, 1f, true);
        StartCoroutine(OpenDissFinalVerseRoutine(dissBattleGeneration));
    }

    private IEnumerator OpenDissFinalVerseRoutine(int generation)
    {
        yield return new WaitForSecondsRealtime(4.9f);
        if (!dissBattleOpen || generation != dissBattleGeneration ||
            dissComebackState != DissComebackState.Awakening)
            yield break;

        dissComebackState = DissComebackState.FinalVerse;
        dissComebackStateStartedAt = Time.unscaledTime;
        dissFinalComebackActive = true;
        dissBattlePhase = 0;
        dissBattleBars = string.Empty;
        dissOpponentLastBar = string.Empty;
        dissTranscriptReady = false;
        dissPreviewDamage = 0;
        dissPreviewWeakHits = 0;
        dissPreviewRhymeHits = 0;
        dissPreviewWordplay = 0;
        dissLastSubmissionRepeated = false;
        dissBattleLog = SettingsText(
            "LAST VERSE // 一段定胜负。只有这一次机会。",
            "LAST VERSE // ONE VERSE DECIDES IT. YOU GET ONE SHOT.");
    }

    private void DeclineDissAnimeComeback()
    {
        if (dissComebackState != DissComebackState.Prompt) return;
        dissComebackFailedFinalVerse = false;
        ShowDissComebackGameOver();
    }

    private void ShowDissComebackGameOver()
    {
        dissComebackState = DissComebackState.GameOver;
        dissComebackStateStartedAt = Time.unscaledTime;
        dissComebackFrozenAt = Time.unscaledTime;
        dissFinalComebackActive = false;
        if (beatSource != null) beatSource.Stop();
        StartDissComebackFloorNoise();
        StartCoroutine(FinishDissComebackLossRoutine(dissBattleGeneration));
    }

    private IEnumerator FinishDissComebackLossRoutine(int generation)
    {
        yield return new WaitForSecondsRealtime(2.45f);
        if (!dissBattleOpen || generation != dissBattleGeneration ||
            dissComebackState != DissComebackState.GameOver)
            yield break;
        dissComebackState = DissComebackState.None;
        StopDissComebackFloorNoise();
        FinishDissBattle();
    }

    private IEnumerator ResolveDissFinalVerseRoutine(int generation)
    {
        dissComebackState = DissComebackState.Resolving;
        dissFinalComebackActive = false;
        var success = DissFinalComebackPolicy.FinalVerseSucceeds(
            DissWeaknessAnalyzer.IsCompleteAttackSentence(dissBattleBars),
            dissLastSubmissionRepeated, dissLastDamage);

        yield return new WaitForSecondsRealtime(.32f);
        if (!dissBattleOpen || generation != dissBattleGeneration) yield break;

        if (!dissLastSubmissionRepeated)
        {
            dissScoreBreakdownActive = true;
            var categoryCount = DissBandanaAttackBonus() > 0 ? 5 : 4;
            for (var step = 0; step <= categoryCount; step++)
            {
                if (!dissBattleOpen || generation != dissBattleGeneration)
                    yield break;
                dissScoreBreakdownStep = step;
                dissScoreBreakdownStepStartedAt = Time.unscaledTime;
                PlayDissSettlementSfx(step == categoryCount
                        ? dissDamageConfirmClip : dissDamageCalculateClip,
                    .98f + step * .08f, .92f, step == categoryCount);
                yield return new WaitForSecondsRealtime(.24f);
            }
            dissScoreBreakdownActive = false;
        }
        else
        {
            dissBattleLog = Loc("diss.text.repeat");
            yield return new WaitForSecondsRealtime(.72f);
        }

        if (!dissBattleOpen || generation != dissBattleGeneration) yield break;
        dissKnifeTargetsOpponent = true;
        dissKnifeStartedAt = Time.unscaledTime;
        yield return StartCoroutine(PlayDissArrowVolleySfxRoutine(
            generation, true));
        if (!dissBattleOpen || generation != dissBattleGeneration) yield break;

        if (success)
        {
            dissOpponentCrowd = 0;
            dissOpponentHitUntil = Time.unscaledTime + .9f;
            PlayDissDamageImpact(dissLastDamage, dissLastWeakHits > 0,
                false, true);
            dissBattleLog = SettingsText(
                "不知道为什么，这一句被算成了决赛的最后一击。",
                "SOMEHOW, THAT VERSE COUNTED AS THE FINAL BLOW.");
            dissComebackState = DissComebackState.None;
            yield return new WaitForSecondsRealtime(.82f);
            if (dissBattleOpen && generation == dissBattleGeneration)
                FinishDissBattle();
            yield break;
        }

        dissPlayerCrowd = 0;
        PlayDissDamageImpact(dissLastDamage, false, true, true);
        dissComebackFailedFinalVerse = true;
        ShowDissComebackGameOver();
    }

    private void ResumeDissComebackMusic()
    {
        if (beatSource == null) return;
        if (beatSource.clip == null)
        {
            StartDissBattleMusic();
            if (beatSource.clip == null) return;
        }
        beatSource.Stop();
        beatSource.loop = true;
        beatSource.pitch = 1.075f;
        beatSource.volume = .74f;
        beatSource.time = 0f;
        beatSource.Play();
    }

    private void StartDissComebackFloorNoise()
    {
        if (dissComebackNoiseSource != null)
        {
            if (!dissComebackNoiseSource.isPlaying)
                dissComebackNoiseSource.Play();
            return;
        }

        var noiseObject = new GameObject("Diss Comeback Floor Noise");
        noiseObject.transform.SetParent(transform, false);
        dissComebackNoiseSource = noiseObject.AddComponent<AudioSource>();
        dissComebackNoiseSource.loop = true;
        dissComebackNoiseSource.playOnAwake = false;
        dissComebackNoiseSource.spatialBlend = 0f;
        dissComebackNoiseSource.volume = .022f;
        const int sampleRate = 22050;
        var samples = new float[sampleRate * 2];
        var random = new System.Random(1701);
        var held = 0f;
        for (var index = 0; index < samples.Length; index++)
        {
            var raw = (float)(random.NextDouble() * 2.0 - 1.0);
            held = held * .965f + raw * .035f;
            samples[index] = held * .16f;
        }
        dissComebackNoiseClip = AudioClip.Create("Diss Floor Noise",
            samples.Length, 1, sampleRate, false);
        dissComebackNoiseClip.SetData(samples, 0);
        dissComebackNoiseSource.clip = dissComebackNoiseClip;
        dissComebackNoiseSource.Play();
    }

    private void StopDissComebackFloorNoise()
    {
        if (dissComebackNoiseSource != null)
        {
            dissComebackNoiseSource.Stop();
            Destroy(dissComebackNoiseSource.gameObject);
            dissComebackNoiseSource = null;
        }
        if (dissComebackNoiseClip != null)
        {
            Destroy(dissComebackNoiseClip);
            dissComebackNoiseClip = null;
        }
    }

    private void DrawDissFinalComebackOverlay()
    {
        switch (dissComebackState)
        {
            case DissComebackState.Prompt:
                DrawDissComebackPrompt();
                break;
            case DissComebackState.Awakening:
                DrawDissComebackAwakening();
                break;
            case DissComebackState.FinalVerse:
            case DissComebackState.Resolving:
                DrawDissFinalVerseBanner();
                break;
            case DissComebackState.GameOver:
                DrawDissComebackGameOver();
                break;
        }
        GUI.color = Color.white;
    }

    private void DrawDissComebackPrompt()
    {
        var elapsed = Time.unscaledTime - dissComebackStateStartedAt;
        var open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / .62f));
        var full = DissPlateRect(0f, 0f, 1672f, 941f);
        GUI.color = new Color(0f, 0f, 0f, .38f * open);
        GUI.DrawTexture(full, whiteTexture);

        var target = DissPlateRect(126f, 566f, 1420f, 344f);
        var panel = new Rect(target.x, target.yMax - target.height * open,
            target.width, target.height * open);
        if (panel.height < 4f) return;
        GUI.color = new Color(.014f, .009f, .024f, .985f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(.95f, .93f, 1f, .95f);
        DrawOutline(panel, 3f);
        GUI.color = new Color(.82f, .18f, .98f, .95f);
        GUI.DrawTexture(new Rect(panel.x + 8f, panel.y + 8f,
            5f, Mathf.Max(0f, panel.height - 16f)), whiteTexture);
        GUI.color = Color.white;
        if (open < .96f) return;

        var totalGlyphs = Mathf.Max(0, Mathf.FloorToInt((elapsed - .50f) * 22f));
        PlayDissComebackBlip(totalGlyphs);
        var remaining = totalGlyphs;
        var line1 = RevealDissComebackText(SettingsText(
            "……居然输了？", "...YOU ACTUALLY LOST?"), ref remaining);
        var line2 = RevealDissComebackText(SettingsText(
            "作为一个 2D 游戏里拥有第一视角的角色，", 
            "AS A 2D CHARACTER WITH A FIRST-PERSON VIEW,"), ref remaining);
        var line3 = RevealDissComebackText(SettingsText(
            "居然真的会在决赛被人打到 0 血？", 
            "YOU REALLY LET SOMEONE DROP YOU TO 0 HP IN THE FINAL?"),
            ref remaining);
        var line4 = RevealDissComebackText(SettingsText(
            "这不太对吧。", "THAT DOESN'T SEEM RIGHT."), ref remaining);

        var body = new GUIStyle(subtitleStyle)
        {
            fontSize = UsesEnglishContent() ? 14 : 18,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.UpperLeft,
            wordWrap = true,
            normal = { textColor = new Color(.96f, .94f, 1f) }
        };
        var accent = new GUIStyle(body)
        {
            normal = { textColor = new Color(.30f, .86f, 1f) }
        };
        GUI.Label(new Rect(panel.x + 35f, panel.y + 23f,
            panel.width - 70f, 31f), line1, body);
        GUI.Label(new Rect(panel.x + 35f, panel.y + 62f,
            panel.width - 70f, 31f), line2, accent);
        GUI.Label(new Rect(panel.x + 35f, panel.y + 100f,
            panel.width - 70f, 31f), line3, body);
        GUI.Label(new Rect(panel.x + 35f, panel.y + 138f,
            panel.width - 70f, 31f), line4, body);

        if (elapsed < 4.55f) return;
        var questionAlpha = Mathf.Clamp01((elapsed - 4.55f) / .32f);
        var questionStyle = new GUIStyle(body)
        {
            fontSize = UsesEnglishContent() ? 16 : 21,
            normal = { textColor = new Color(1f, .79f, .20f, questionAlpha) }
        };
        GUI.Label(new Rect(panel.x + 35f, panel.y + 181f,
            panel.width - 70f, 34f), SettingsText(
            "要不要启动一次——动漫式绝地反击？",
            "START AN ANIME-STYLE LAST-STAND COMEBACK?"), questionStyle);
        if (elapsed < 5.18f) return;

        var buttonStyle = new GUIStyle(phoneNavStyle)
        {
            fontSize = UsesEnglishContent() ? 13 : 17,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleCenter,
            normal = { textColor = Color.white },
            hover = { textColor = new Color(1f, .86f, .28f) }
        };
        var choicePromptStyle = new GUIStyle(buttonStyle)
        {
            alignment = TextAnchor.MiddleLeft,
            normal = { textColor = new Color(.80f, .82f, .90f) }
        };
        GUI.Label(new Rect(panel.x + 35f, panel.y + 218f,
            panel.width - 70f, 29f), SettingsText(
            "启动主角光环？", "ACTIVATE PROTAGONIST MODE?"),
            choicePromptStyle);
        var start = new Rect(panel.x + 35f, panel.y + 258f,
            panel.width * .31f, 54f);
        var decline = new Rect(start.xMax + 22f, start.y,
            panel.width * .46f, 54f);
        DrawDissComebackChoiceFrame(start, true);
        DrawDissComebackChoiceFrame(decline, false);
        if (UiButton(start, SettingsText("[ 启动 ]", "[ ACTIVATE ]"),
                buttonStyle))
            StartDissAnimeComeback();
        if (UiButton(decline, SettingsText("[ 我只是个普通 rapper ]",
                "[ I'M JUST A REGULAR RAPPER ]"), buttonStyle))
            DeclineDissAnimeComeback();
    }

    private void DrawDissComebackChoiceFrame(Rect rect, bool primary)
    {
        var hovered = rect.Contains(Event.current.mousePosition);
        var color = primary ? new Color(.82f, .18f, .98f) :
            new Color(.40f, .43f, .50f);
        GUI.color = new Color(color.r, color.g, color.b,
            hovered ? .31f : .16f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = new Color(color.r, color.g, color.b, .95f);
        DrawOutline(rect, hovered ? 3f : 2f);
        if (hovered) UseHandCursor(rect);
        GUI.color = Color.white;
    }

    private static string RevealDissComebackText(string text,
        ref int remaining)
    {
        if (string.IsNullOrEmpty(text) || remaining <= 0) return string.Empty;
        var count = Mathf.Min(text.Length, remaining);
        remaining -= count;
        return text.Substring(0, count);
    }

    private void PlayDissComebackBlip(int revealedGlyphs)
    {
        if (Event.current.type != EventType.Repaint ||
            revealedGlyphs <= dissComebackLastBlipCount)
            return;
        dissComebackLastBlipCount = revealedGlyphs;
        if (dialogueBlipClip == null)
            dialogueBlipClip = BuildDialogueBlipClip();
        if (dialogueBlipClip != null && dissOpponentVoiceSource != null &&
            revealedGlyphs % 2 == 0)
        {
            dissOpponentVoiceSource.pitch = .76f + revealedGlyphs % 5 * .035f;
            dissOpponentVoiceSource.panStereo = 0f;
            dissOpponentVoiceSource.PlayOneShot(dialogueBlipClip, .34f);
        }
    }

    private void DrawDissComebackAwakening()
    {
        var elapsed = Time.unscaledTime - dissComebackStateStartedAt;
        DrawDissComebackAuraAndSpeedLines(elapsed);
        var full = DissPlateRect(0f, 0f, 1672f, 941f);
        if (elapsed < .30f)
        {
            GUI.color = new Color(1f, 1f, 1f, 1f - elapsed / .30f);
            GUI.DrawTexture(full, whiteTexture);
        }

        var center = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontStyle = FontStyle.Bold,
            normal = { textColor = Color.white }
        };
        if (elapsed >= .28f && elapsed < 1.35f)
        {
            center.fontSize = 42;
            center.normal.textColor = new Color(1f, .20f, .28f);
            GUI.Label(DissPlateRect(570f, 186f, 532f, 90f), "0  →  1 HP",
                center);
        }
        if (elapsed >= .82f && elapsed < 2.50f)
        {
            center.fontSize = UsesEnglishContent() ? 23 : 29;
            center.normal.textColor = Color.white;
            GUI.Label(DissPlateRect(388f, 296f, 896f, 72f), SettingsText(
                "「不知道为什么，你站起来了。」",
                "\"FOR SOME REASON, YOU STOOD BACK UP.\""), center);
        }
        if (elapsed >= 2.05f && elapsed < 3.25f)
        {
            center.fontSize = UsesEnglishContent() ? 18 : 23;
            center.normal.textColor = new Color(1f, .62f, .66f);
            GUI.Label(DissPlateRect(570f, 408f, 770f, 48f), SettingsText(
                "对手：……你怎么还没倒？",
                "OPPONENT: ...WHY ARE YOU STILL STANDING?"), center);
        }
        if (elapsed >= 2.82f && elapsed < 4.35f)
        {
            center.fontSize = UsesEnglishContent() ? 20 : 27;
            center.normal.textColor = new Color(.36f, .90f, 1f);
            GUI.Label(DissPlateRect(335f, 485f, 1002f, 56f), SettingsText(
                "你：决赛还没播片尾。",
                "YOU: THE CREDITS HAVEN'T ROLLED ON THE FINAL."), center);
        }
        if (elapsed >= 3.62f)
            DrawDissLastVerseTitle(Mathf.Clamp01((elapsed - 3.62f) / .28f));
        DrawDissComebackMemories(elapsed);
    }

    private void DrawDissFinalVerseBanner()
    {
        var elapsed = Time.unscaledTime - dissComebackStateStartedAt;
        DrawDissComebackAuraAndSpeedLines(elapsed + 4.9f);
        DrawDissLastVerseTitle(1f);
        DrawDissComebackMemories(9f);
    }

    private void DrawDissLastVerseTitle(float alpha)
    {
        var style = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 39,
            fontStyle = FontStyle.Bold,
            normal = { textColor = new Color(1f, .86f, .22f, alpha) }
        };
        GUI.Label(DissPlateRect(588f, 244f, 496f, 68f), "LAST VERSE", style);
        style.fontSize = UsesEnglishContent() ? 13 : 18;
        style.normal.textColor = new Color(1f, 1f, 1f, alpha);
        GUI.Label(DissPlateRect(588f, 303f, 496f, 36f),
            SettingsText("一段定胜负", "ONE VERSE DECIDES IT"), style);
    }

    private void DrawDissComebackMemories(float elapsed)
    {
        var lines = UsesEnglishContent()
            ? new[] { "REMEMBERED EVERYONE FROM CHAPTER ONE...",
                "REMEMBERED THE BASEMENT...",
                "REMEMBERED THE MIC YOU PAID FOR...",
                "REMEMBERED THE MONEY YOU STILL OWE..." }
            : new[] { "回忆起了第一章认识的人……", "回忆起了地下室……",
                "回忆起了自己花钱买的麦克风……", "回忆起了还没还完的钱……" };
        var style = new GUIStyle(phoneNavStyle)
        {
            fontSize = UsesEnglishContent() ? 10 : 14,
            fontStyle = FontStyle.Bold,
            alignment = TextAnchor.MiddleRight,
            normal = { textColor = new Color(1f, .90f, .78f) }
        };
        for (var index = 0; index < lines.Length; index++)
        {
            var alpha = Mathf.Clamp01((elapsed - (1.15f + index * .72f)) / .25f);
            if (alpha <= 0f) continue;
            style.normal.textColor = new Color(1f, .90f, .78f, alpha * .88f);
            GUI.Label(DissPlateRect(1002f, 516f + index * 39f, 578f, 30f),
                lines[index], style);
        }
        if (elapsed < 4.15f) return;
        style.fontSize = UsesEnglishContent() ? 15 : 20;
        style.normal.textColor = new Color(1f, .24f, .30f);
        GUI.Label(DissPlateRect(1002f, 684f, 578f, 42f), SettingsText(
            "「现在还不能输。」", "\"I CAN'T LOSE YET.\""), style);
    }

    private void DrawDissComebackAuraAndSpeedLines(float elapsed)
    {
        var pulse = .5f + Mathf.Sin(elapsed * 13f) * .22f;
        var hero = DissPlateRect(178f, 126f, 472f, 554f);
        for (var index = 0; index < 4; index++)
        {
            var inset = index * 9f;
            GUI.color = new Color(1f, .02f, .08f,
                Mathf.Max(0f, pulse - index * .10f) * .20f);
            DrawOutline(new Rect(hero.x - inset, hero.y - inset,
                hero.width + inset * 2f, hero.height + inset * 2f),
                3f + index);
        }
        GUI.color = new Color(1f, 1f, 1f, .58f);
        var center = DissPlateRect(435f, 430f, 1f, 1f).center;
        for (var index = 0; index < 18; index++)
        {
            var angle = index * 20f + Mathf.Sin(index * 2.1f) * 5f;
            var radians = angle * Mathf.Deg2Rad;
            var distance = 225f + index % 3 * 34f;
            var start = center + new Vector2(Mathf.Cos(radians),
                Mathf.Sin(radians)) * distance;
            var length = 56f + index % 4 * 18f;
            var line = new Rect(start.x, start.y, length, 2f);
            var oldMatrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, start);
            GUI.DrawTexture(line, whiteTexture);
            GUI.matrix = oldMatrix;
        }
        GUI.color = Color.white;
    }

    private Vector2 DissComebackHeroShake()
    {
        if (dissComebackState != DissComebackState.Awakening &&
            dissComebackState != DissComebackState.FinalVerse &&
            dissComebackState != DissComebackState.Resolving)
            return Vector2.zero;
        var elapsed = Time.unscaledTime - dissComebackStateStartedAt;
        var intensity = dissComebackState == DissComebackState.Awakening
            ? Mathf.Lerp(8f, 3f, Mathf.Clamp01(elapsed / 4.9f)) : 2.5f;
        return new Vector2(Mathf.Sin(Time.unscaledTime * 71f) * intensity,
            Mathf.Cos(Time.unscaledTime * 59f) * intensity * .55f);
    }

    private void DrawDissComebackGameOver()
    {
        var elapsed = Time.unscaledTime - dissComebackStateStartedAt;
        var open = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / .34f));
        var full = DissPlateRect(0f, 0f, 1672f, 941f);
        GUI.color = new Color(0f, 0f, 0f, .72f * open);
        GUI.DrawTexture(full, whiteTexture);
        var panel = DissPlateRect(298f, 610f, 1076f, 238f);
        GUI.color = new Color(.014f, .009f, .024f, .98f * open);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(.72f, .72f, .78f, open);
        DrawOutline(panel, 3f);
        var style = new GUIStyle(subtitleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = UsesEnglishContent() ? 17 : 21,
            fontStyle = FontStyle.Bold,
            normal = { textColor = Color.white }
        };
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 28f, panel.y + 24f,
            panel.width - 56f, 48f), dissComebackFailedFinalVerse
                ? SettingsText("系统：最后一句没有成为片尾曲。",
                    "SYSTEM: THE LAST VERSE DIDN'T MAKE THE CREDITS.")
                : SettingsText("系统：原来如此。", "SYSTEM: UNDERSTOOD."), style);
        style.fontSize = 44;
        style.normal.textColor = new Color(1f, .16f, .22f);
        GUI.Label(new Rect(panel.x + 28f, panel.y + 94f,
            panel.width - 56f, 82f), "GAME OVER。", style);
    }
}
