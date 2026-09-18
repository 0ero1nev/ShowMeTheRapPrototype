using System;
using System.Collections.Generic;

public sealed class LivePerformanceManager
{
    public const float PerfectWindow = .1f;
    public const float GoodWindow = .25f;
    public const int PerfectScore = 300;
    public const int GoodScore = 150;
    private const float ChordTimeEpsilon = .001f;

    public LivePerformanceManager(float noteLeadTime = 2f)
    {
        Spawner = new ArrowSpawner(noteLeadTime);
        Audience = new AudienceReactionController();
    }

    public ArrowSpawner Spawner { get; }
    public AudienceReactionController Audience { get; }
    public int Score { get; private set; }
    public int Combo { get; private set; }
    public int MaxCombo { get; private set; }
    public int PerfectCount { get; private set; }
    public int GoodCount { get; private set; }
    public int MissCount { get; private set; }
    public LivehouseJudgement LastJudgement { get; private set; }
    public LivehouseDirection LastDirection { get; private set; }
    public int LastDirectionMask { get; private set; }
    public float LastJudgementSongTime { get; private set; } = -10f;

    public void Start(IEnumerable<LivehouseChartEvent> chart,
        float songLength)
    {
        Spawner.Load(LoopChartThroughSong(chart, songLength), songLength);
        ResetScore();
    }

    private IEnumerable<LivehouseChartEvent> LoopChartThroughSong(
        IEnumerable<LivehouseChartEvent> chart, float songLength)
    {
        if (chart == null) return Array.Empty<LivehouseChartEvent>();
        var rawPattern = new List<LivehouseChartEvent>();
        var lastTime = 0f;
        foreach (var chartEvent in chart)
        {
            if (chartEvent == null) continue;
            rawPattern.Add(chartEvent);
            if (chartEvent.time > lastTime) lastTime = chartEvent.time;
        }
        if (rawPattern.Count == 0 || lastTime <= 0f) return rawPattern;

        rawPattern.Sort((left, right) => left.time.CompareTo(right.time));
        var pattern = new List<LivehouseChartEvent>(rawPattern.Count);
        var lastAcceptedTime = -10f;
        for (var index = 0; index < rawPattern.Count; index++)
        {
            var chartEvent = rawPattern[index];
            // V1 should feel like performing a verse, not reading a dense
            // arcade chart. Keep exact-time pairs because they are authored
            // chords, while thinning separate beats to roughly one per second.
            var gap = chartEvent.time - lastAcceptedTime;
            if (gap < .85f && Math.Abs(gap) > ChordTimeEpsilon) continue;
            pattern.Add(chartEvent);
            if (gap > ChordTimeEpsilon)
                lastAcceptedTime = chartEvent.time;
        }

        // SongChart is an authored fixed phrase. Repeat that phrase instead
        // of leaving the rest of a player-created song empty after 31.5s.
        var cycleLength = lastTime + .5f;
        var expanded = new List<LivehouseChartEvent>(pattern.Count *
            Math.Max(1, (int)Math.Ceiling(songLength / cycleLength)));
        var beatIndex = 0;
        for (var offset = 0f; offset < songLength; offset += cycleLength)
        {
            for (var index = 0; index < pattern.Count; index++)
            {
                var source = pattern[index];
                var time = source.time + offset;
                if (time > songLength) continue;
                var progress = songLength <= 0f ? 0f : time / songLength;
                var leadTime = ProgressiveLeadTime(progress);
                expanded.Add(new LivehouseChartEvent
                {
                    time = time,
                    direction = source.direction,
                    leadTime = leadTime
                });
                if (ShouldAddChord(songLength, time, progress, beatIndex) &&
                    ArrowNote.TryParseDirection(source.direction,
                        out var primary))
                {
                    expanded.Add(new LivehouseChartEvent
                    {
                        time = time,
                        direction = ChordPartner(primary).ToString()
                            .ToLowerInvariant(),
                        leadTime = leadTime
                    });
                }
                beatIndex++;
            }
        }
        return expanded;
    }

    private float ProgressiveLeadTime(float progress)
    {
        if (progress < .35f) return Spawner.LeadTime;
        var normalized = Math.Min(1f, (progress - .35f) / .65f);
        return Math.Max(.95f, Spawner.LeadTime - normalized * .9f);
    }

    private static bool ShouldAddChord(float songLength, float songTime,
        float progress, int beatIndex)
    {
        if (songLength < 5f) return false;

        // Make double-key beats visible early enough to be discovered even
        // in short player-created songs. Longer songs introduce them after
        // roughly six seconds, while short songs begin around 30% progress.
        var chordStart = Math.Min(6f, songLength * .30f);
        if (songTime < chordStart) return false;

        // The first difficulty stage adds one chord every four beats. The
        // final third doubles their frequency so the set still ramps up.
        var interval = progress >= .70f ? 2 : 4;
        return (beatIndex + 1) % interval == 0;
    }

    private static LivehouseDirection ChordPartner(
        LivehouseDirection direction)
    {
        switch (direction)
        {
            case LivehouseDirection.Up: return LivehouseDirection.Right;
            case LivehouseDirection.Right: return LivehouseDirection.Down;
            case LivehouseDirection.Down: return LivehouseDirection.Left;
            default: return LivehouseDirection.Up;
        }
    }

