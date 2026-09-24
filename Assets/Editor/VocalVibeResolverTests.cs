using NUnit.Framework;
using UnityEngine;

public sealed class VocalVibeResolverTests
{
    private const string TearfulLoveLyric = "我真的特别爱你，\n" +
        "为什么你会落泪？\n为什么你会落泪？\n会落泪，";

    [Test]
    public void CapturePipeline_EndToEnd_WithRealLyric()
    {
        // Full chain from the capture entry point: lyric text ->
        // LyricsDNAAnalyzer -> lyric direction -> direction × expression
        // multiplier (+ changer decoration) -> vibe on the vocal file.
        var host = new GameObject("capture pipeline");
        host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        try
        {
            var demoType = typeof(ShowMeTheRapDemo);
            var flags = System.Reflection.BindingFlags.NonPublic |
                        System.Reflection.BindingFlags.Instance;
            // The take the player saw: emotional delivery ~50, weak flow 29,
            // low energy 34.
            demoType.GetField("recordingEmotionScore", flags).SetValue(demo, 50);
            demoType.GetField("recordingEnergyScore", flags).SetValue(demo, 34);
            demoType.GetField("recordingFlowScore", flags).SetValue(demo, 29);
            var vocal = new MusicFileData
            {
                id = "vocal_e2e", type = MusicFileType.Vocal,
                displayName = "tears.wav", vocalDensity = 40f,
                lyricDraft = TearfulLoveLyric
            };
            var analysis = LyricsDNAAnalyzer.Analyze(vocal.lyricDraft);

            demoType.GetMethod("ApplyVocalExpressionVibe",
                System.Reflection.BindingFlags.NonPublic |
                System.Reflection.BindingFlags.Instance)
                .Invoke(demo, new object[] { vocal, analysis });

            var values = vocal.vibeProfile.ToArray();
            var top = 0;
            for (var dimension = 1; dimension < 8; dimension++)
                if (values[dimension] > values[top]) top = dimension;
            Debug.Log("[E2E] confidence=" +
                analysis.meaningConfidence.ToString("0") +
                " emotional=" + vocal.vibeProfile.emotional.ToString("0") +
                " aggressive=" + vocal.vibeProfile.aggressive.ToString("0") +
                " energetic=" + vocal.vibeProfile.energetic.ToString("0") +
                " catchy=" + vocal.vibeProfile.catchy.ToString("0") +
                " dreamy=" + vocal.vibeProfile.dreamy.ToString("0") +
                " top=" + top);

            Assert.IsTrue(vocal.vibeManualOverride,
                "the fused profile must be frozen on the vocal");
            Assert.AreEqual(0, top,
                "EMOTIONAL must be the Top1 vibe for the tearful love lyric");
            Assert.That(vocal.vibeProfile.aggressive, Is.LessThan(20f),
                "aggression must not dominate a love lyric");
            Assert.That(vocal.vibeProfile.catchy, Is.GreaterThan(15f),
                "the repeated hook lines keep catchy visible");
        }
        finally
        {
            Object.DestroyImmediate(host);
        }
    }

    [Test]
    public void ChineseTearfulLoveLyric_ParticipatesInVibe()
    {
        // The player-authored case that exposed the broken pipeline: Chinese
        // text has no spaces, so the old word count read four tokens and the
        // lyric never reached the vibe at all.
        var analysis = LyricsDNAAnalyzer.Analyze(TearfulLoveLyric);
        Assert.That(analysis.meaningConfidence,
            Is.GreaterThanOrEqualTo(60f),
            "CJK word estimate must keep a real lyric above the lead line");
        Assert.That(analysis.dna.Get("love"), Is.GreaterThan(0f));
        Assert.That(analysis.dna.Get("sad"), Is.GreaterThan(0f),
            "'落泪' must hit the sad concept after the vocabulary fix");
        Assert.IsTrue(LyricsVibeDirection.IsValid(analysis),
            "a meaningful lyric yields an authoritative direction");

        var direction = LyricsVibeDirection.Resolve(analysis,
            TearfulLoveLyric);
        Assert.That(direction.emotional, Is.GreaterThan(25f));
        Assert.That(direction.catchy, Is.GreaterThan(20f),
            "the repeated hook lines must read as catchy");

        // Direction × multiplier at both extremes: a weak delivery still
        // points emotional (at 40%), a full delivery releases it whole.
        var expression = new VocalExpressionProfile
        {
            lyricMeaningConfidence = analysis.meaningConfidence,
            lyricsVibe = direction
        };
        var weak = expression.Fuse();
        expression.energyScore = 100f;
        expression.emotionScore = 100f;
        expression.clarityScore = 100f;
        expression.rhythmScore = 100f;
        expression.flowScore = 100f;
        var strong = expression.Fuse();
        Assert.That(weak.emotional, Is.EqualTo(
            direction.emotional *
            VocalPerformanceQuality.MinMultiplier).Within(.5f));
        Assert.That(strong.emotional,
            Is.EqualTo(direction.emotional).Within(.5f));
        Assert.That(weak.emotional, Is.GreaterThan(weak.aggressive));
    }

