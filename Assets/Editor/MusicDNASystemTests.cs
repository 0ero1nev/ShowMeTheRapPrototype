using System.Collections.Generic;
using NUnit.Framework;

public sealed class MusicDNASystemTests
{
    [Test]
    public void AssetDna_BackfillsLegacyBeatWithoutChangingOldGenes()
    {
        var beat = new MusicFileData
        {
            id = "legacy", type = MusicFileType.Beat, energy = 35,
            tags = new List<string> { "boom-bap", "jazz", "90s", "organic" },
            genes = new List<AudioGene> { new AudioGene { geneId = "drums", dominance = 100 } }
        };
        MusicDNASystem.EnsureAssetDNA(beat);
        Assert.That(beat.musicDNA.Get("boom_bap"), Is.EqualTo(80));
        Assert.That(beat.musicDNA.Get("jazz_hiphop"), Is.EqualTo(72));
        Assert.That(beat.genes[0].dominance, Is.EqualTo(100));
    }

    [Test]
    public void Effects_ModifySongDnaAndPreserveNegativeMixDelta()
    {
        var source = new MusicDNA();
        source.Set("clarity", 75); source.Set("warmth", 50);
        var result = MusicDNASystem.ApplyMixHistory(source, new[]
        {
            MusicDNASystem.Effect("reverb"),
            MusicDNASystem.Effect("distortion")
        }, out var mix);
        Assert.That(result.Get("clarity"), Is.EqualTo(45));
        Assert.That(result.Get("warmth"), Is.EqualTo(60));
        Assert.That(result.Get("rawness"), Is.EqualTo(25));
        Assert.That(mix.Get("clarity"), Is.EqualTo(-30));
    }

    [Test]
    public void StillAlive_HighOldSchoolDnaScoresAndProducesSpecificFeedback()
    {
        var song = new MusicDNA();
        song.Set("boom_bap", 82); song.Set("jazz_hiphop", 72);
        song.Set("rawness", 78); song.Set("warmth", 70);
        song.Set("swing", 76); song.Set("energy", 45); song.Set("trap", 18);
        song.Set("storytelling", 82); song.Set("struggle", 72);
        song.Set("authenticity", 82); song.Set("introspection", 68);
        var result = SongDNAEvaluationPolicy.Evaluate(song, 92,
            ChapterOneDNATasks.ForIndex(0));
        Assert.That(result.styleMatch, Is.GreaterThan(85));
        Assert.That(result.taskScore, Is.GreaterThan(80));
        CollectionAssert.Contains(result.feedbackKeys, "drums_alive_real_room");
        CollectionAssert.Contains(result.feedbackKeys, "interesting_sample_choice");
    }

    [Test]
    public void StillAlive_TrapLedSongGetsMismatchFeedback()
    {
        var song = new MusicDNA();
        song.Set("trap", 85); song.Set("boom_bap", 20);
        var result = SongDNAEvaluationPolicy.Evaluate(song, 140,
            ChapterOneDNATasks.ForIndex(0));
        CollectionAssert.Contains(result.feedbackKeys, "wrong_sound_trap");
        Assert.That(result.bpmScore, Is.LessThan(50));
    }

    [Test]
    public void Dream_TrapTaggedBeatAndVocalMatchRequiredStyle()
    {
        var beat = new MusicFileData
        {
            type = MusicFileType.Beat,
            tags = new List<string> { "beat", "dark_trap" }
        };
        var vocal = new MusicFileData
        {
            type = MusicFileType.Vocal,
            tags = new List<string> { "vocal", "trap_hook" }
        };

        var song = MusicDNASystem.Combine(new[] { beat, vocal });
        var result = SongDNAEvaluationPolicy.Evaluate(song, 140,
            ChapterOneDNATasks.ForIndex(2));

        Assert.That(song.Get("trap"), Is.GreaterThanOrEqualTo(75));
        Assert.That(result.styleMatch, Is.GreaterThanOrEqualTo(95));
        CollectionAssert.Contains(result.feedbackKeys, "trap_style_match");
        CollectionAssert.DoesNotContain(result.feedbackKeys,
            "wrong_sound_trap");
    }

    [Test]
    public void Dream_NonTrapSourcesReceiveMissingStyleFeedback()
    {
        var song = new MusicDNA();
        song.Set("jazz_hiphop", 85);
        song.Set("boom_bap", 80);

        var result = SongDNAEvaluationPolicy.Evaluate(song, 92,
            ChapterOneDNATasks.ForIndex(2));

        Assert.That(result.styleMatch, Is.LessThan(25));
        CollectionAssert.Contains(result.feedbackKeys, "trap_style_missing");
    }

    [Test]
    public void LyricsDna_UsesNarrativeAndSpecificityForStruggleVerse()
    {
        var analysis = LyricsDNAAnalyzer.Analyze(
            "I was sleeping on the floor.\nDreaming about a better life.\nNobody believed me, but I kept moving forward.", 70);
        Assert.That(analysis.dna.Get("struggle"), Is.GreaterThanOrEqualTo(60));
        Assert.That(analysis.dna.Get("dream"), Is.GreaterThanOrEqualTo(60));
        Assert.That(analysis.dna.Get("hopeful"), Is.GreaterThanOrEqualTo(60));
        Assert.That(analysis.dna.Get("storytelling"), Is.GreaterThan(50));
        Assert.That(analysis.dna.Get("specific_detail"), Is.GreaterThan(30));
    }

    [Test]
    public void LyricsDna_CommercialBoastIsCultureDescriptorNotQualityFailure()
    {
        var analysis = LyricsDNAAnalyzer.Analyze(
            "Money, cars, diamonds. I'm rich, I'm famous, I'm the king.");
        Assert.That(analysis.dna.Get("commercial"), Is.GreaterThan(60));
        Assert.That(analysis.dna.Get("modern_rap"), Is.GreaterThan(45));
        Assert.That(analysis.dna.Get("struggle"), Is.EqualTo(0));
    }

    [Test]
    public void VocalDna_ComposesAudioPerformanceAndLyricsBranches()
    {
        var vocal = new MusicFileData { type = MusicFileType.Vocal,
            audioDNA = new MusicDNA(), performanceDNA = new MusicDNA(),
            lyricsDNA = new MusicDNA(), musicDNA = new MusicDNA() };
        vocal.audioDNA.Set("tone_darkness", 60);
        vocal.performanceDNA.Set("flow", 80);
        vocal.lyricsDNA.Set("storytelling", 85);
        MusicDNASystem.ComposeVocalDNA(vocal);
        Assert.That(vocal.musicDNA.Get("tone_darkness"), Is.EqualTo(60));
        Assert.That(vocal.musicDNA.Get("flow"), Is.EqualTo(80));
        Assert.That(vocal.musicDNA.Get("storytelling"), Is.EqualTo(85));
    }
}
