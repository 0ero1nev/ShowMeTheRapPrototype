using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

public sealed class MissingVocalCommentPolicyTests
{
    [Test]
    public void MissingWithBeatUsesDistinctFirstReactionPool()
    {
        var comments = MissingVocalCommentPolicy.ChineseComments(
            MissingVocalCommentState.MissingWithBeat);

        Assert.That(comments.Count, Is.EqualTo(13));
        CollectionAssert.Contains(comments, "？？？人呢");
        CollectionAssert.Contains(comments, "唱的部分需要会员吗");
        CollectionAssert.Contains(comments, "前奏有点长啊，长到歌都结束了");
        Assert.That(comments.Distinct().Count(), Is.EqualTo(comments.Count));
    }

    [Test]
    public void SilentAndEmptyRecordingsHaveSeparatePools()
    {
        var silent = MissingVocalCommentPolicy.ChineseComments(
            MissingVocalCommentState.NearSilentVocal);
        var empty = MissingVocalCommentPolicy.ChineseComments(
            MissingVocalCommentState.EmptyRecording);

        Assert.That(silent.Count, Is.EqualTo(8));
        Assert.That(empty.Count, Is.EqualTo(6));
        CollectionAssert.Contains(silent, "这 vocal 跟我玩躲猫猫呢");
        CollectionAssert.Contains(empty, "我是不是点开了个空文件");
        Assert.That(silent.Distinct().Count(), Is.EqualTo(silent.Count));
        Assert.That(empty.Distinct().Count(), Is.EqualTo(empty.Count));
        Assert.That(silent.Intersect(empty), Is.Empty);
    }

    [Test]
    public void PickerSkipsAlreadyVisibleComment()
    {
        var first = MissingVocalCommentPolicy.PickChinese(
            MissingVocalCommentState.EmptyRecording, 3);
        var next = MissingVocalCommentPolicy.PickChinese(
            MissingVocalCommentState.EmptyRecording, 3,
            new HashSet<string> { first });

        Assert.That(next, Is.Not.EqualTo(first));
    }
}