    [Test]
    public void MeaningfulLyrics_EarnHighConfidence()
    {
        var analysis = LyricsDNAAnalyzer.Analyze(
            "I still remember the night\nwhen we lost everything\n" +
            "my mother cried in the kitchen\nand I promised I would make it");
        Assert.That(analysis.meaningConfidence,
            Is.GreaterThanOrEqualTo(70f));
    }

    [Test]
    public void GibberishLyrics_SinkConfidence()
    {
        var analysis = LyricsDNAAnalyzer.Analyze(
            "yeah yeah robot banana moon\nyeah yeah robot banana moon");
        Assert.That(analysis.meaningConfidence,
            Is.LessThanOrEqualTo(30f));
    }

    [Test]
    public void EmoLyrics_DriveEmotionalAndDreamy()
    {
        var text = "lost my way again\nthinking about yesterday\n" +
                   "I still remember the night we lost everything\n" +
                   "alone in an empty room";
        var analysis = LyricsDNAAnalyzer.Analyze(text);
        var lyrics = LyricsVibeResolver.Evaluate(analysis, text);

        Assert.That(lyrics.vibe.emotional, Is.GreaterThan(30f));
        Assert.That(lyrics.vibe.dreamy, Is.GreaterThan(25f));
        Assert.That(lyrics.vibe.dark, Is.GreaterThan(20f));
        Assert.That(lyrics.evidence.Count, Is.GreaterThan(0));
    }

    [Test]
    public void DissLyrics_DriveAggressive()
    {
        var text = "say my name\nI came to fight for the top\n" +
                   "my voice will prove who I am\nmoney on my mind";
        var analysis = LyricsDNAAnalyzer.Analyze(text);
        var lyrics = LyricsVibeResolver.Evaluate(analysis, text);

        Assert.That(lyrics.vibe.aggressive, Is.GreaterThan(25f));
        Assert.That(lyrics.vibe.catchy, Is.GreaterThan(20f));
    }

    [Test]
    public void RepeatedHookStructure_ReadsCatchy()
    {
        var text = "we moving up\nwe moving up\nwe moving up\n" +
                   "no sleep tonight";
        var analysis = LyricsDNAAnalyzer.Analyze(text);
        var lyrics = LyricsVibeResolver.Evaluate(analysis, text);
        Assert.That(lyrics.vibe.catchy, Is.GreaterThan(20f));
    }

    [Test]
    public void FinalVibe_IsDirectionTimesExpressionMultiplier()
    {
        // The core formula: FinalVibe = LyricsDirection × Multiplier.
        // energy 70 / emotion 60 / clarity 80 / rhythm 75 / flow 70 ->
        // quality 72 -> multiplier .874 (0.55 + 0.45 × .72).
        var expression = new VocalExpressionProfile
        {
            lyricMeaningConfidence = 82f,
            lyricsVibe = new VibeProfile
                { emotional = 80f, dreamy = 60f, dark = 40f },
            energyScore = 70f, emotionScore = 60f, clarityScore = 80f,
            rhythmScore = 75f, flowScore = 70f
        };
        Assert.That(expression.ExpressionQuality(),
            Is.EqualTo(72f).Within(.5f));
        var fused = FinalVocalVibe.Compose(expression);
        Assert.That(fused.emotional,
            Is.EqualTo(80f * .874f).Within(.5f));
        Assert.That(fused.dreamy, Is.EqualTo(60f * .874f).Within(.5f));
        Assert.That(fused.emotional, Is.GreaterThan(60f),
            "a strong take releases most of the styled direction");
    }

