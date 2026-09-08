using System;

public static class ReleaseGradeComedyPolicy
{
    public static string Pick(string grade, bool english, int seed)
    {
        var pool = Pool(grade, english);
        var index = (int)(Math.Abs((long)seed) % pool.Length);
        return pool[index];
    }

    public static string[] Pool(string grade, bool english)
    {
        grade = string.IsNullOrWhiteSpace(grade)
            ? "D" : grade.Trim().ToUpperInvariant();
        if (english)
        {
            switch (grade)
            {
                case "S":
                    return new[]
                    {
                        "So you were pretending to sound bad before?",
                        "Lock the door before another label hears this.",
                        "Fine. We are keeping the microphone."
                    };
                case "A":
                    return new[]
                    {
                        "If you had rapped like this sooner, we would still have at least two microphones."
                    };
                case "B":
                    return new[]
                    {
                        "Apparently alcohol and cigarettes do help rap after all."
                    };
                case "C":
                    return new[]
                    {
                        "Releasing it wastes bandwidth. Not releasing it wastes storage."
                    };
                default:
                    return new[]
                    {
                        "You dared to rap it. I did not dare to listen.",
                        "The mix engineer finished the mix and left the mortal plane.",
                        "I should have shipped the microphone yesterday."
                    };
            }
        }

        switch (grade)
        {
            case "S":
                return new[]
                {
                    "所以你以前难听都是装的？",
                    "先把门锁上，别让隔壁厂牌听见。",
                    "这次先不卖麦克风了。"
                };
            case "A":
                return new[]
                {
                    "你早这么唱，我们现在至少还能有两个麦克风。"
                };
            case "B":
                return new[]
                {
                    "看来酒精和烟草对说唱也有点帮助。"
                };
            case "C":
                return new[]
                {
                    "发了浪费流量，不发浪费内存。"
                };
            default:
                return new[]
                {
                    "你敢唱，我都不敢听。",
                    "混音师混完圆寂了。",
                    "我应该昨天就把麦克风寄走的。"
                };
        }
    }
}
