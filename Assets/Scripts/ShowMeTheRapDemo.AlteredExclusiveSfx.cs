using System.Collections.Generic;
using System.IO;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private readonly List<string> unlockedAlteredExclusiveSfxIds =
        new List<string>();
    private string alteredExclusiveSfxNoticeId = "";
    private float alteredExclusiveSfxNoticeUntil;

    private void TryDiscoverAlteredExclusiveSfx(MusicFileData completedSong,
        int capturedDoseLevel)
    {
        if (completedSong == null || capturedDoseLevel <= 0 ||
            completedSong.alteredExclusiveSfxDiscoveryRolled) return;
        completedSong.alteredExclusiveSfxDiscoveryRolled = true;
        SfxDefinition discovered;
        if (!AlteredExclusiveSfxCatalog.TryDiscover(capturedDoseLevel,
                completedSong.id, unlockedAlteredExclusiveSfxIds,
                AlteredExclusiveSfxCatalog.PriorityIdsForSong(completedSong),
                out discovered))
            return;
        if (!UnlockAlteredExclusiveSfx(discovered.id)) return;
        completedSong.alteredExclusiveSfxDiscoveredId = discovered.id;
        alteredExclusiveSfxNoticeId = discovered.id;
        alteredExclusiveSfxNoticeUntil = Time.unscaledTime + 5.2f;
        SaveCareerProgressImmediately();
    }

    private bool UnlockAlteredExclusiveSfx(string id)
    {
        var definition = AlteredExclusiveSfxCatalog.Find(id);
        if (definition == null ||
            definition.source != SfxSource.AlteredDiscovery ||
            unlockedAlteredExclusiveSfxIds.Contains(id)) return false;
        unlockedAlteredExclusiveSfxIds.Add(id);
        EnsureFirstChapterMusicLibrary();
        SyncAlteredExclusiveSfxLibrary();
        return true;
    }

    private bool AlteredExclusiveSfxLibraryNeedsRepair()
    {
        foreach (var id in unlockedAlteredExclusiveSfxIds)
            if (AlteredExclusiveSfxCatalog.Find(id) != null &&
                FindMusicFile(id) == null) return true;
        return false;
    }

    private void SyncAlteredExclusiveSfxLibrary()
    {
        var changed = false;
        foreach (var id in unlockedAlteredExclusiveSfxIds)
        {
            var definition = AlteredExclusiveSfxCatalog.Find(id);
            if (definition == null) continue;
            var file = FindMusicFile(id);
            if (file == null)
            {
                file = new MusicFileData { id = id };
                firstChapterMusicLibrary.Add(file);
                changed = true;
            }
            file.displayName = definition.displayNameEn + ".wav";
            file.type = MusicFileType.SFX;
            file.sfxDefinitionId = definition.id;
            file.sfxSource = definition.source;
            file.sfxRarity = definition.rarity;
            file.energy = definition.rarity == SfxRarity.Rare ? 74f : 58f;
            file.chaos = definition.rarity == SfxRarity.Common ? 55f : 76f;
            file.weirdness = definition.rarity == SfxRarity.Rare ? 92f : 74f;
            file.tags = new List<string>
            {
                "sfx", "altered-exclusive", "discovered",
                definition.rarity.ToString().ToLowerInvariant()
            };
            if (file.clip == null)
            {
                definition.clip = definition.clip ??
                    Resources.Load<AudioClip>(definition.resourcePath);
                file.clip = definition.clip;
            }
            if (file.clip != null && (string.IsNullOrWhiteSpace(file.audioPath) ||
                !File.Exists(file.audioPath)))
            {
                WriteMusicFileClip(file);
                changed = true;
            }
        }
        if (changed) SaveFirstChapterMusicLibrary();
    }

    private string AlteredExclusiveSfxName(string id)
    {
        var definition = AlteredExclusiveSfxCatalog.Find(id);
        if (definition == null) return id ?? "SFX";
        return SettingsText(definition.displayNameZh,
            definition.displayNameEn);
    }

    private void DrawAlteredExclusiveSfxNotice(float canvasWidth,
        float canvasHeight)
    {
        if (string.IsNullOrWhiteSpace(alteredExclusiveSfxNoticeId) ||
            Time.unscaledTime >= alteredExclusiveSfxNoticeUntil) return;
        var remaining = alteredExclusiveSfxNoticeUntil - Time.unscaledTime;
        var fade = Mathf.Clamp01(Mathf.Min(
            (5.2f - remaining) / .22f, remaining / .42f));
        var width = Mathf.Min(420f, canvasWidth - 40f);
        var panel = new Rect((canvasWidth - width) * .5f,
            canvasHeight * .25f, width, 116f);
        GUI.color = new Color(.018f, .008f, .032f, .96f * fade);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = new Color(.82f, .54f, 1f, fade);
        DrawOutline(panel, 2f);
        var heading = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 13,
            fontStyle = FontStyle.Bold
        };
        heading.normal.textColor = new Color(.80f, .72f, .88f, fade);
        var name = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 24,
            fontStyle = FontStyle.Bold
        };
        name.normal.textColor = new Color(1f, .80f, .96f, fade);
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 18f, panel.y + 14f,
                panel.width - 36f, 28f),
            SettingsText("发现了一个新声音。", "NEW SFX"), heading);
        GUI.Label(new Rect(panel.x + 18f, panel.y + 48f,
                panel.width - 36f, 49f),
            AlteredExclusiveSfxName(alteredExclusiveSfxNoticeId), name);
        GUI.color = Color.white;
    }
}