    [Test]
    public void LowQualityDelivery_KeepsDirectionButWeakens()
    {
        var expression = new VocalExpressionProfile
        {
            lyricMeaningConfidence = 80f,
            lyricsVibe = new VibeProfile { emotional = 80f, dreamy = 40f }
            // every score 0 -> quality 0 -> multiplier .55
        };
        var fused = expression.Fuse();
        Assert.That(expression.ExpressionMultiplier(),
            Is.EqualTo(.55f).Within(.001f));
        Assert.That(fused.emotional,
            Is.EqualTo(80f * .55f).Within(.5f),
            "the style direction survives at reduced strength");
        Assert.That(fused.emotional, Is.GreaterThan(40f),
            "the lyric keeps most of its persona even on a weak take");
    }

    [Test]
    public void UnexpressedDimensions_KeepABaseline_AndPainShadesAggressive()
    {
        // The chart must not go sparse: axes the lyric does not mention sit
        // at a living floor, and pain shades into a little aggression even
        // without an angry word (emo rap reads Emotional 90 / Dark 70 /
        // Aggressive ~30, never Aggressive 0).
        const string text = "lost my way again\nthinking about yesterday\n" +
            "I still remember the night we lost everything\n" +
            "alone in an empty room";
        var direction = LyricsVibeDirection.Resolve(
            LyricsDNAAnalyzer.Analyze(text), text);
        Assert.That(direction.aggressive,
            Is.EqualTo(Mathf.Min(30f, direction.emotional * .22f +
                direction.dark * .18f)).Within(.5f),
            "pain alone must carry some aggression");
        Assert.That(direction.aggressive, Is.GreaterThan(0f));
        Assert.That(direction.aggressive, Is.LessThanOrEqualTo(30f));

        var expression = new VocalExpressionProfile
        {
            lyricMeaningConfidence = 90f,
            lyricsVibe = direction,
            energyScore = 100f, emotionScore = 100f, clarityScore = 100f,
            rhythmScore = 100f, flowScore = 100f
        };
        var fused = expression.Fuse();
        Assert.That(fused.emotional, Is.GreaterThan(fused.aggressive),
            "sad still reads sad first");
        Assert.That(fused.energetic,
            Is.GreaterThanOrEqualTo(VocalExpressionProfile
                .UnexpressedBaseline));
        Assert.That(fused.digital,
            Is.GreaterThanOrEqualTo(VocalExpressionProfile
                .UnexpressedBaseline),
            "unexpressed axes keep a living baseline instead of 0");
    }

    [Test]
    public void TopQualityDelivery_ReleasesFullDirection()
    {
        var expression = new VocalExpressionProfile
        {
            lyricMeaningConfidence = 80f,
            lyricsVibe = new VibeProfile { emotional = 80f, dreamy = 40f },
            energyScore = 100f, emotionScore = 100f, clarityScore = 100f,
            rhythmScore = 100f, flowScore = 100f
        };
        var fused = expression.Fuse();
        Assert.That(fused.emotional,
            Is.EqualTo(80f).Within(.5f),
            "a full-strength performance releases the whole direction");
    }

    [Test]
    public void UnunderstandableLyrics_FallBackToDeliveryDirection()
    {
        // Below the lead threshold the lyric is ignored entirely — the
        // delivery names the direction, and the semantic lanes stay capped.
        var expression = new VocalExpressionProfile
        {
            lyricMeaningConfidence = 40f,
            lyricsVibe = new VibeProfile { emotional = 80f },
            energyScore = 70f, emotionScore = 30f, clarityScore = 60f,
            rhythmScore = 65f, flowScore = 60f, vocalDensity = 50f
        };
        var fused = expression.Fuse();
        Assert.That(fused.emotional, Is.LessThanOrEqualTo(40f),
            "the authored-but-unrecognizable lyric cannot fake emotion");
        Assert.That(fused.energetic, Is.GreaterThan(fused.emotional),
            "the delivery direction leads the fallback");
        Assert.That(fused.aggressive, Is.GreaterThan(fused.emotional));
    }

