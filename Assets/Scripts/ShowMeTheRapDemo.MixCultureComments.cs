using System;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const float LightMixChaosThreshold = 35f;
    private const float MediumMixChaosThreshold = 55f;
    private const float HeavyMixChaosThreshold = 75f;
    private const int SignatureSoundEstablishedAt = 4;

    // Career memory: a strange inherited sound can become part of the
    // player's public identity instead of resetting after every release.
    private string signatureSoundKey = "";
    private int signatureSoundExposureCount;
    private bool signatureSoundEstablished;

    // Snapshot of the master currently being released. These values live
    // through the result sequence; the career state above is persisted.
    private float currentReleaseMixChaos;
    private int currentReleaseMixGeneration;
    private bool currentReleaseHasSignatureSound;
    private bool currentReleaseMissingEstablishedSignature;
    private int currentReleaseSignatureExposure;
    private bool currentReleaseOverblown808;

    private static readonly string[] LightChaosCommentsEnglish =
    {
        "why is the vocal fighting the beat 😭",
        "wait this lowkey works",
        "808 is eating EVERYTHING",
        "turn the anime girl DOWN bro",
        "nah keep the anime girl",
        "this mix got 4 songs playing at once",
        "i can hear the potential",
        "why is everything so loud",
        "bro discovered compression",
        "kick fighting for its life"
    };

    private static readonly string[] LightChaosCommentsChinese =
    {
        "人声怎么跟 Beat 打起来了 😭",
        "等下，好像还真有点东西",
        "我只能听到808",
        "哥们把那个二次元女声调小点吧",
        "别，二次元女声留着",
        "这混音怎么像四首歌一起放",
        "能听出来还是有潜力的",
        "为什么所有东西都这么响",
        "哥们刚发现压缩器",
        "Kick 已经听不到了"
    };

    private static readonly string[] MediumChaosCommentsEnglish =
    {
        "is this rage bait",
        "this is either genius or complete ass",
        "bro mixed this on a microwave",
        "why did it change genres halfway through",
        "what the fuck am i listening to",
        "unironically hard",
        "DO NOT let him cook again",
        "let him cook",
        "i hate this",
        "listened again. i get it now",
        "this ruined my day 8/10",
        "why does it kinda slap tho",
        "never touch a DAW again",
        "drop this immediately"
    };

    private static readonly string[] MediumChaosCommentsChinese =
    {
        "这是故意来骗骂的吗",
        "要么是天才，要么是纯垃圾",
        "哥们用微波炉混的吧",
        "怎么放一半突然换了个曲风",
        "我他妈到底在听什么",
        "不开玩笑，居然真挺狠",
        "别再让他做歌了",
        "让他做",
        "我讨厌这个",
        "又听了一遍。现在我懂了",
        "毁了我一天，8/10",
        "但为什么莫名还挺爽",
        "求你这辈子别再碰 DAW",
        "立刻发出来"
    };

    private static readonly string[] HeavyChaosCommentsEnglish =
    {
        "this isn't even music anymore",
        "ahead of its time",
        "we are NOT ready for this",
        "music 2 just dropped",
        "bro invented a new genre by accident",
        "sounds like 7 tabs playing at once",
        "my headphones are scared",
        "0:23 changed me as a person",
        "what happened at 0:23 😭",
        "delete this before people find it",
        "I need this on Sound Rain NOW",
        "this killed music",
        "this saved music"
    };

    private static readonly string[] HeavyChaosCommentsChinese =
    {
        "这已经不能算音乐了",
        "太超前了",
        "我们还没准备好接受这个",
        "音乐2.0刚刚诞生",
        "哥们不小心发明了个新曲风",
        "像浏览器七个标签页同时在放东西",
        "我的耳机害怕了",
        "0:23 改变了我的人生",
        "0:23 到底发生了什么 😭",
        "趁还没人发现赶紧删了",
        "我现在就要在 Sound Rain 听到这个",
        "这首歌杀死了中文说唱",
        "这首歌拯救了华语乐坛"
    };

    private static readonly string[] MultiGenerationCommentsEnglish =
    {
        "HE DID THE THING AGAIN",
        "NOT THAT SOUND AGAIN 😭",
        "there's that fucked up vocal again",
        "I knew it was [NAME] in 2 seconds",
        "bro built a whole career around one audio glitch",
        "the shitty clipping is kinda iconic now",
        "please never fix your mix",
        "new fans won't understand",
        "old [NAME] was better",
        "this is the most [NAME] song ever",
        "he can't keep getting away with this",
        "THE SOUND 🔥🔥🔥🔥"
    };

    private static readonly string[] MultiGenerationCommentsChinese =
    {
        "他又整那个了",
        "怎么又是那个声音 😭",
        "那个鬼畜人声又来了",
        "两秒我就知道是 [NAME]",
        "哥们靠一个音频 bug 混出整个职业生涯",
        "那个破爆音现在居然有点标志性了",
        "求你千万别把混音修正常",
        "新粉不会懂的",
        "还是以前的 [NAME] 好",
        "这绝对是最 [NAME] 的一首歌",
        "不能再让他这么混下去了",
        "那个声音来了 🔥🔥🔥🔥"
    };

    private static readonly string[] MissingSignatureCommentsEnglish =
    {
        "where tf is the sound",
        "came here for the sound. disappointed.",
        "bro forgot what made him famous"
    };

    private static readonly string[] MissingSignatureCommentsChinese =
    {
        "那个声音他妈去哪了",
        "就是为了那个声音来的。失望。",
        "哥们忘了自己当初怎么火的了。"
    };

    private void PrepareMixCultureRelease(MusicFileData mix)
    {
        currentReleaseMixChaos = 0f;
        currentReleaseMixGeneration = 0;
        currentReleaseHasSignatureSound = false;
        currentReleaseMissingEstablishedSignature = false;
        currentReleaseSignatureExposure = 0;
        currentReleaseOverblown808 = IsOverblown808Release(mix);
        if (mix == null || mix.type != MusicFileType.FullMix) return;

        currentReleaseMixChaos = Mathf.Clamp(mix.chaos, 0f, 100f);
        currentReleaseMixGeneration = Mathf.Max(0, mix.generation);
        var candidate = FindSignatureSoundCandidate(mix);

        if (string.IsNullOrWhiteSpace(signatureSoundKey))
        {
            if (currentReleaseMixChaos < LightMixChaosThreshold ||
                string.IsNullOrWhiteSpace(candidate)) return;
            signatureSoundKey = candidate;
            signatureSoundExposureCount = 1;
            currentReleaseHasSignatureSound = true;
        }
        else if (MixContainsSignatureSound(mix, signatureSoundKey))
        {
            currentReleaseHasSignatureSound = true;
            signatureSoundExposureCount++;
        }
        else if (!signatureSoundEstablished &&
                 currentReleaseMixChaos >= LightMixChaosThreshold &&
                 !string.IsNullOrWhiteSpace(candidate))
        {
            // Before the audience has named the bit, let a newer recurring
            // accident replace a one-off sound that never returned.
            signatureSoundKey = candidate;
            signatureSoundExposureCount = 1;
            currentReleaseHasSignatureSound = true;
        }
        else
        {
            currentReleaseMissingEstablishedSignature =
                signatureSoundEstablished;
        }

        if (signatureSoundExposureCount >= SignatureSoundEstablishedAt)
            signatureSoundEstablished = true;
        currentReleaseSignatureExposure = signatureSoundExposureCount;
    }

    private bool IsOverblown808Release(MusicFileData mix)
    {
        if (mix == null) return false;
        var denseCurrentPattern = !string.IsNullOrWhiteSpace(
                                      currentBeatMusicFileId) &&
                                  string.Equals(mix.id, currentBeatMusicFileId,
                                      StringComparison.OrdinalIgnoreCase) &&
                                  bassTrackUnlocked &&
                                  CountReleasePatternHits(4) >= 8;
        if (denseCurrentPattern) return true;

        var bassDominance = MixGeneticsSystem.Dominance(mix.genes, "808");
        return bassDominance >= 16f &&
               (mix.energy >= 82f || mix.aggression >= 80f ||
                mix.chaos >= MediumMixChaosThreshold);
    }

    private static string FindSignatureSoundCandidate(MusicFileData mix)
    {
        if (mix?.genes == null) return "";
        AudioGene strongest = null;
        foreach (var gene in mix.genes)
        {
            if (gene == null || gene.dominance < 6f ||
                !IsSignatureSoundGene(gene.geneId)) continue;
            if (strongest == null || gene.dominance > strongest.dominance)
                strongest = gene;
        }
        return strongest == null ? "" : SignatureSoundKey(strongest);
    }

    private static bool MixContainsSignatureSound(MusicFileData mix,
        string key)
    {
        if (mix?.genes == null || string.IsNullOrWhiteSpace(key)) return false;
        foreach (var gene in mix.genes)
            if (gene != null && gene.dominance >= 6f &&
                string.Equals(SignatureSoundKey(gene), key,
                    StringComparison.OrdinalIgnoreCase))
                return true;
        return false;
    }

    private static string SignatureSoundKey(AudioGene gene)
    {
        return (gene.sourceId ?? "legacy_source") + "|" +
               (gene.geneId ?? "unknown");
    }

    private static bool IsSignatureSoundGene(string geneId)
    {
        if (string.IsNullOrWhiteSpace(geneId)) return false;
        switch (geneId.Trim().ToLowerInvariant())
        {
            case "anime":
            case "cute":
            case "glitch":
            case "hyperpop":
            case "internet":
            case "distortion":
            case "sample":
            case "adlib":
                return true;
            default:
                return false;
        }
    }

    private void AddMixCultureReleaseComments()
    {
        if (currentReleaseOverblown808)
            AddOverblown808Comments();

        if (currentReleaseMixChaos >= LightMixChaosThreshold)
            AddMixCultureComment(PickChaosComment(), 90,
                "ChaosMix", "mix");

        if (currentReleaseMixGeneration >= 2 &&
            (currentReleaseMixChaos >= LightMixChaosThreshold ||
             currentReleaseHasSignatureSound))
            AddMixCultureComment(PickLocalizedMixCultureLine(
                MultiGenerationCommentsChinese,
                MultiGenerationCommentsEnglish), 91,
                "MultiGenerationMixCulture", "mix");

        if (currentReleaseMissingEstablishedSignature)
        {
            AddMixCultureComment(PickLocalizedMixCultureLine(
                MissingSignatureCommentsChinese,
                MissingSignatureCommentsEnglish), 92,
                "MissingSignatureSound", "weird_sound");
            return;
        }

        if (!currentReleaseHasSignatureSound) return;
        string comment;
        if (currentReleaseSignatureExposure <= 1)
            comment = SettingsText("哥们那是什么鬼声音 💀",
                "bro what is that sound 💀");
        else if (currentReleaseSignatureExposure < SignatureSoundEstablishedAt)
            comment = SettingsText("怎么又是那个声音",
                "NOT THAT SOUND AGAIN");
        else
            comment = PickLocalizedMixCultureLine(
                MultiGenerationCommentsChinese,
                MultiGenerationCommentsEnglish);
        AddMixCultureComment(comment, 93,
            "SignatureSound", "weird_sound");
    }

    private void AddOverblown808Comments()
    {
        var comments = UsesEnglishContent()
            ? new System.Collections.Generic.List<string>
            {
                "808",
                "808????",
                "BRO",
                "turn it down",
                "MY SPEAKERS",
                "my headphones exploded",
                "the neighbors heard it too",
                "turn that shit DOWN",
                "808 louder than the song",
                "my desk is moving",
                "bass boosted ass beat",
                "earthquake update"
            }
            : new System.Collections.Generic.List<string>
            {
                "808",
                "808？？？？",
                "哥们",
                "小点小点",
                "我的音箱",
                "耳机炸了",
                "邻居也听见了",
                "快把它调小",
                "808 比整首歌都响",
                "我的桌子在动",
                "这 Beat 的低音开到爆了",
                "地震更新"
            };
        const int commentsPerRelease = 3;
        for (var index = 0; index < commentsPerRelease; index++)
        {
            if (liveComments.Count >= releaseCommentTarget) return;
            var choice = UnityEngine.Random.Range(0, comments.Count);
            AddMixCultureComment(comments[choice], 100 + index,
                "Overblown808", "bass");
            comments.RemoveAt(choice);
        }
    }

    private string PickChaosComment()
    {
        if (currentReleaseMixChaos >= HeavyMixChaosThreshold)
            return PickLocalizedMixCultureLine(HeavyChaosCommentsChinese,
                HeavyChaosCommentsEnglish);
        if (currentReleaseMixChaos >= MediumMixChaosThreshold)
            return PickLocalizedMixCultureLine(MediumChaosCommentsChinese,
                MediumChaosCommentsEnglish);
        return PickLocalizedMixCultureLine(LightChaosCommentsChinese,
            LightChaosCommentsEnglish);
    }

    private string PickLocalizedMixCultureLine(string[] chinese,
        string[] english)
    {
        var pool = UsesEnglishContent() ? english : chinese;
        var line = pool[UnityEngine.Random.Range(0, pool.Length)];
        return line.Replace("[NAME]", DisplayPlayerId());
    }

    private void AddMixCultureComment(string comment, int sequence,
        string eventName, string occupiedFamily)
    {
        if (liveComments.Count >= releaseCommentTarget) return;
        var persona = UnityEngine.Random.value < .5f
            ? CommentPersona.Casual : CommentPersona.Hater;
        AddReleaseComment(PickCommentAuthor(persona, sequence), persona,
            comment, false, SpecialEventTrace(eventName, occupiedFamily,
                "ShowMeTheRapDemo.MixCultureComments.cs"));
    }
}
