using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private static readonly string[] ViralInfluencerActionFramesResources =
    {
        "UI/ViralInfluencerActions/ViralInfluencerHeadNodFrames",
        "UI/ViralInfluencerActions/ViralInfluencerFingerGunFrames",
        "UI/ViralInfluencerActions/ViralInfluencerHandDanceFrames",
        "UI/ViralInfluencerActions/ViralInfluencerFingerHeartFrames",
        "UI/ViralInfluencerActions/ViralInfluencerShrugFrames",
        "UI/ViralInfluencerActions/ViralInfluencerWaveFrames"
    };
    private static readonly string[] ViralPlayerActionFramesResources =
    {
        "UI/ViralPlayerActions/ViralPlayerHeadNodFramesV2",
        "UI/ViralPlayerActions/ViralPlayerFingerGunFramesV2",
        "UI/ViralPlayerActions/ViralPlayerHandDanceFramesV2",
        "UI/ViralPlayerActions/ViralPlayerFingerHeartFramesV2",
        "UI/ViralPlayerActions/ViralPlayerShrugFramesV2",
        "UI/ViralPlayerActions/ViralPlayerWaveFramesV2"
    };
    private static readonly string[] StudioSfxShelfIconAtlasResources =
    {
        "UI/StudioSfxShelf/SfxCartridgeAtlas01",
        "UI/StudioSfxShelf/SfxCartridgeAtlas02",
        "UI/StudioSfxShelf/SfxCartridgeAtlas03",
        "UI/StudioSfxShelf/SfxCartridgeAtlas04"
    };
    private const string StudioSfxShelfRuntimeTexturePrefix =
        "Studio SFX Shelf Icon Atlas Transparent V2 ";
    private const string ViralInfluencerFramesResource =
        "UI/ViralInfluencerFramesPixelatedV5";
    private const string ViralInfluencerRuntimeTextureName =
        "Viral Influencer Frames Transparent V5";
    private const string DissHeroFramesResource =
        "UI/DissFighters/DissPlayerHeroFramesV5";
    private const string DissStagePlateResource =
        "UI/DissBattleStagePlateUnifiedV2";
    private const string DissCrowdFramesResource =
        "UI/DissCrowdFramesUnifiedV2";
    private const string DissForegroundCrowdResource =
        "UI/DissForegroundCrowdSparseV2";
    private const string DissHeroRuntimeTextureName =
        "Diss Player Hero Frames Transparent V5";
    private const string DissPlayerDefeatFramesResource =
        "UI/DissFighters/DissPlayerDefeatCeremonyFramesV2";
    private const string DissPlayerDefeatRuntimeTextureName =
        "Diss Player Defeat Frames Transparent V2";
    private const string DissDefeatCeremonyFramesResource =
        "UI/DissFighters/DissDefeatCeremonyFramesV1";
    private static readonly string[] DissOpponentFramesResources =
    {
        "UI/DissFighters/DissOpponentRustyKidFramesV4",
        "UI/DissFighters/DissOpponentVantaVeeFramesV4",
        "UI/DissFighters/DissOpponentStaticGhostFramesV4"
    };
    private static readonly string[] DissOpponentFramesAssetNames =
    {
        "DissOpponentRustyKidFramesV4",
        "DissOpponentVantaVeeFramesV4",
        "DissOpponentStaticGhostFramesV4"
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
        var regeneratedTitleScreen = LoadBundledTexture(
            "UI/RapOrDieTitleScreenV6");
        if (regeneratedTitleScreen == null)
            regeneratedTitleScreen = LoadBundledTexture(
                "UI/RapOrDieTitleScreenV5");
        if (regeneratedTitleScreen == null)
            regeneratedTitleScreen = LoadBundledTexture(
                "UI/RapOrDieTitleScreenV4");
        if (regeneratedTitleScreen == null)
            regeneratedTitleScreen = LoadBundledTexture(
                "UI/RapOrDieTitleScreenV3");
        if (regeneratedTitleScreen == null)
            regeneratedTitleScreen = LoadBundledTexture(
                "UI/RapOrDieTitleScreenV2");
        if (regeneratedTitleScreen != null)
            titleScreenTexture = regeneratedTitleScreen;
        else
            LoadTextureIfMissing(ref titleScreenTexture,
                "UI/RapOrDieTitleScreen");
        LoadTextureIfMissing(ref recordingDeskTexture,
            "PixelRecordingDeskRepairedV3");
        LoadTextureIfMissing(ref studioHomeRoomTexture,
            "Room/Background/room_background_layer_v2");
        var internetWideRoom = LoadBundledTexture(
            "Room/Background/room_background_internet_wide_v1");
        if (internetWideRoom != null)
            internetStudioTexture = internetWideRoom;
        else
            LoadTextureIfMissing(ref internetStudioTexture,
                "InternetStudioNear");
        LoadTextureIfMissing(ref viralChallengeRoomTexture,
            "UI/ViralChallengeRoomBackgroundV1");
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
        // Replace the former opaque v2 even when Enter Play Mode/hot reload
        // preserves the old non-null Texture2D field in memory.
        var transparentFeyaHalfBody = LoadBundledTexture(
            "UI/UnknownContactHalfBody-v3");
        if (transparentFeyaHalfBody != null)
            feyaHalfBodyTexture = transparentFeyaHalfBody;
        var feyaSmokingIdleFrames = LoadBundledTexture(
            "UI/FeyaSmokingIdleSheet-v1");
        if (feyaSmokingIdleFrames != null)
            feyaSmokingIdleFramesTexture = feyaSmokingIdleFrames;
        LoadTextureIfMissing(ref contactsAppIcon, "UI/ContactsAppIcon");
        // Always replace the captioned plate after a hot reload; the old
        // non-null V4 reference can otherwise survive in the running scene.
        var languageNeutralBeatPlate = LoadBundledTexture(
            "UI/BeatHardwarePlateBakedV5");
        if (languageNeutralBeatPlate != null)
            beatHardwarePlateTexture = languageNeutralBeatPlate;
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
            "UI/RecordHardwarePlateV4");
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
            "UI/ReleaseCommentAvatarsV2");
        LoadTextureIfMissing(ref releaseCommentAvatarsTexture,
            "UI/ReleaseCommentAvatars");
        LoadTextureIfMissing(ref viralInfluencerAvatarTexture,
            "UI/ViralInfluencerAvatar");
        LoadTextureIfMissing(ref viralActionIconsTexture,
            "UI/ViralActionIcons");
        EnsureViralInfluencerVisualResource();
        for (var action = 0;
             action < viralInfluencerActionFramesTextures.Length &&
             action < ViralInfluencerActionFramesResources.Length; action++)
            LoadTextureIfMissing(
                ref viralInfluencerActionFramesTextures[action],
                ViralInfluencerActionFramesResources[action]);
        for (var action = 0; action < viralPlayerActionFramesTextures.Length &&
             action < ViralPlayerActionFramesResources.Length; action++)
            LoadTextureIfMissing(ref viralPlayerActionFramesTextures[action],
                ViralPlayerActionFramesResources[action]);
        EnsureViralPlayerVisualResources();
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
            DissStagePlateResource);
        if (dissBattleStagePlateTexture == null)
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
        LoadTextureIfMissing(ref dissCrowdFramesTexture,
            DissCrowdFramesResource);
        LoadTextureIfMissing(ref dissForegroundCrowdFramesTexture,
            DissForegroundCrowdResource);
        LoadTextureIfMissing(ref dissOpponentFramesTexture,
            "UI/DissOpponentFrames");
        var fixedHeroFrames = LoadBundledTexture(DissHeroFramesResource);
        if (fixedHeroFrames != null)
            dissPlayerFramesTexture = BuildTransparentCheckerboardTexture(
                fixedHeroFrames, DissHeroRuntimeTextureName);
        dissOpponentFrameVariants = new[]
        {
            LoadBundledTexture(DissOpponentFramesResources[0]),
            LoadBundledTexture(DissOpponentFramesResources[1]),
            LoadBundledTexture(DissOpponentFramesResources[2])
        };
        if (dissOpponentFrameVariants[0] != null)
            dissOpponentFramesTexture = dissOpponentFrameVariants[0];
        dissDefeatCeremonyFramesTexture =
            BuildCleanDissDefeatCeremonyTexture(LoadBundledTexture(
                DissDefeatCeremonyFramesResource));
        dissPlayerDefeatCeremonyFramesTexture =
            BuildTransparentCheckerboardTexture(LoadBundledTexture(
                DissPlayerDefeatFramesResource),
                DissPlayerDefeatRuntimeTextureName);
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
            "UI/CustomMelodySamplerPlateV2");
        LoadTextureIfMissing(ref careerCityMapTexture, "UI/CareerCityMap");
        LoadTextureIfMissing(ref careerMapLauncherIconTexture,
            "UI/CareerMapLauncherIcon");
        EnsureStudioSfxShelfIconAtlases();

        ConfigureDissAnimationTexture(dissCrowdFramesTexture);
        ConfigureDissAnimationTexture(dissForegroundCrowdFramesTexture);
        ConfigureDissAnimationTexture(dissPlayerFramesTexture);
        ConfigureDissAnimationTexture(dissOpponentFramesTexture);
        ConfigureDissAnimationTexture(dissDefeatCeremonyFramesTexture);
        ConfigureDissAnimationTexture(dissPlayerDefeatCeremonyFramesTexture);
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
        ConfigureBundledTexture(viralInfluencerAvatarTexture);
        ConfigureBundledTexture(viralActionIconsTexture);
        ConfigureDissAnimationTexture(viralInfluencerFramesTexture);
        for (var action = 0;
             action < viralInfluencerActionFramesTextures.Length; action++)
            ConfigureDissAnimationTexture(
                viralInfluencerActionFramesTextures[action]);
        for (var action = 0; action < viralPlayerActionFramesTextures.Length;
             action++)
            ConfigureDissAnimationTexture(
                viralPlayerActionFramesTextures[action]);
        ConfigureBundledTexture(feyaAvatarTexture);
        ConfigureBundledTexture(feyaHalfBodyTexture);
        ConfigureBundledTexture(feyaSmokingIdleFramesTexture);
        ConfigureBundledTexture(oldSchoolKitRevealFramesTexture);
        ConfigureBundledTexture(careerCityMapTexture);
        ConfigureBundledTexture(careerMapLauncherIconTexture);
        ConfigureBundledTexture(settingsButtonIconTexture);
        ConfigureBundledTexture(titleScreenTexture);
        ConfigureBundledTexture(internetStudioTexture);
        ConfigureBundledTexture(viralChallengeRoomTexture);
    }

    private static Texture2D BuildTransparentCheckerboardTexture(
        Texture2D source, string textureName)
    {
        if (source == null || !source.isReadable) return source;
        var width = source.width;
        var height = source.height;
        var pixels = source.GetPixels32();
        var outside = new bool[pixels.Length];
        var queue = new Queue<int>();

        bool IsChecker(int index)
        {
            var pixel = pixels[index];
            var maximum = Mathf.Max(pixel.r, Mathf.Max(pixel.g, pixel.b));
            var minimum = Mathf.Min(pixel.r, Mathf.Min(pixel.g, pixel.b));
            return minimum >= 218 && maximum - minimum <= 14;
        }

        void Enqueue(int index)
        {
            if (index < 0 || index >= pixels.Length || outside[index] ||
                !IsChecker(index)) return;
            outside[index] = true;
            queue.Enqueue(index);
        }

        for (var x = 0; x < width; x++)
        {
            Enqueue(x);
            Enqueue((height - 1) * width + x);
        }
        for (var y = 0; y < height; y++)
        {
            Enqueue(y * width);
            Enqueue(y * width + width - 1);
        }
        while (queue.Count > 0)
        {
            var index = queue.Dequeue();
            var x = index % width;
            if (x > 0) Enqueue(index - 1);
            if (x < width - 1) Enqueue(index + 1);
            if (index >= width) Enqueue(index - width);
            if (index < pixels.Length - width) Enqueue(index + width);
        }
        for (var index = 0; index < pixels.Length; index++)
            if (outside[index]) pixels[index].a = 0;

        var result = new Texture2D(width, height, TextureFormat.RGBA32,
            false)
        {
            name = textureName,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };
        result.SetPixels32(pixels);
        result.Apply(false, false);
        return result;
    }

    private void EnsureViralInfluencerVisualResource()
    {
        if (viralInfluencerFramesTexture != null &&
            viralInfluencerFramesTexture.name ==
            ViralInfluencerRuntimeTextureName)
            return;

        var source = LoadBundledTexture(ViralInfluencerFramesResource);
        if (source == null) return;
        var replacement = BuildTransparentCheckerboardTexture(source,
            ViralInfluencerRuntimeTextureName);
        if (replacement == null) return;

        var previous = viralInfluencerFramesTexture;
        viralInfluencerFramesTexture = replacement;
        ConfigureDissAnimationTexture(viralInfluencerFramesTexture);
        if (previous != null && previous.name.StartsWith(
                "Viral Influencer Frames Transparent"))
            Destroy(previous);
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

    private static Texture2D BuildCleanDissDefeatCeremonyTexture(
        Texture2D source)
    {
        if (source == null || !source.isReadable) return source;

        var pixels = source.GetPixels32();
        var frameWidth = source.width / 4;
        var frameHeight = source.height / 4;
        var changed = false;

        // The generated handoff frames contain three neutral-white matte
        // patches inside the chain loop. Limit cleanup to that small area in
        // the final column so white hair, shoes and character highlights stay
        // untouched.
        for (var y = 0; y < source.height; y++)
        {
            var topY = source.height - 1 - y;
            var row = topY / frameHeight;
            if (row < 1 || row > 3) continue;
            var localTopY = topY - row * frameHeight;
            if (localTopY < frameHeight * .27f ||
                localTopY > frameHeight * .72f) continue;

            for (var x = frameWidth * 3; x < source.width; x++)
            {
                var localX = x - frameWidth * 3;
                if (localX < frameWidth * .38f ||
                    localX > frameWidth * .80f) continue;

                var pixelIndex = y * source.width + x;
                var pixel = pixels[pixelIndex];
                var brightest = Mathf.Max(pixel.r,
                    Mathf.Max(pixel.g, pixel.b));
                var darkest = Mathf.Min(pixel.r,
                    Mathf.Min(pixel.g, pixel.b));
                var neutralBrightMatte = darkest >= 190 &&
                                         brightest - darkest <= 28;
                if (!neutralBrightMatte || pixel.a == 0) continue;
                pixel.a = 0;
                pixels[pixelIndex] = pixel;
                changed = true;
            }
        }

        if (!changed) return source;
        var texture = new Texture2D(source.width, source.height,
            TextureFormat.RGBA32, false)
        {
            name = "DissDefeatCeremonyFramesV1 Clean",
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };
        texture.SetPixels32(pixels);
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
        return titleScreenTexture != null && recordingDeskTexture != null &&
               internetStudioTexture != null &&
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
               viralInfluencerAvatarTexture != null &&
               viralActionIconsTexture != null &&
               feyaAvatarTexture != null &&
               feyaHalfBodyTexture != null &&
               feyaSmokingIdleFramesTexture != null &&
               settingsButtonIconTexture != null && studioCareerHudPlateTexture != null &&
               dissBattleRuntimePlateTexture != null &&
               dissBattleStagePlateTexture != null && dissBattleDefeatPlateTexture != null &&
               dissCrowdFramesTexture != null &&
               dissForegroundCrowdFramesTexture != null &&
               dissPlayerFramesTexture != null && dissOpponentFramesTexture != null &&
               dissDefeatCeremonyFramesTexture != null &&
               dissPlayerDefeatCeremonyFramesTexture != null &&
               dissNoteArrowTexture != null && dissNoteImpactFramesTexture != null &&
               customMelodySamplerPlateTexture != null && careerCityMapTexture != null &&
               careerMapLauncherIconTexture != null;
    }

    private void EnsureBundledVisualResources()
    {
        // Script recompiles preserve the old runtime texture references. Keep
        // versioned character resources outside the generic "everything is
        // non-null" early return so new Diss and Viral sheets replace cached
        // runtime textures immediately after a script reload.
        EnsureDissFighterVisualResources();
        EnsureViralPlayerVisualResources();
        EnsureFeyaHalfBodyVisualResource();
        EnsureBeatHardwarePlateVisualResource();
        EnsureRecordHardwarePlateVisualResource();
        EnsureViralInfluencerVisualResource();
        EnsureStudioSfxShelfIconAtlases();
        if (BundledVisualResourcesReady() ||
            Time.unscaledTime < nextBundledVisualResourceRetryAt)
            return;

        nextBundledVisualResourceRetryAt = Time.unscaledTime + 1f;
        LoadBundledVisualResources();
    }

    private void EnsureStudioSfxShelfIconAtlases()
    {
        for (var index = 0;
             index < studioSfxShelfIconAtlases.Length &&
             index < StudioSfxShelfIconAtlasResources.Length; index++)
        {
            var runtimeName = StudioSfxShelfRuntimeTexturePrefix +
                              (index + 1);
            if (studioSfxShelfIconAtlases[index] != null &&
                studioSfxShelfIconAtlases[index].name == runtimeName)
                continue;

            var source = LoadBundledTexture(
                StudioSfxShelfIconAtlasResources[index]);
            if (source == null) continue;
            var replacement = BuildTransparentSfxShelfAtlasTexture(source,
                runtimeName);
            if (replacement == null) continue;

            var previous = studioSfxShelfIconAtlases[index];
            studioSfxShelfIconAtlases[index] = replacement;
            ConfigureBundledTexture(studioSfxShelfIconAtlases[index]);
            if (previous != null && previous.name.StartsWith(
                    "Studio SFX Shelf Icon Atlas Transparent"))
                Destroy(previous);
        }
    }

    private static Texture2D BuildTransparentSfxShelfAtlasTexture(
        Texture2D source, string textureName)
    {
        if (source == null || !source.isReadable) return source;
        var width = source.width;
        var height = source.height;
        var pixels = source.GetPixels32();
        var outside = new bool[pixels.Length];
        var queue = new Queue<int>();

        bool IsBackground(int index)
        {
            var pixel = pixels[index];
            var maximum = Mathf.Max(pixel.r, Mathf.Max(pixel.g, pixel.b));
            var minimum = Mathf.Min(pixel.r, Mathf.Min(pixel.g, pixel.b));
            // The generated checkerboard is not perfectly flat: JPEG-like
            // ringing creates gray values well below the original squares.
            // Restrict the broader key to near-neutral pixels reached from an
            // atlas edge, so white artwork enclosed by the dark cartridge is
            // kept intact.
            return maximum >= 145 && maximum - minimum <= 30;
        }

        void Enqueue(int index)
        {
            if (index < 0 || index >= pixels.Length || outside[index] ||
                !IsBackground(index)) return;
            outside[index] = true;
            queue.Enqueue(index);
        }

        for (var x = 0; x < width; x++)
        {
            Enqueue(x);
            Enqueue((height - 1) * width + x);
        }
        for (var y = 0; y < height; y++)
        {
            Enqueue(y * width);
            Enqueue(y * width + width - 1);
        }
        while (queue.Count > 0)
        {
            var index = queue.Dequeue();
            var x = index % width;
            var y = index / width;
            for (var offsetY = -1; offsetY <= 1; offsetY++)
                for (var offsetX = -1; offsetX <= 1; offsetX++)
                {
                    if (offsetX == 0 && offsetY == 0) continue;
                    var neighborX = x + offsetX;
                    var neighborY = y + offsetY;
                    if (neighborX < 0 || neighborX >= width ||
                        neighborY < 0 || neighborY >= height)
                        continue;
                    Enqueue(neighborY * width + neighborX);
                }
        }
        for (var index = 0; index < pixels.Length; index++)
            if (outside[index]) pixels[index].a = 0;

        var result = new Texture2D(width, height, TextureFormat.RGBA32,
            false)
        {
            name = textureName,
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };
        result.SetPixels32(pixels);
        result.Apply(false, false);
        return result;
    }

    private void EnsureRecordHardwarePlateVisualResource()
    {
        const string plateName = "RecordHardwarePlateV4";
        if (recordHardwarePlateTexture != null &&
            recordHardwarePlateTexture.name == plateName)
            return;
        // Hot reload preserves the previous background reference, including
        // its baked RETAKE key. Upgrade it independently of the null check.
        var currentPlate = LoadBundledTexture("UI/" + plateName);
        if (currentPlate != null) recordHardwarePlateTexture = currentPlate;
    }

    private void EnsureBeatHardwarePlateVisualResource()
    {
        const string languageNeutralPlateName = "BeatHardwarePlateBakedV5";
        if (beatHardwarePlateTexture != null &&
            beatHardwarePlateTexture.name == languageNeutralPlateName)
            return;
        var languageNeutralPlate = LoadBundledTexture(
            "UI/" + languageNeutralPlateName);
        if (languageNeutralPlate != null)
            beatHardwarePlateTexture = languageNeutralPlate;
    }

    private void EnsureFeyaHalfBodyVisualResource()
    {
        const string transparentPortraitName = "UnknownContactHalfBody-v3";
        if (feyaHalfBodyTexture != null &&
            feyaHalfBodyTexture.name == transparentPortraitName)
            return;
        var transparentPortrait = LoadBundledTexture(
            "UI/" + transparentPortraitName);
        if (transparentPortrait != null)
        {
            feyaHalfBodyTexture = transparentPortrait;
            ConfigureBundledTexture(feyaHalfBodyTexture);
        }
    }

    private void EnsureDissFighterVisualResources()
    {
        if (dissDefeatCeremonyFramesTexture == null)
        {
            dissDefeatCeremonyFramesTexture =
                BuildCleanDissDefeatCeremonyTexture(LoadBundledTexture(
                    DissDefeatCeremonyFramesResource));
            ConfigureDissAnimationTexture(dissDefeatCeremonyFramesTexture);
        }

        if (dissPlayerDefeatCeremonyFramesTexture == null ||
            dissPlayerDefeatCeremonyFramesTexture.name !=
            DissPlayerDefeatRuntimeTextureName)
        {
            var source = LoadBundledTexture(DissPlayerDefeatFramesResource);
            var replacement = BuildTransparentCheckerboardTexture(source,
                DissPlayerDefeatRuntimeTextureName);
            if (replacement != null)
            {
                dissPlayerDefeatCeremonyFramesTexture = replacement;
                ConfigureDissAnimationTexture(
                    dissPlayerDefeatCeremonyFramesTexture);
            }
        }

        var heroChanged = dissPlayerFramesTexture == null ||
                          dissPlayerFramesTexture.name !=
                          DissHeroRuntimeTextureName;
        if (heroChanged)
        {
            var hero = BuildTransparentCheckerboardTexture(
                LoadBundledTexture(DissHeroFramesResource),
                DissHeroRuntimeTextureName);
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

    private void EnsureViralPlayerVisualResources()
    {
        for (var action = 0;
             action < viralPlayerActionFramesTextures.Length &&
             action < ViralPlayerActionFramesResources.Length; action++)
        {
            var runtimeName = "Viral Player Action Frames Transparent V2 " +
                              action;
            var current = viralPlayerActionFramesTextures[action];
            if (current != null && current.name == runtimeName) continue;

            var source = LoadBundledTexture(
                ViralPlayerActionFramesResources[action]);
            var replacement = BuildTransparentCheckerboardTexture(source,
                runtimeName);
            if (replacement == null) continue;
            viralPlayerActionFramesTextures[action] = replacement;
            ConfigureDissAnimationTexture(replacement);
        }
    }
}
