using System;
using System.Collections.Generic;

public enum MissingVocalCommentState
{
    MissingWithBeat,
    NearSilentVocal,
    EmptyRecording
}

/// <summary>
/// First-reaction forum language for releases whose audible center is absent.
/// These are deliberately written as unrelated comment-section impulses, not
/// alternate technical descriptions of the same audio fact.
/// </summary>
public static class MissingVocalCommentPolicy
{
    private static readonly string[] MissingWithBeatChinese =
    {
        "？？？人呢",
        "我还在等他开口",
        "听完了，所以 rapper 在哪",
        "这不是伴奏试听吗",
        "哥们把自己静音了",
        "我音量都拉满了还是没等到人",
        "前奏有点长啊，长到歌都结束了",
        "唱的部分需要会员吗",
        "我以为我耳机坏了",
        "等等，这首有 vocal 吗",
        "歌词呢，被吃了？",
        "不是，你倒是唱啊",
        "听了半天等一个人出现"
    };

    private static readonly string[] NearSilentVocalChinese =
    {
        "有人听见他在唱什么吗",
        "声音是不是开太小了",
        "我隐约感觉这里有个人",
        "人声搁哪藏着呢",
        "这 vocal 跟我玩躲猫猫呢",
        "Beat 这么大声是怕我听见你吗",
        "我把音量拉满终于找到人了",
        "有种歌手在隔壁房间录的感觉"
    };

    private static readonly string[] EmptyRecordingChinese =
    {
        "我是不是点开了个空文件",
        "？？？",
        "这首主打一个安静",
        "我耳机坏了？",
        "有人听到东西了吗",
        "不是，歌呢"
    };

    public static IReadOnlyList<string> ChineseComments(
        MissingVocalCommentState state)
    {
        switch (state)
        {
            case MissingVocalCommentState.NearSilentVocal:
                return NearSilentVocalChinese;
            case MissingVocalCommentState.EmptyRecording:
                return EmptyRecordingChinese;
            default:
                return MissingWithBeatChinese;
        }
    }

    public static string PickChinese(MissingVocalCommentState state, int seed,
        ISet<string> excluded = null)
    {
        var pool = ChineseComments(state);
        var start = (seed & int.MaxValue) % pool.Count;
        for (var offset = 0; offset < pool.Count; offset++)
        {
            var candidate = pool[(start + offset) % pool.Count];
            if (excluded == null || !excluded.Contains(candidate))
                return candidate;
        }
        return pool[start];
    }
}
