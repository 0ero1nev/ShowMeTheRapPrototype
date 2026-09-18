using System;
using System.Collections.Generic;

public sealed class ArrowSpawner
{
    private readonly List<ArrowNote> notes = new List<ArrowNote>();
    private int nextSpawnIndex;

    public ArrowSpawner(float leadTime = 2f)
    {
        LeadTime = Math.Max(.1f, leadTime);
    }

    public float LeadTime { get; }
    public IReadOnlyList<ArrowNote> Notes => notes;

    public void Load(IEnumerable<LivehouseChartEvent> chart,
        float songLength)
    {
        notes.Clear();
        nextSpawnIndex = 0;
        if (chart == null) return;

        var id = 0;
        foreach (var chartEvent in chart)
        {
            if (chartEvent == null || chartEvent.time < 0f ||
                chartEvent.time > songLength ||
                !ArrowNote.TryParseDirection(chartEvent.direction,
                    out var direction))
                continue;
            var noteLeadTime = chartEvent.leadTime > .1f
                ? chartEvent.leadTime : LeadTime;
            notes.Add(new ArrowNote(id++, chartEvent.time, direction,
                noteLeadTime));
        }
        notes.Sort((left, right) => left.HitTime.CompareTo(right.HitTime));
    }

    public void Advance(float songTime)
    {
        while (nextSpawnIndex < notes.Count &&
               notes[nextSpawnIndex].HitTime -
               notes[nextSpawnIndex].LeadTime <= songTime)
        {
            notes[nextSpawnIndex].Spawned = true;
            nextSpawnIndex++;
        }
    }

    public void Reset()
    {
        nextSpawnIndex = 0;
        for (var index = 0; index < notes.Count; index++)
        {
            var note = notes[index];
            note.Spawned = false;
            note.Resolved = false;
            note.Judgement = LivehouseJudgement.None;
            note.TimingError = 0f;
        }
    }
}
