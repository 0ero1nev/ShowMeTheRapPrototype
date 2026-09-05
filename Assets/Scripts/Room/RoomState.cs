using System;

[Serializable]
public sealed class RoomState
{
    public string microphoneId = "mic_condenser_01";
    public string computerId = "computer_old_01";
    public string midiId = "midi_small_01";
    public string speakerLeftId = "speaker_monitor_01";
    public string speakerRightId = "speaker_monitor_01";
    public string chairId = "";
    public string mixerId = "";
    public int fxRackLevel;
    public int sampleRackLevel;
    public int releaseShelfLevel;
    public string[] equippedFxIds = Array.Empty<string>();
    public string[] unlockedSampleIds = Array.Empty<string>();
    public string[] releasedSongIds = Array.Empty<string>();
    public string[] ownedEquipmentIds =
    {
        "mic_condenser_01",
        "computer_old_01",
        "midi_small_01",
        "speaker_monitor_01"
    };

    public RoomState Clone()
    {
        return new RoomState
        {
            microphoneId = microphoneId ?? "",
            computerId = computerId ?? "",
            midiId = midiId ?? "",
            speakerLeftId = speakerLeftId ?? "",
            speakerRightId = speakerRightId ?? "",
            chairId = chairId ?? "",
            mixerId = mixerId ?? "",
            fxRackLevel = fxRackLevel,
            sampleRackLevel = sampleRackLevel,
            releaseShelfLevel = releaseShelfLevel,
            equippedFxIds = CloneArray(equippedFxIds),
            unlockedSampleIds = CloneArray(unlockedSampleIds),
            releasedSongIds = CloneArray(releasedSongIds),
            ownedEquipmentIds = CloneArray(ownedEquipmentIds)
        };
    }

    private static string[] CloneArray(string[] source) =>
        source == null ? Array.Empty<string>() : (string[])source.Clone();
}