    [Test]
    public void GibberishWithoutLyrics_CannotEarnHighEmotion()
    {
        // Shouting nonsense with huge recorded "emotion" must never read as
        // a deep emotional take: fallback + cap keeps emotional low while
        // energy stays open.
        var expression = new VocalExpressionProfile
        {
            lyricMeaningConfidence = 10f,
            lyricsVibe = new VibeProfile { emotional = 0f },
            energyScore = 90f, emotionScore = 95f, flowScore = 90f
        };
        var fused = expression.Fuse();
        Assert.That(fused.emotional, Is.LessThan(40f),
            "gibberish is never a high-emotion take");
        Assert.That(fused.energetic, Is.GreaterThan(fused.emotional),
            "yelling still reads as energetic");
    }

    [Test]
    public void ChangerModifier_DecoratesWithinCap()
    {
        // The changer adds at most ±20 (current tier ±15) on top of the
        // scaled direction; here quality is max so multiplier is 1.0.
        var expression = new VocalExpressionProfile
        {
            lyricMeaningConfidence = 80f,
            lyricsVibe = new VibeProfile
                { emotional = 60f, dreamy = 30f },
            energyScore = 100f, emotionScore = 100f, clarityScore = 100f,
            rhythmScore = 100f, flowScore = 100f,
            effectModifier = new VibeProfile
                { dark = 14f, emotional = 12f }
        };
        var fused = expression.Fuse();
        Assert.That(fused.dark, Is.EqualTo(14f).Within(.5f),
            "a +14 tint lands at its full value inside the cap");
        Assert.That(fused.emotional,
            Is.EqualTo(60f + 12f).Within(.5f));
        Assert.That(fused.emotional, Is.GreaterThan(fused.dark),
            "the lyric's main direction stays on top");
    }

    [Test]
    public void ChangerModifier_SoftProtection_AllowsSurpriseButBoundsIt()
    {
        // Soft genre protection: the changer cannot rewrite the song, but
        // it is allowed to surprise. A light tint may nose a second
        // dimension past the lead by a couple of points at most; a maxed
        // changer earns up to +15 over the lead (the glitched love song).
        var light = new VocalExpressionProfile
        {
            lyricMeaningConfidence = 80f,
            lyricsVibe = new VibeProfile
                { emotional = 45f, dreamy = 44f },
            energyScore = 100f, emotionScore = 100f, clarityScore = 100f,
            rhythmScore = 100f, flowScore = 100f,
            effectModifier = new VibeProfile { dreamy = 5f }
        };
        var lightFused = light.Fuse();
        Assert.That(lightFused.dreamy,
            Is.LessThanOrEqualTo(45f + 2f + .5f),
            "a light tint cannot flip the lead, only nose past it");

        var heavy = new VocalExpressionProfile
        {
            lyricMeaningConfidence = 80f,
            lyricsVibe = new VibeProfile
                { emotional = 45f, dreamy = 44f },
            energyScore = 100f, emotionScore = 100f, clarityScore = 100f,
            rhythmScore = 100f, flowScore = 100f,
            effectModifier = new VibeProfile { dreamy = 15f }
        };
        var heavyFused = heavy.Fuse();
        Assert.That(heavyFused.dreamy,
            Is.GreaterThan(heavyFused.emotional),
            "a maxed changer may turn the love song digital-ish");
        Assert.That(heavyFused.dreamy,
            Is.LessThanOrEqualTo(45f + 15f + .5f),
            "...but never by more than +15 over the lyric's lead");
        Assert.That(heavyFused.digital,
            Is.GreaterThanOrEqualTo(VocalExpressionProfile
                .UnexpressedBaseline));
    }

