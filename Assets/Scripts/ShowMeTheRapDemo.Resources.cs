using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private float nextBundledVisualResourceRetryAt;
    private bool editorResourceFallbackReported;

    private Texture2D LoadBundledTexture(string resourcePath)
    {
        var texture = Resources.Load<Texture2D>(resourcePath);
#if UNITY_EDITOR
        // Projects opened after a Tuanjie -> Unity migration can temporarily
        // have a stale Resources name index even though AssetDatabase imported
        // the texture correctly. Direct-path loading keeps Play Mode usable;
        // players and builds continue to use the normal Resources path above.
        if (texture == null)
        {
            var assetPath = "Assets/Resources/" + resourcePath + ".png";
            texture = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (texture != null && !editorResourceFallbackReported)
            {
                editorResourceFallbackReported = true;
                Debug.LogWarning(
                    "Resources index did not return '" + resourcePath + "'. " +
                    "Using AssetDatabase paths for this Editor play session.");
            }
        }
#endif
        return texture;
    }

    private void LoadTextureIfMissing(ref Texture2D texture, string resourcePath)
    {
        if (texture == null)
            texture = LoadBundledTexture(resourcePath);
    }

    private void LoadBundledVisualResources()
    {
        LoadTextureIfMissing(ref recordingDeskTexture, "PixelRecordingDesk");
        LoadTextureIfMissing(ref openingComicPanels[0], "Intro/OpeningRoomPanel");
        LoadTextureIfMissing(ref openingComicPanels[1], "Intro/OpeningPhonePanel");
        LoadTextureIfMissing(ref openingComicPanels[2], "Intro/OpeningBossPanel");
        LoadTextureIfMissing(ref openingComicPanels[3], "Intro/OpeningDoorFrames");
        LoadTextureIfMissing(ref studioInteractableOutlineTexture,
            "StudioInteractableOutline");
        LoadTextureIfMissing(ref phoneHomeScreenTexture, "UI/PhoneHomeScreen");
        LoadTextureIfMissing(ref hubLauncherIcons, "UI/HubLauncherIcons");
        LoadTextureIfMissing(ref contactAvatars, "UI/ContactAvatars");
        LoadTextureIfMissing(ref contactsAppIcon, "UI/ContactsAppIcon");
        LoadTextureIfMissing(ref beatHardwarePlateTexture,
            "UI/BeatHardwarePlateBaked");
        LoadTextureIfMissing(ref beatTrackIconsTexture, "UI/BeatTrackIcons");
        LoadTextureIfMissing(ref beatDrumCutInTexture, "UI/BeatDrumCutIn");
        LoadTextureIfMissing(ref lyricHardwarePlateTexture,
            "UI/LyricHardwarePlate");
        LoadTextureIfMissing(ref lyricPhraseRushPlateTexture,
            "UI/LyricPhraseRushPlate");
        LoadTextureIfMissing(ref lyricPhraseRushFullPageV2Texture,
            "UI/LyricPhraseRushFullPageV2");
        LoadTextureIfMissing(ref lyricPhraseRushCardTexture,
            "UI/LyricPhraseRushCard");
        LoadTextureIfMissing(ref recordHardwarePlateTexture,
            "UI/RecordHardwarePlate");
        LoadTextureIfMissing(ref mixHardwarePlateTexture, "UI/MixHardwarePlate");
        LoadTextureIfMissing(ref mixEngineerFramesTexture,
            "UI/MixEngineerFrames");
        LoadTextureIfMissing(ref releaseForumPlateTexture,
            "UI/ReleaseForumPlate");
        LoadTextureIfMissing(ref releaseCommentAvatarsTexture,
            "UI/ReleaseCommentAvatars");
        LoadTextureIfMissing(ref settingsButtonIconTexture,
            "UI/SettingsButtonIcon");

        if (studioCareerHudPlateTexture == null ||
            studioCareerHudPlateTexture.name != "StudioCareerHudPlateV2")
        {
            var v2Plate = LoadBundledTexture("UI/StudioCareerHudPlateV2");
            if (v2Plate != null)
                studioCareerHudPlateTexture = v2Plate;
            else
                LoadTextureIfMissing(ref studioCareerHudPlateTexture,
                    "UI/StudioCareerHudPlate");
        }

        LoadTextureIfMissing(ref dissBattleRuntimePlateTexture,
            "UI/DissBattleRuntimePlateCleanMeter");
        if (dissBattleRuntimePlateTexture == null)
            LoadTextureIfMissing(ref dissBattleRuntimePlateTexture,
                "UI/DissBattleRuntimePlate");
        LoadTextureIfMissing(ref dissBattleStagePlateTexture,
            "UI/DissBattleStagePlateCleanMeter");
        if (dissBattleStagePlateTexture == null)
            LoadTextureIfMissing(ref dissBattleStagePlateTexture,
                "UI/DissBattleStagePlate");
        LoadTextureIfMissing(ref dissBattleDefeatPlateTexture,
            "UI/DissBattleDefeatPlate");
        LoadTextureIfMissing(ref dissCrowdFramesTexture, "UI/DissCrowdFrames");
        LoadTextureIfMissing(ref dissForegroundCrowdFramesTexture,
            "UI/DissForegroundCrowdFrames");
        LoadTextureIfMissing(ref dissPlayerFramesTexture, "UI/DissPlayerFrames");
        LoadTextureIfMissing(ref dissOpponentFramesTexture,
            "UI/DissOpponentFrames");
        LoadTextureIfMissing(ref dissNoteArrowTexture, "UI/DissNoteArrow");
        LoadTextureIfMissing(ref dissNoteImpactFramesTexture,
            "UI/DissNoteImpactFrames");
        LoadTextureIfMissing(ref customMelodySamplerPlateTexture,
            "UI/CustomMelodySamplerPlate");
        LoadTextureIfMissing(ref careerCityMapTexture, "UI/CareerCityMap");
        LoadTextureIfMissing(ref careerMapLauncherIconTexture,
            "UI/CareerMapLauncherIcon");

        ConfigureDissAnimationTexture(dissCrowdFramesTexture);
        ConfigureDissAnimationTexture(dissForegroundCrowdFramesTexture);
        ConfigureDissAnimationTexture(dissPlayerFramesTexture);
        ConfigureDissAnimationTexture(dissOpponentFramesTexture);
        ConfigureDissAnimationTexture(dissNoteArrowTexture);
        ConfigureDissAnimationTexture(dissNoteImpactFramesTexture);
        ConfigureBundledTexture(lyricPhraseRushFullPageV2Texture);
        ConfigureBundledTexture(beatDrumCutInTexture);
        ConfigureBundledTexture(releaseCommentAvatarsTexture);
        ConfigureBundledTexture(careerCityMapTexture);
        ConfigureBundledTexture(careerMapLauncherIconTexture);
        ConfigureBundledTexture(settingsButtonIconTexture);
    }

    private static void ConfigureBundledTexture(Texture2D texture)
    {
        if (texture == null) return;
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;
    }

    private bool BundledVisualResourcesReady()
    {
        return recordingDeskTexture != null &&
               openingComicPanels[0] != null && openingComicPanels[1] != null &&
               openingComicPanels[2] != null && openingComicPanels[3] != null &&
               studioInteractableOutlineTexture != null &&
               phoneHomeScreenTexture != null && hubLauncherIcons != null &&
               contactAvatars != null && contactsAppIcon != null &&
               beatHardwarePlateTexture != null && beatTrackIconsTexture != null &&
               beatDrumCutInTexture != null &&
               lyricHardwarePlateTexture != null &&
               lyricPhraseRushPlateTexture != null &&
               lyricPhraseRushFullPageV2Texture != null &&
               lyricPhraseRushCardTexture != null &&
               recordHardwarePlateTexture != null && mixHardwarePlateTexture != null &&
               mixEngineerFramesTexture != null && releaseForumPlateTexture != null &&
               releaseCommentAvatarsTexture != null &&
               settingsButtonIconTexture != null && studioCareerHudPlateTexture != null &&
               dissBattleRuntimePlateTexture != null &&
               dissBattleStagePlateTexture != null && dissBattleDefeatPlateTexture != null &&
               dissCrowdFramesTexture != null &&
               dissForegroundCrowdFramesTexture != null &&
               dissPlayerFramesTexture != null && dissOpponentFramesTexture != null &&
               dissNoteArrowTexture != null && dissNoteImpactFramesTexture != null &&
               customMelodySamplerPlateTexture != null && careerCityMapTexture != null &&
               careerMapLauncherIconTexture != null;
    }

    private void EnsureBundledVisualResources()
    {
        if (BundledVisualResourcesReady() ||
            Time.unscaledTime < nextBundledVisualResourceRetryAt)
            return;

        nextBundledVisualResourceRetryAt = Time.unscaledTime + 1f;
        LoadBundledVisualResources();
    }
}