    public void Restart()
    {
        Spawner.Reset();
        ResetScore();
    }

    public void Update(float songTime)
    {
        Spawner.Advance(songTime);
        var notes = Spawner.Notes;
        for (var index = 0; index < notes.Count; index++)
        {
            var note = notes[index];
            if (!note.Spawned || note.Resolved ||
                songTime <= note.HitTime + GoodWindow)
                continue;
            ResolveGroup(UnresolvedGroupAt(note.HitTime),
                LivehouseJudgement.Miss, songTime - note.HitTime, songTime);
        }
    }

    public LivehouseJudgement Judge(LivehouseDirection direction,
        float songTime)
    {
        return Judge(new[] { direction }, songTime);
    }

    public LivehouseJudgement Judge(
        IReadOnlyList<LivehouseDirection> directions, float songTime)
    {
        if (directions == null || directions.Count == 0)
            return LivehouseJudgement.None;
        Spawner.Advance(songTime);
        ArrowNote nearest = null;
        var nearestDistance = float.MaxValue;
        var notes = Spawner.Notes;
        for (var index = 0; index < notes.Count; index++)
        {
            var note = notes[index];
            if (!note.Spawned || note.Resolved) continue;
            var distance = Math.Abs(songTime - note.HitTime);
            if (distance >= nearestDistance) continue;
            nearest = note;
            nearestDistance = distance;
        }

        if (nearest == null) return LivehouseJudgement.None;
        var group = UnresolvedGroupAt(nearest.HitTime);
        var matched = 0;
        var wrongDirection = false;
        for (var inputIndex = 0; inputIndex < directions.Count; inputIndex++)
        {
            var found = false;
            for (var noteIndex = 0; noteIndex < group.Count; noteIndex++)
            {
                if (group[noteIndex].Direction != directions[inputIndex])
                    continue;
                found = true;
                break;
            }
            if (found) matched++;
            else wrongDirection = true;
        }

        // For a chord, allow the second physical key to arrive a few frames
        // later. The unresolved chord will naturally Miss after GoodWindow.
        if (group.Count > 1 && !wrongDirection && matched > 0 &&
            matched < group.Count && nearestDistance <= GoodWindow)
            return LivehouseJudgement.None;

        var exactInput = !wrongDirection && matched == group.Count &&
                         directions.Count == group.Count;
        var judgement = !exactInput || nearestDistance > GoodWindow
            ? LivehouseJudgement.Miss
            : nearestDistance <= PerfectWindow + .0001f
                ? LivehouseJudgement.Perfect
                : LivehouseJudgement.Good;
        ResolveGroup(group, judgement, songTime - nearest.HitTime, songTime);
        return judgement;
    }

    public void Complete(float songTime)
    {
        var notes = Spawner.Notes;
        for (var index = 0; index < notes.Count; index++)
        {
            var note = notes[index];
            if (!note.Resolved)
                ResolveGroup(UnresolvedGroupAt(note.HitTime),
                    LivehouseJudgement.Miss,
                    songTime - note.HitTime, songTime);
        }
    }

    private List<ArrowNote> UnresolvedGroupAt(float hitTime)
    {
        var group = new List<ArrowNote>(2);
        var notes = Spawner.Notes;
        for (var index = 0; index < notes.Count; index++)
        {
            var note = notes[index];
            if (note.Resolved || Math.Abs(note.HitTime - hitTime) >
                ChordTimeEpsilon)
                continue;
            group.Add(note);
        }
        return group;
    }

    private void ResetScore()
    {
        Score = 0;
        Combo = 0;
        MaxCombo = 0;
        PerfectCount = 0;
        GoodCount = 0;
        MissCount = 0;
        LastJudgement = LivehouseJudgement.None;
        LastDirectionMask = 0;
        LastJudgementSongTime = -10f;
        Audience.Reset();
    }

    private void ResolveGroup(IReadOnlyList<ArrowNote> group,
        LivehouseJudgement judgement,
        float timingError, float songTime)
    {
        if (group == null || group.Count == 0) return;
        LastDirectionMask = 0;
        for (var index = 0; index < group.Count; index++)
        {
            var note = group[index];
            note.Resolved = true;
            note.Judgement = judgement;
            note.TimingError = timingError;
            LastDirectionMask |= 1 << (int)note.Direction;
        }
        LastJudgement = judgement;
        LastDirection = group[0].Direction;
        LastJudgementSongTime = songTime;
        var scoreMultiplier = group.Count > 1 ? 1.5f : 1f;

        switch (judgement)
        {
            case LivehouseJudgement.Perfect:
                PerfectCount++;
                Combo++;
                Score += (int)Math.Round(PerfectScore * scoreMultiplier);
                MaxCombo = Math.Max(MaxCombo, Combo);
                Audience.OnHit(Combo);
                break;
            case LivehouseJudgement.Good:
                GoodCount++;
                Combo++;
                Score += (int)Math.Round(GoodScore * scoreMultiplier);
                MaxCombo = Math.Max(MaxCombo, Combo);
                Audience.OnHit(Combo);
                break;
            case LivehouseJudgement.Miss:
                MissCount++;
                Combo = 0;
                Audience.OnMiss();
                break;
        }
    }
}
