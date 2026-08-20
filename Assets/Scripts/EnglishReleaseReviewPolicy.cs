using System;

public enum ReleaseVocalEvidence
{
    Missing,
    Silent,
    Fragmented,
    Simulated,
    Quiet,
    Usable
}

public static class EnglishReleaseReviewPolicy
{
    public static string GradeForRating(int rating)
    {
        if (rating >= 88) return "S";
        if (rating >= 75) return "A";
        if (rating >= 58) return "B";
        if (rating >= 35) return "C";
        return "D";
    }

    public static string IncompleteVocalReview(ReleaseVocalEvidence evidence)
    {
        switch (evidence)
        {
            case ReleaseVocalEvidence.Missing:
                return "The lyric sheet has four lines and the release has zero vocals. You uploaded a beat with a packing list.";
            case ReleaseVocalEvidence.Silent:
                return "The lyric sheet is full, but the microphone only recorded silence. Next time, release the performer too.";
            case ReleaseVocalEvidence.Fragmented:
                return "You finished the lyrics and recorded a few vocal fragments. I cannot guess them into a complete song.";
            case ReleaseVocalEvidence.Simulated:
                return "The lyrics are yours; the voice is not. A test placeholder cannot perform the song for you.";
            case ReleaseVocalEvidence.Quiet:
                return "I can see the lyric sheet, but there is no real performance. I can review the notebook, not call it a finished record.";
            default:
                return "";
        }
    }

    public static string ContextReview(bool lyricEvidenceAvailable,
        int recordingScore, int beatScore, int rhymeHits)
    {
        if (!lyricEvidenceAvailable)
            return beatScore >= 70
                ? "The beat has a backbone, but the vocal sounds like it was submitted through a wall"
                : "The vocal left no evidence and the low end failed to provide an alibi";
        if (recordingScore >= 75 && beatScore >= 75 && rhymeHits > 0)
            return "The bars connect and the flow locks into the drums, so the beat finally isn't working alone";
        if (recordingScore < 50)
            return "There are ideas in the bars, but every line is chasing the pocket and blocking the beat's breathing room";
        if (beatScore < 58)
            return "The flow is standing and a few bars land, but the drums and low end are fighting in a tiny room";
        if (rhymeHits == 0)
            return "The vocal and beat found each other, but every bar floats away right before the payoff";
        if (recordingScore >= 72)
            return "The rhyme links move cleanly and the flow stays with the drums, but the hook still needs one line that sticks";
        return "The beat paved the road and the lyrics aren't empty, but your flow sounds like it just got the address";
    }

    public static string ComedyTag(string grade, int seed)
    {
        var pool = GradeComedyPool(grade);
        return pool[Math.Abs(seed) % pool.Length];
    }

    public static string[] GradeToneReferences(string grade)
    {
        switch (grade)
        {
            case "S":
                return new[]
                {
                    "Kendrick Llama, get out of this man's body.",
                    "So you were just pretending to suck before?"
                };
            case "A":
            case "B":
                return new[]
                {
                    "If you'd rapped like this sooner, we'd still have two microphones.",
                    "Looks like booze and cigarettes do help with rap after all."
                };
            case "C":
            case "D":
                return new[]
                {
                    "Releasing this wastes bandwidth. Keeping it wastes storage.",
                    "Fine. Hate-listens still count as streams.",
                    "I need a pair of ears that have never heard this song.",
                    "You had the guts to rap this. I didn't have the guts to listen.",
                    "The mix engineer finished this and left the mortal plane.",
                    "I should've shipped the microphone yesterday.",
                    "I spent hours begging our fans not to unfollow us.",
                    "Wait, who even are you? Why are you releasing music under UNDERGO's name?"
                };
            default:
                return new[] { "I should've shipped the microphone yesterday." };
        }
    }

    private static string[] GradeComedyPool(string grade)
    {
        switch (grade)
        {
            case "S":
                return new[]
                {
                    "So you were pretending to suck before?",
                    "Lock the door before another label hears this.",
                    "Fine, we keep the microphone."
                };
            case "A":
            case "B":
                return new[]
                {
                    "The microphone survives another day.",
                    "Finance just approved one more day of electricity.",
                    "We almost look like a real label."
                };
            default:
                return new[]
                {
                    "Releasing wastes bandwidth; keeping it wastes storage.",
                    "Your courage is tighter than your timing.",
                    "The mix engineer has left the mortal plane.",
                    "Hate-listens still count. Release it."
                };
        }
    }
}
