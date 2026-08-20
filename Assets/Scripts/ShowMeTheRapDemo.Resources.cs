using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const string DissHeroFramesResource =
        "UI/DissFighters/DissPlayerHeroFramesV2";
    private static readonly string[] DissOpponentFramesResources =
    {
        "UI/DissFighters/DissOpponentRustyKidFramesV2",
        "UI/DissFighters/DissOpponentVantaVeeFramesV2",
        "UI/DissFighters/DissOpponentStaticGhostFramesV2"
    };
    private static readonly string[] DissOpponentFramesAssetNames =
    {
        "DissOpponentRustyKidFramesV2",
        "DissOpponentVantaVeeFramesV2",
        "DissOpponentStaticGhostFramesV2"
    };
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
        LoadTextureIfMissing(ref internetStudioTexture, "InternetStudioNear");
        LoadTextureIfMissing(ref openingComicPanels[0], "Intro/OpeningRoomPanel");
        LoadTextureIfMissing(ref openingComicPanels[1], "Intro/OpeningPhonePanel");
        LoadTextureIfMissing(ref openingComicPanels[2], "Intro/OpeningBossPanel");
        LoadTextureIfMissing(ref openingComicPanels[3], "Intro/OpeningDoorFrames");
        LoadTextureIfMissing(ref studioInteractableOutlineTexture,
            "StudioInteractableOutline");
        LoadTextureIfMissing(ref phoneHomeScreenTexture, "UI/PhoneHomeScreen");
        LoadTextureIfMissing(ref hubLauncherIcons, "UI/HubLauncherIcons");
        LoadTextureIfMissing(ref contactAvatars, "UI/ContactAvatars");
        LoadTextureIfMissing(ref feyaAvatarTexture,
            "UI/UnknownContactAvatar-v2");
        LoadTextureIfMissing(ref feyaHalfBodyTexture,
            "UI/UnknownContactHalfBody-v2");
        LoadTextureIfMissing(ref contactsAppIcon, "UI/ContactsAppIcon");
        LoadTextureIfMissing(ref beatHardwarePlateTexture,
            "UI/BeatHardwarePlateBakedV4");
        LoadTextureIfMissing(ref beatTrackIconsTexture, "UI/BeatTrackIcons");
        LoadTextureIfMissing(ref beatDrumCutInTexture, "UI/BeatDrumCutIn");
        LoadTextureIfMissing(ref beatMelodyCutInTexture, "UI/BeatMelodyCutIn");
        LoadTextureIfMissing(ref lyricHardwarePlateTexture,
            "UI/LyricHardwarePlate");
        LoadTextureIfMissing(ref lyricPhraseRushPlateTexture,
            "UI/LyricPhraseRushPlate");
        LoadTextureIfMissing(ref lyricPhraseRushFullPageV2Texture,
            "UI/LyricPhraseRushFullPageV2");
        LoadTextureIfMissing(ref lyricStudioConsoleFullPageV3Texture,
            "UI/LyricStudioConsoleFullPageV3");
        LoadTextureIfMissing(ref lyricStudioConsoleFullPageV5Texture,
            "UI/LyricStudioConsoleFullPageV5");
        LoadTextureIfMissing(ref lyricStudioConsoleFullPageV6Texture,
            "UI/LyricStudioConsoleFullPageV6");
        LoadTextureIfMissing(ref lyricStudioConsoleFullPageV7Texture,
            "UI/LyricStudioConsoleFullPageV7");
        LoadTextureIfMissing(ref lyricStudioConsoleFullPageV8Texture,
            "UI/LyricStudioConsoleFullPageV9");
        LoadTextureIfMissing(ref lyricStudioConsoleFullPageV8Texture,
            "UI/LyricStudioConsoleFullPageV8");
        LoadTextureIfMissing(ref lyricPhraseRushCardTexture,
            "UI/LyricPhraseRushCard");
        LoadTextureIfMissing(ref recordHardwarePlateTexture,
            "UI/RecordHardwarePlateV3");
        LoadTextureIfMissing(ref recordHardwarePlateTexture,
            "UI/RecordHardwarePlateV2");
        LoadTextureIfMissing(ref recordHardwarePlateTexture,
            "UI/RecordHardwarePlate");
        LoadTextureIfMissing(ref mixHardwarePlateTexture,
            "UI/MixHardwarePlateV2");
        LoadTextureIfMissing(ref mixHardwarePlateTexture,
            "UI/MixHardwarePlate");
        LoadTextureIfMissing(ref mixEngineerFramesTexture,
            "UI/MixEngineerFrames");
        LoadTextureIfMissing(ref releaseForumPlateTexture,
            "UI/ReleaseForumPlate");
        LoadTextureIfMissing(ref releaseCommentAvatarsTexture,
            "UI/ReleaseCommentAvatars");
        LoadTextureIfMissing(ref oldSchoolKitRevealFramesTexture,
            "UI/OldSchoolKitRevealFrames");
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
            "UI/DissBattleStagePlateTextConsole");
        if (dissBattleStagePlateTexture == null)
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
        var fixedHeroFrames = LoadBundledTexture(DissHeroFramesResource);
        if (fixedHeroFrames != null)
            dissPlayerFramesTexture = fixedHeroFrames;
        dissOpponentFrameVariants = new[]
        {
            LoadBundledTexture(DissOpponentFramesResources[0]),
            LoadBundledTexture(DissOpponentFramesResources[1]),
            LoadBundledTexture(DissOpponentFramesResources[2])
        };
        if (dissOpponentFrameVariants[0] != null)
            dissOpponentFramesTexture = dissOpponentFrameVariants[0];
        LoadTextureIfMissing(ref dissNoteArrowTexture, "UI/DissNoteArrow");
        LoadTextureIfMissing(ref dissNoteImpactFramesTexture,
            "UI/DissNoteImpactFrames");
        if (dissEnemyNoteArrowTexture == null && dissNoteArrowTexture != null)
            dissEnemyNoteArrowTexture = BuildDissEnemyAttackTexture(
                dissNoteArrowTexture, "Diss Enemy Red Note Arrow");
        if (dissEnemyNoteImpactFramesTexture == null &&
            dissNoteImpactFramesTexture != null)
            dissEnemyNoteImpactFramesTexture = BuildDissEnemyAttackTexture(
                dissNoteImpactFramesTexture, "Diss Enemy Red Impact Frames");
        LoadTextureIfMissing(ref customMelodySamplerPlateTexture,
            "UI/CustomMelodySamplerPlate");
        LoadTextureIfMissing(ref careerCityMapTexture, "UI/CareerCityMap");
        LoadTextureIfMissing(ref careerMapLauncherIconTexture,
            "UI/CareerMapLauncherIcon");

        ConfigureDissAnimationTexture(dissCrowdFramesTexture);
        ConfigureDissAnimationTexture(dissForegroundCrowdFramesTexture);
        ConfigureDissAnimationTexture(dissPlayerFramesTexture);
        ConfigureDissAnimationTexture(dissOpponentFramesTexture);
        if (dissOpponentFrameVariants != null)
        {
            for (var index = 0; index < dissOpponentFrameVariants.Length;
                 index++)
                ConfigureDissAnimationTexture(
                    dissOpponentFrameVariants[index]);
        }
        ConfigureDissAnimationTexture(dissNoteArrowTexture);
        ConfigureDissAnimationTexture(dissNoteImpactFramesTexture);
        ConfigureDissAnimationTexture(dissEnemyNoteArrowTexture);
        ConfigureDissAnimationTexture(dissEnemyNoteImpactFramesTexture);
        ConfigureBundledTexture(lyricPhraseRushFullPageV2Texture);
        ConfigureBundledTexture(lyricStudioConsoleFullPageV3Texture);
        ConfigureBundledTexture(lyricStudioConsoleFullPageV5Texture);
        ConfigureBundledTexture(lyricStudioConsoleFullPageV6Texture);
        ConfigureBundledTexture(lyricStudioConsoleFullPageV7Texture);
        ConfigureBundledTexture(lyricStudioConsoleFullPageV8Texture);
        ConfigureBundledTexture(beatDrumCutInTexture);
        ConfigureBundledTexture(beatMelodyCutInTexture);
        ConfigureBundledTexture(releaseCommentAvatarsTexture);
        ConfigureBundledTexture(feyaAvatarTexture);
        ConfigureBundledTexture(feyaHalfBodyTexture);
        ConfigureBundledTexture(oldSchoolKitRevealFramesTexture);
        ConfigureBundledTexture(careerCityMapTexture);
        ConfigureBundledTexture(careerMapLauncherIconTexture);
        ConfigureBundledTexture(settingsButtonIconTexture);
        ConfigureBundledTexture(internetStudioTexture);
    }

    private static Texture2D BuildDissEnemyAttackTexture(Texture2D source,
        string textureName)
    {
        if (source == null || !source.isReadable) return null;
        var sourcePixels = source.GetPixels32();
        var resultPixels = new Color32[sourcePixels.Length];
        for (var index = 0; index < sourcePixels.Length; index++)
        {
            var pixel = sourcePixels[index];
            var intensity = Mathf.Max(pixel.r, Mathf.Max(pixel.g, pixel.b)) /
                            255f;
            var hotCore = Mathf.Clamp01((intensity - .62f) / .38f);
            var red = Mathf.Clamp01(intensity * 1.18f);
            var green = Mathf.Lerp(intensity * .045f, 1f, hotCore * .72f);
            var blue = Mathf.Lerp(intensity * .075f, .92f, hotCore * .62f);
            resultPixels[index] = new Color(red, green, blue,
                pixel.a / 255f);
        }

        var texture = new Texture2D(source.width, source.height,
            TextureFormat.RGBA32, false)
        {
            name = textureName,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };
        texture.SetPixels32(resultPixels);
        texture.Apply(false, true);
        return texture;
    }

    private static void ConfigureBundledTexture(Texture2D texture)
    {
        if (texture == null) return;
        texture.filterMode = FilterMode.Point;
        texture.wrapMode = TextureWrapMode.Clamp;
    }

    private bool BundledVisualResourcesReady()
    {
        return recordingDeskTexture != null && internetStudioTexture != null &&
               openingComicPanels[0] != null && openingComicPanels[1] != null &&
               openingComicPanels[2] != null && openingComicPanels[3] != null &&
               studioInteractableOutlineTexture != null &&
               phoneHomeScreenTexture != null && hubLauncherIcons != null &&
               contactAvatars != null && contactsAppIcon != null &&
               beatHardwarePlateTexture != null && beatTrackIconsTexture != null &&
               beatDrumCutInTexture != null && beatMelodyCutInTexture != null &&
               lyricHardwarePlateTexture != null &&
               lyricPhraseRushPlateTexture != null &&
               lyricPhraseRushFullPageV2Texture != null &&
               lyricStudioConsoleFullPageV3Texture != null &&
               lyricStudioConsoleFullPageV5Texture != null &&
               lyricStudioConsoleFullPageV6Texture != null &&
               lyricStudioConsoleFullPageV7Texture != null &&
               lyricStudioConsoleFullPageV8Texture != null &&
               lyricPhraseRushCardTexture != null &&
               recordHardwarePlateTexture != null && mixHardwarePlateTexture != null &&
               mixEngineerFramesTexture != null && releaseForumPlateTexture != null &&
               releaseCommentAvatarsTexture != null &&
               feyaAvatarTexture != null &&
               feyaHalfBodyTexture != null &&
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
        // Script recompiles preserve the old runtime texture references. Keep
        // the Diss roster outside the generic "everything is non-null" early
        // return so the new modular fighters replace the legacy silhouettes
        // immediately, without requiring the editor or the current run to be
        // restarted.
        EnsureDissFighterVisualResources();
        if (BundledVisualResourcesReady() ||
            Time.unscaledTime < nextBundledVisualResourceRetryAt)
            return;

        nextBundledVisualResourceRetryAt = Time.unscaledTime + 1f;
        LoadBundledVisualResources();
    }

    private void EnsureDissFighterVisualResources()
    {
        var heroChanged = dissPlayerFramesTexture == null ||
                          dissPlayerFramesTexture.name !=
                          "DissPlayerHeroFramesV2";
        if (heroChanged)
        {
            var hero = LoadBundledTexture(DissHeroFramesResource);
            if (hero != null)
            {
                dissPlayerFramesTexture = hero;
                ConfigureDissAnimationTexture(dissPlayerFramesTexture);
            }
        }

        if (dissOpponentFrameVariants == null ||
            dissOpponentFrameVariants.Length != DissOpponentFramesResources.Length)
            dissOpponentFrameVariants =
                new Texture2D[DissOpponentFramesResources.Length];

        for (var index = 0; index < DissOpponentFramesResources.Length; index++)
        {
            var current = dissOpponentFrameVariants[index];
            if (current != null &&
                current.name == DissOpponentFramesAssetNames[index])
                continue;
            current = LoadBundledTexture(DissOpponentFramesResources[index]);
            if (current == null) continue;
            dissOpponentFrameVariants[index] = current;
            ConfigureDissAnimationTexture(current);
        }

        var selected = Mathf.Clamp(dissOpponentProfileIndex, 0,
            DissOpponentFramesResources.Length - 1);
        var selectedTexture = dissOpponentFrameVariants[selected];
        if (selectedTexture != null &&
            dissOpponentFramesTexture != selectedTexture)
            dissOpponentFramesTexture = selectedTexture;
    }
}
