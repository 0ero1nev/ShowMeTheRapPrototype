public enum TaskReleaseReadiness
{
    Ready,
    MissingLyricsAndRecording,
    MissingLyrics,
    MissingRecording,
    MissingEmoBoySources
}

public static class TaskReleaseReadinessPolicy
{
    public static bool HasCompleteLyricDraft(string lyricDraft)
    {
        if (string.IsNullOrWhiteSpace(lyricDraft)) return false;
        var lines = lyricDraft.Replace("\r\n", "\n").Replace('\r', '\n')
            .Split('\n');
        var completedLines = 0;
        for (var index = 0; index < lines.Length; index++)
            if (!string.IsNullOrWhiteSpace(lines[index])) completedLines++;
        return completedLines >= 4;
    }

    public static TaskReleaseReadiness Evaluate(bool taskRelease,
        bool hasTaskLyrics, bool hasTaskRecording)
    {
        if (!taskRelease) return TaskReleaseReadiness.Ready;
        if (!hasTaskLyrics && !hasTaskRecording)
            return TaskReleaseReadiness.MissingLyricsAndRecording;
        if (!hasTaskLyrics) return TaskReleaseReadiness.MissingLyrics;
        if (!hasTaskRecording) return TaskReleaseReadiness.MissingRecording;
        return TaskReleaseReadiness.Ready;
    }
}
