using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum SfxSource
{
    Store,
    AlteredDiscovery,
    Other
}

public enum SfxRarity
{
    Common,
    Uncommon,
    Rare,
    // Kept after Rare so existing serialized enum values remain stable.
    Advanced
}

[Serializable]
public sealed class SfxDefinition
{
    public string id;
    public string displayNameZh;
    public string displayNameEn;
    public string resourcePath;
    public SfxSource source;
    public SfxRarity rarity;
    [NonSerialized] public AudioClip clip;
}

/// <summary>
/// Stable catalog and deterministic discovery policy for sounds which never
/// enter the cash store. Ownership is kept separately in the career save.
/// </summary>
public static class AlteredExclusiveSfxCatalog
{
    public const string ReverseBreathId = "altered_sfx_reverse_breath";
    public const string EarRingId = "altered_sfx_ear_ring";
    public const string RadioGhostId = "altered_sfx_radio_ghost";
    public const string WrongRoomId = "altered_sfx_wrong_room";
    public const string GhostVoiceId = "altered_sfx_ghost_voice";
    public const string BrainZapId = "altered_sfx_brain_zap";
    public const string TimeStretchVoiceId = "altered_sfx_time_stretch_voice";
    public const string LaughBehindYouId = "altered_sfx_laugh_behind_you";
    public const string RealityCrackId = "altered_sfx_reality_crack";

    private const string ResourceRoot = "Audio/AlteredExclusiveSfx/";

    private static readonly SfxDefinition[] Definitions =
    {
        Definition(ReverseBreathId, "倒吸一口气", "Reverse Breath",
            "reverse_breath", SfxRarity.Common),
        Definition(EarRingId, "耳鸣", "Ear Ring",
            "ear_ring", SfxRarity.Common),
        Definition(RadioGhostId, "幽灵收音机", "Radio Ghost",
            "radio_ghost", SfxRarity.Common),
        Definition(WrongRoomId, "错误房间", "Wrong Room",
            "wrong_room", SfxRarity.Uncommon),
        Definition(GhostVoiceId, "鬼声", "Ghost Voice",
            "ghost_voice", SfxRarity.Uncommon),
        Definition(BrainZapId, "脑内电击", "Brain Zap",
            "brain_zap", SfxRarity.Uncommon),
        Definition(TimeStretchVoiceId, "拉伸人声", "Time Stretch Voice",
            "time_stretch_voice", SfxRarity.Rare),
        Definition(LaughBehindYouId, "身后笑声", "Laugh Behind You",
            "laugh_behind_you", SfxRarity.Rare),
        Definition(RealityCrackId, "现实裂缝", "Reality Crack",
            "reality_crack", SfxRarity.Rare)
    };

    public static IReadOnlyList<SfxDefinition> All => Definitions;

    public static IEnumerable<SfxDefinition> StoreItems =>
        Definitions.Where(item => item.source == SfxSource.Store);

    public static SfxDefinition Find(string id)
    {
        return string.IsNullOrWhiteSpace(id) ? null :
            Definitions.FirstOrDefault(item => item.id == id);
    }

    public static float DiscoveryChance(int doseLevel)
    {
        switch (Mathf.Clamp(doseLevel, 0, 4))
        {
            case 1: return .10f;
            case 2: return .20f;
            case 3: return .35f;
            case 4: return .50f;
            default: return 0f;
        }
    }

    public static bool TryDiscover(int doseLevel, string songId,
        ICollection<string> unlockedIds, IReadOnlyCollection<string> priorityIds,
        out SfxDefinition discovered)
    {
        discovered = null;
        if (doseLevel < 1 || string.IsNullOrWhiteSpace(songId)) return false;
        var unlocked = unlockedIds == null
            ? new HashSet<string>()
            : new HashSet<string>(unlockedIds.Where(id =>
                !string.IsNullOrWhiteSpace(id)), StringComparer.Ordinal);
        var candidates = Definitions
            .Where(item => !unlocked.Contains(item.id)).ToList();
        if (candidates.Count == 0) return false;

        var random = new System.Random(StableSeed(songId, doseLevel));
        if (random.NextDouble() >= DiscoveryChance(doseLevel)) return false;

        if (priorityIds != null && priorityIds.Count > 0)
        {
            var priority = new HashSet<string>(priorityIds,
                StringComparer.Ordinal);
            var matching = candidates.Where(item => priority.Contains(item.id))
                .ToList();
            if (matching.Count > 0) candidates = matching;
        }

        var totalWeight = candidates.Sum(item => RarityWeight(
            item.rarity, doseLevel));
        var roll = (float)random.NextDouble() * totalWeight;
        foreach (var candidate in candidates)
        {
            roll -= RarityWeight(candidate.rarity, doseLevel);
            if (roll > 0f) continue;
            discovered = candidate;
            return true;
        }
        discovered = candidates[candidates.Count - 1];
        return true;
    }

    public static IReadOnlyList<string> PriorityIdsForSong(MusicFileData song)
    {
        var result = new List<string>();
        if (song?.psychedelicFxEvents == null) return result;
        foreach (var item in song.psychedelicFxEvents)
        {
            switch ((item?.effect ?? "").ToUpperInvariant())
            {
                case "REVERSE FRAGMENT":
                    AddUnique(result, ReverseBreathId);
                    AddUnique(result, GhostVoiceId);
                    break;
                case "DELAY BURST":
                    AddUnique(result, RadioGhostId);
                    AddUnique(result, WrongRoomId);
                    break;
                case "BITCRUSH":
                    AddUnique(result, BrainZapId);
                    AddUnique(result, RealityCrackId);
                    break;
                case "PITCH SHIFT":
                case "PITCH DRIFT":
                case "VOCAL CHOP":
                case "STUTTER":
                case "RANDOM REPEAT":
                    AddUnique(result, TimeStretchVoiceId);
                    break;
            }
        }
        // Tape Stop is intentionally not mapped: it is PCM processing, not
        // an inventory AudioClip.
        return result;
    }

    private static SfxDefinition Definition(string id, string zh, string en,
        string resource, SfxRarity rarity)
    {
        return new SfxDefinition
        {
            id = id,
            displayNameZh = zh,
            displayNameEn = en,
            resourcePath = ResourceRoot + resource,
            source = SfxSource.AlteredDiscovery,
            rarity = rarity
        };
    }

    private static float RarityWeight(SfxRarity rarity, int doseLevel)
    {
        doseLevel = Mathf.Clamp(doseLevel, 1, 4);
        switch (doseLevel)
        {
            case 1:
                return rarity == SfxRarity.Common ? 75f :
                    rarity == SfxRarity.Uncommon ? 22f : 3f;
            case 2:
                return rarity == SfxRarity.Common ? 62f :
                    rarity == SfxRarity.Uncommon ? 30f : 8f;
            case 3:
                return rarity == SfxRarity.Common ? 45f :
                    rarity == SfxRarity.Uncommon ? 38f : 17f;
            default:
                return rarity == SfxRarity.Common ? 30f :
                    rarity == SfxRarity.Uncommon ? 40f : 30f;
        }
    }

    private static int StableSeed(string songId, int doseLevel)
    {
        unchecked
        {
            var hash = (int)2166136261;
            var value = songId + "|altered-exclusive|" + doseLevel;
            for (var index = 0; index < value.Length; index++)
                hash = (hash ^ value[index]) * 16777619;
            return hash;
        }
    }

    private static void AddUnique(List<string> values, string value)
    {
        if (!values.Contains(value)) values.Add(value);
    }
}