    [Test]
    public void ReRecord_EmptySessionLyrics_KeepSavedDraft()
    {
        // The player re-records a take after the notebook moved on (or the
        // session field was cleared). The saved draft must survive, and the
        // analysis + fusion must run against it — not against "".
        Assert.AreEqual(TearfulLoveLyric,
            LyricsVibeResolver.ResolveCapturedDraft(null, TearfulLoveLyric),
            "null session lyrics keep the saved draft");
        Assert.AreEqual(TearfulLoveLyric,
            LyricsVibeResolver.ResolveCapturedDraft("  ", TearfulLoveLyric),
            "blank session lyrics keep the saved draft");
        Assert.AreEqual(TearfulLoveLyric,
            LyricsVibeResolver.ResolveCapturedDraft(TearfulLoveLyric, null),
            "a live draft replaces an empty saved one");
        Assert.AreEqual("", LyricsVibeResolver.ResolveCapturedDraft(
            null, null), "no source anywhere yields analyzable empty text");

        // Full fusion on the preserved draft must stay lyric-led: with the
        // love lyric directing, emotional is the Top1 vibe.
        var host = new GameObject("re-record pipeline");
        host.SetActive(false);
        var demo = host.AddComponent<ShowMeTheRapDemo>();
        try
        {
            var demoType = typeof(ShowMeTheRapDemo);
            var flags = System.Reflection.BindingFlags.NonPublic |
                        System.Reflection.BindingFlags.Instance;
            demoType.GetField("recordingEmotionScore", flags).SetValue(demo, 47);
            demoType.GetField("recordingEnergyScore", flags).SetValue(demo, 35);
            demoType.GetField("recordingFlowScore", flags).SetValue(demo, 24);
            var vocal = new MusicFileData
            {
                id = "vocal_rerecord", type = MusicFileType.Vocal,
                displayName = "tears2.wav", vocalDensity = 40f,
                lyricDraft = TearfulLoveLyric,
                vibeProfile = new VibeProfile
                    { aggressive = 48f, energetic = 30f, emotional = 16f },
                vibeManualOverride = true
            };
            var analysis = LyricsDNAAnalyzer.Analyze(vocal.lyricDraft);
            typeof(ShowMeTheRapDemo).GetMethod("ApplyVocalExpressionVibe",
                    System.Reflection.BindingFlags.NonPublic |
                    System.Reflection.BindingFlags.Instance)
                .Invoke(demo, new object[] { vocal, analysis });
            Debug.Log("[RE-RECORD E2E] confidence=" +
                analysis.meaningConfidence.ToString("0") +
                " emotional=" + vocal.vibeProfile.emotional.ToString("0") +
                " aggressive=" + vocal.vibeProfile.aggressive.ToString("0") +
                " energetic=" + vocal.vibeProfile.energetic.ToString("0"));
            var values = vocal.vibeProfile.ToArray();
            var top = 0;
            for (var dimension = 1; dimension < 8; dimension++)
                if (values[dimension] > values[top]) top = dimension;
            Assert.AreEqual(0, top,
                "the love lyric still directs the re-recorded take");
            Assert.IsTrue(vocal.vibeManualOverride);
        }
        finally
        {
            Object.DestroyImmediate(host);
        }
    }

    [Test]
    public void WhisperTraditionalTranscript_ReadsAsMeaningful()
    {
        // The local recognizer returns traditional/mixed Chinese in one
        // unpunctuated run ("我覺得特別愛你..."), which is what the booth
        // shows after a take. After normalization it must match the
        // simplified concept tables and clear the lyric-lead line — this
        // transcript is the only lyric source that survives a reload.
        const string transcript = "我覺得特別愛你為什麼你會蘿泪" +
            "為什麼你會蘿泪為什麼你會蘿泪我覺得特別愛你答應我不再蘿泪";
        var analysis = LyricsDNAAnalyzer.Analyze(transcript);
        Debug.Log("[TRANSCRIPT E2E] confidence=" +
            analysis.meaningConfidence.ToString("0") +
            " love=" + analysis.dna.Get("love").ToString("0"));
        Assert.That(analysis.meaningConfidence,
            Is.GreaterThanOrEqualTo(60f),
            "a real sung transcript must qualify for the lyric direction");
        Assert.That(analysis.dna.Get("love"), Is.GreaterThan(0f),
            "traditional 愛 must normalize onto the simplified 爱 concept");

        var expression = new VocalExpressionProfile
        {
            lyricMeaningConfidence = analysis.meaningConfidence,
            lyricsVibe = LyricsVibeDirection.Resolve(analysis, transcript),
            energyScore = 35f, emotionScore = 53f, flowScore = 48f
        };
        var fused = expression.Fuse();
        Assert.That(fused.emotional, Is.GreaterThan(fused.aggressive),
            "the sung love lyric directs the vibe even when misheard");
    }

    [Test]
    public void DraftSources_PickTheFirstNonBlankTier()
    {
        Assert.AreEqual("task", LyricsVibeResolver
            .ResolveCapturedDraftFromSources("", "task", "fresh",
                "saved"));
        Assert.AreEqual("fresh", LyricsVibeResolver
            .ResolveCapturedDraftFromSources("", "", "fresh", "saved",
                "savedTranscript"));
        Assert.AreEqual("", LyricsVibeResolver
            .ResolveCapturedDraftFromSources(null, "", "  "));
    }
}
