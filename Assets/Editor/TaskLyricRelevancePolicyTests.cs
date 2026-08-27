using NUnit.Framework;

public sealed class TaskLyricRelevancePolicyTests
{
    [Test]
    public void CompletelyUnrelatedLyricsCannotReachB()
    {
        const string unrelated = "今天吃面然后坐地铁 天气不错准备回家";
        var relevance = TaskLyricRelevancePolicy.Score(0, unrelated);

        Assert.That(relevance, Is.LessThan(16));
        Assert.That(TaskLyricRelevancePolicy.ApplyToTaskRating(100, relevance),
            Is.LessThan(35));
    }

    [Test]
    public void APassingAudioScoreStillFallsToDWhenTheSongIsOffBrief()
    {
        Assert.That(TaskLyricRelevancePolicy.ApplyToTaskRating(72, 0),
            Is.EqualTo(34));
    }

    [TestCase(0, "灯还亮着 证明我们还活着 名字和声音从地下室继续传播")]
    [TestCase(1, "那年地下室的灯光和旧墙 记得街区过去的故事")]
    [TestCase(2, "现在两手空空 以后我要站上舞台 亲手证明我的梦想")]
    [TestCase(3, "钥匙和外套留在房间 照片提醒我那段回忆还没放下")]
    [TestCase(5, "别担心妈妈 我很好 欠下的房租和坏消息等成功以后再说")]
    [TestCase(6, "不要香菜 外卖员别拉黑我 这单迟到我还在门口等你回来")]
    [TestCase(7, "便利店凌晨停电 最后一根烤肠还在发光 这是史诗般的告别")]
    [TestCase(8, "再睡五分钟 闹钟和早晨都是敌人 今天迟到不是我的错")]
    [TestCase(9, "现金还是扫码 二十元预算也要让Logo和品牌听起来很贵")]
    public void OnBriefChineseLyricsClearThePassingRelevanceBand(
        int taskIndex, string lyrics)
    {
        Assert.That(TaskLyricRelevancePolicy.Score(taskIndex, lyrics),
            Is.GreaterThanOrEqualTo(60));
    }

    [Test]
    public void EnglishLyricsAreScoredAgainstTheSameTaskMeaning()
    {
        var relevance = TaskLyricRelevancePolicy.Score(0,
            "The basement lights are on, the label is still alive, " +
            "and our sound will survive.");

        Assert.That(relevance, Is.GreaterThanOrEqualTo(75));
    }

    [Test]
    public void MerelyRepeatingTheRequiredPhraseDoesNotEarnB()
    {
        var relevance = TaskLyricRelevancePolicy.Score(0,
            "还活着 还活着 还活着");

        Assert.That(relevance, Is.EqualTo(40));
        Assert.That(TaskLyricRelevancePolicy.ApplyToTaskRating(100, relevance),
            Is.EqualTo(57));
    }

    [Test]
    public void HighRelevanceDoesNotArtificiallyCapAStrongSong()
    {
        Assert.That(TaskLyricRelevancePolicy.ApplyToTaskRating(92, 100),
            Is.GreaterThanOrEqualTo(88));
    }
}
