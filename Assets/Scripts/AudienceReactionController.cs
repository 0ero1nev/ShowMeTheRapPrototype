public enum AudienceReactionState
{
    Idle,
    Cheer,
    Bored
}

public sealed class AudienceReactionController
{
    private const int CheerComboThreshold = 5;
    private const int BoredMissThreshold = 3;
    private int consecutiveMisses;

    public AudienceReactionState State { get; private set; } =
        AudienceReactionState.Idle;

    public void Reset()
    {
        consecutiveMisses = 0;
        State = AudienceReactionState.Idle;
    }

    public void OnHit(int combo)
    {
        consecutiveMisses = 0;
        State = combo >= CheerComboThreshold
            ? AudienceReactionState.Cheer
            : AudienceReactionState.Idle;
    }

    public void OnMiss()
    {
        consecutiveMisses++;
        State = consecutiveMisses >= BoredMissThreshold
            ? AudienceReactionState.Bored
            : AudienceReactionState.Idle;
    }
}
