using System;

public enum LivehouseDirection
{
    Up,
    Down,
    Left,
    Right
}

public enum LivehouseJudgement
{
    None,
    Perfect,
    Good,
    Miss
}

[Serializable]
public sealed class LivehouseChartEvent
{
    public float time;
    public string direction;
    public float leadTime;
}

[Serializable]
public sealed class LivehouseSongChart
{
    public LivehouseChartEvent[] notes = Array.Empty<LivehouseChartEvent>();
}

public sealed class ArrowNote
{
    public ArrowNote(int id, float hitTime, LivehouseDirection direction,
        float leadTime)
    {
        Id = id;
        HitTime = hitTime;
        Direction = direction;
        LeadTime = Math.Max(.1f, leadTime);
    }

    public int Id { get; }
    public float HitTime { get; }
    public LivehouseDirection Direction { get; }
    public float LeadTime { get; }
    public bool Spawned { get; internal set; }
    public bool Resolved { get; internal set; }
    public LivehouseJudgement Judgement { get; internal set; }
    public float TimingError { get; internal set; }

    public static bool TryParseDirection(string value,
        out LivehouseDirection direction)
    {
        switch ((value ?? string.Empty).Trim().ToLowerInvariant())
        {
            case "up":
                direction = LivehouseDirection.Up;
                return true;
            case "down":
                direction = LivehouseDirection.Down;
                return true;
            case "left":
                direction = LivehouseDirection.Left;
                return true;
            case "right":
                direction = LivehouseDirection.Right;
                return true;
            default:
                direction = LivehouseDirection.Up;
                return false;
        }
    }
}
