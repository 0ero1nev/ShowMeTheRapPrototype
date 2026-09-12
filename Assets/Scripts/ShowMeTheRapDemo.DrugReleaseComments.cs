using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private static readonly string[][] DrugReleaseCommentsChinese =
    {
        new string[0],
        new[]
        {
            "1:24 那里是不是突然慢了一下",
            "这首听着有点怪，但说不上来",
            "那个回声是故意的吗"
        },
        new[]
        {
            "这首怎么感觉一直在飘",
            "为什么每隔一会儿声音就开始融化",
            "这个混音状态有点奇怪",
            "你到底在这首歌里加了什么东西"
        },
        new[]
        {
            "哥们录这首的时候真的还好吗",
            "这首听起来像 DAW 自己开始做梦了",
            "到底什么创作状态能做出这个",
            "你到底在这首歌里加了什么东西"
        },
        new[]
        {
            "这到底磕了多少写出来的",
            "制作人还活着吗",
            "这不是 off beat，这是 off reality",
            "我不知道他吃了什么，但显然不是吃少了",
            "你到底在这首歌里加了什么东西"
        }
    };

    private static readonly string[][] DrugReleaseCommentsEnglish =
    {
        new string[0],
        new[]
        {
            "did the track just slow down around 1:24",
            "something feels weird here and I can't place it",
            "was that echo intentional"
        },
        new[]
        {
            "why does the whole track feel like it's floating",
            "the sound keeps melting every few bars",
            "something is seriously odd about this mix",
            "what did you put in this song"
        },
        new[]
        {
            "was bro actually okay when he recorded this",
            "this sounds like the DAW started dreaming",
            "what state do you have to be in to make this",
            "what did you put in this song"
        },
        new[]
        {
            "how much did he take before making this",
            "is the producer still alive",
            "this isn't off beat, it's off reality",
            "I don't know what he took but it wasn't a small amount",
            "what did you put in this song"
        }
    };

    private static readonly string[] DrugReleaseCommentAuthors =
    {
        "@phase_error", "@signal_lost", "@bufferingirl", "@redline.wav"
    };

    private static readonly CommentPersona[] DrugReleaseCommentPersonas =
    {
        CommentPersona.Casual, CommentPersona.RapHead,
        CommentPersona.Casual, CommentPersona.Hater
    };

    private static int DrugReleaseCommentCount(int doseLevel, int seed)
    {
        switch (Mathf.Clamp(doseLevel, 0, 4))
        {
            case 2: return 1;
            case 3: return 2 + ((seed & int.MaxValue) % 2);
            case 4: return 3 + (((seed & int.MaxValue) / 17) % 2);
            default: return 0;
        }
    }

    private static bool ShouldAddDrugReleaseComment(MusicFileData song)
    {
        var level = SongAlteredStateLevel(song);
        var seed = song?.drugFx?.seed ?? StableCommentSeed(song?.id ?? "");
        return DrugReleaseCommentCount(level, seed) > 0;
    }

    private void AddDrugReleaseComments()
    {
        var song = SelectedReleaseMusicFile();
        var level = SongAlteredStateLevel(song);
        if (level <= 0) return;

        var pool = UsesEnglishContent()
            ? DrugReleaseCommentsEnglish[level]
            : DrugReleaseCommentsChinese[level];
        if (pool == null || pool.Length == 0) return;
        var seed = song?.drugFx?.seed ?? StableCommentSeed(song?.id ?? "");
        var desiredCount = DrugReleaseCommentCount(level, seed);
        if (desiredCount <= 0) return;
        // Reserve the full altered-state band even when earlier authored
        // comments have already occupied the original feed target.
        releaseCommentTarget = Mathf.Max(releaseCommentTarget,
            liveComments.Count + desiredCount);
        var count = Mathf.Min(desiredCount, pool.Length);
        var first = (seed & int.MaxValue) % pool.Length;
        for (var offset = 0; offset < count; offset++)
        {
            var authorIndex = offset % DrugReleaseCommentAuthors.Length;
            AddReleaseComment(DrugReleaseCommentAuthors[authorIndex],
                DrugReleaseCommentPersonas[authorIndex],
                pool[(first + offset) % pool.Length], false,
                SpecialEventTrace("AlteredSong", "mix",
                    "AddDrugReleaseComments"));
        }
    }
}
