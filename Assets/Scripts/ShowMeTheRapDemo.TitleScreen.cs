using System;
using UnityEngine;
using UnityEngine.SceneManagement;

public sealed partial class ShowMeTheRapDemo
{
    private const float TitleCanvasWidth = 1180f;
    private const float TitleCanvasHeight = 760f;
    private const float TitleArtworkHeight = 552f;
    private const string MainGameScenePath =
        "Assets/Scenes/ShowMeTheRapDemo.unity";
    private const string MainGameSceneName = "ShowMeTheRapDemo";

    private static bool startFreshCareerAfterReload;

    [SerializeField] private bool titleScreenOpen = true;
    private bool careerSaveAvailable;
    private bool titleNewGameConfirm;
    private bool titleNewGameResetFailed;
    private bool freshCareerReloadPending;
    private bool freshCareerResetComplete;
    private bool suppressCareerSaveForTitleReload;
    private int freshCareerLoadingRequestedFrame;
    private AsyncOperation freshCareerSceneLoad;
    private int titleMenuSelection;
    private float titleScreenStartedAt;
    private Texture2D titleScreenTexture;
    private Material titleScreenMotionMaterial;
    private RenderTexture titleScreenAnimatedTexture;
    private bool titleScreenMotionFrameReady;

    private void DrawTitleScreenRoot()
    {
        var oldMatrix = GUI.matrix;
        var scale = Mathf.Min(Screen.width / TitleCanvasWidth,
            Screen.height / TitleCanvasHeight);
        GUI.matrix = Matrix4x4.TRS(
            new Vector3((Screen.width - TitleCanvasWidth * scale) * .5f,
                (Screen.height - TitleCanvasHeight * scale) * .5f, 0f),
            Quaternion.identity, new Vector3(scale, scale, 1f));

        if (settingsOpen)
            HandleSettingsPointerInput();

        DrawTitleBackdrop();
        DrawTitleMenu();
        if (titleNewGameConfirm)
            DrawTitleNewGameConfirmation();
        if (freshCareerReloadPending)
            DrawTitleNewGameLoading();
        if (settingsOpen)
            DrawSettingsControl();
        if (!settingsOpen && !titleNewGameConfirm &&
            !freshCareerReloadPending)
            DrawBpmRhythmDebugLauncher();

        GUI.matrix = oldMatrix;
    }

    private void DrawTitleBackdrop()
    {
        GUI.color = new Color(.002f, .001f, .008f, 1f);
        GUI.DrawTexture(new Rect(0f, 0f, TitleCanvasWidth,
            TitleCanvasHeight), whiteTexture);

        var artwork = new Rect(0f, 0f, TitleCanvasWidth,
            TitleArtworkHeight);
        if (titleScreenTexture != null)
        {
            EnsureTitleScreenMotionResources();
            GUI.color = Color.white;
            GUI.DrawTexture(artwork,
                titleScreenMotionFrameReady &&
                titleScreenAnimatedTexture != null
                    ? (Texture) titleScreenAnimatedTexture
                    : titleScreenTexture,
                ScaleMode.StretchToFill, true);
        }

        if (noiseTexture != null)
        {
            GUI.color = new Color(1f, 1f, 1f, .025f);
            GUI.DrawTexture(artwork, noiseTexture, ScaleMode.StretchToFill);
        }
        GUI.color = new Color(0f, 0f, 0f, .075f);
        for (var y = 1f; y < artwork.height; y += 5f)
            GUI.DrawTexture(new Rect(artwork.x, artwork.y + y,
                artwork.width, 1f), whiteTexture);
        GUI.color = Color.white;
    }

    private void EnsureTitleScreenMotionResources()
    {
        if (titleScreenTexture == null) return;
        if (titleScreenMotionMaterial == null)
        {
            var shader = Resources.Load<Shader>(
                "Shaders/RapOrDieTitleMotion");
            if (shader == null)
                shader = Shader.Find("Hidden/RapOrDie/TitleMotion");
            if (TitleScreenMotionShaderUsable(shader))
            {
                titleScreenMotionMaterial = new Material(shader)
                {
                    name = "Rap Or Die Title Motion Material",
                    hideFlags = HideFlags.HideAndDontSave
                };
            }
        }
        if (titleScreenMotionMaterial == null ||
            !TitleScreenMotionShaderUsable(titleScreenMotionMaterial.shader))
        {
            titleScreenMotionFrameReady = false;
            return;
        }
        if (titleScreenAnimatedTexture != null &&
            (titleScreenAnimatedTexture.width != titleScreenTexture.width ||
             titleScreenAnimatedTexture.height != titleScreenTexture.height))
        {
            titleScreenAnimatedTexture.Release();
            Destroy(titleScreenAnimatedTexture);
            titleScreenAnimatedTexture = null;
            titleScreenMotionFrameReady = false;
        }
        if (titleScreenAnimatedTexture == null)
        {
            titleScreenAnimatedTexture = new RenderTexture(
                titleScreenTexture.width, titleScreenTexture.height, 0,
                RenderTextureFormat.ARGB32)
            {
                name = "Rap Or Die Animated Title",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false,
                hideFlags = HideFlags.HideAndDontSave
            };
            titleScreenAnimatedTexture.Create();
            titleScreenMotionFrameReady = false;
        }
    }

    private void UpdateTitleScreenMotion()
    {
        EnsureTitleScreenMotionResources();
        if (titleScreenTexture == null || titleScreenMotionMaterial == null ||
            titleScreenAnimatedTexture == null ||
            !TitleScreenMotionShaderUsable(titleScreenMotionMaterial.shader))
        {
            titleScreenMotionFrameReady = false;
            return;
        }
        titleScreenMotionMaterial.SetFloat("_MotionTime",
            Time.unscaledTime - titleScreenStartedAt);
        Graphics.Blit(titleScreenTexture, titleScreenAnimatedTexture,
            titleScreenMotionMaterial);
        titleScreenMotionFrameReady = true;
    }

    private static bool TitleScreenMotionShaderUsable(Shader shader)
    {
        if (shader == null || !shader.isSupported) return false;
#if UNITY_EDITOR
        if (UnityEditor.ShaderUtil.ShaderHasError(shader)) return false;
#endif
        return true;
    }

    private void DisposeTitleScreenMotionResources()
    {
        if (titleScreenAnimatedTexture != null)
        {
            titleScreenAnimatedTexture.Release();
            Destroy(titleScreenAnimatedTexture);
            titleScreenAnimatedTexture = null;
        }
        titleScreenMotionFrameReady = false;
        if (titleScreenMotionMaterial == null) return;
        Destroy(titleScreenMotionMaterial);
        titleScreenMotionMaterial = null;
    }

    private void DrawTitleMenu()
    {
        GUI.color = new Color(.004f, .002f, .011f, .98f);
        GUI.DrawTexture(new Rect(0f, TitleArtworkHeight,
            TitleCanvasWidth, TitleCanvasHeight - TitleArtworkHeight),
            whiteTexture);
        GUI.color = new Color(.66f, .18f, .82f, .38f);
        GUI.DrawTexture(new Rect(0f, TitleArtworkHeight, TitleCanvasWidth,
            2f), whiteTexture);
        GUI.color = new Color(.12f, .67f, 1f, .13f);
        GUI.DrawTexture(new Rect(0f, TitleArtworkHeight + 4f,
            TitleCanvasWidth, 1f), whiteTexture);
        GUI.color = Color.white;

        const float gap = 24f;
        const float buttonWidth = 330f;
        const float buttonHeight = 112f;
        const float startX = 71f;
        const float buttonY = 584f;

        var continueRect = new Rect(startX, buttonY,
            buttonWidth, buttonHeight);
        var newGameRect = new Rect(startX + buttonWidth + gap,
            buttonY, buttonWidth, buttonHeight);
        var settingsRect = new Rect(startX + (buttonWidth + gap) * 2f,
            buttonY, buttonWidth, buttonHeight);

        var interactive = !settingsOpen && !titleNewGameConfirm &&
                          !freshCareerReloadPending;
        if (DrawTitleMenuButton(continueRect, Loc("title.continue"),
                "CONTINUE SESSION", 0,
                careerSaveAvailable && interactive))
            ContinueCareerFromTitle();
        if (DrawTitleMenuButton(newGameRect, Loc("title.new_game"),
                "DROP A NEW TRACK", 1, interactive))
            RequestNewCareerFromTitle();
        if (DrawTitleMenuButton(settingsRect, Loc("title.settings"),
                "MIXER SETTINGS", 2, interactive))
        {
            PlayDialogueChoiceConfirm();
            settingsOpen = true;
        }

        if (!careerSaveAvailable)
        {
            var noSaveStyle = new GUIStyle(phoneNavStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 12,
                padding = new RectOffset(0, 0, 0, 0)
            };
            GUI.color = new Color(.52f, .48f, .60f, .82f);
            GUI.Label(new Rect(continueRect.x, continueRect.yMax + 13f,
                continueRect.width, 22f), Loc("title.no_save"), noSaveStyle);
            GUI.color = Color.white;
        }
    }

    private bool DrawTitleMenuButton(Rect rect, string label,
        string subtitle, int index, bool enabled)
    {
        var hovered = enabled && rect.Contains(Event.current.mousePosition);
        if (hovered) titleMenuSelection = index;
        var selected = enabled && titleMenuSelection == index;
        var edge = selected ? new Color(.84f, 1f, .34f) : beatLavender;
        var face = selected
            ? new Color(.61f, .96f, .015f, 1f)
            : enabled
                ? new Color(.035f, .017f, .055f, .99f)
                : new Color(.012f, .009f, .019f, .96f);
        if (!enabled) edge = new Color(.20f, .17f, .24f, .82f);
        DrawTitlePixelPlate(rect, face, edge, selected);

        var ink = !enabled
            ? new Color(.27f, .24f, .31f)
            : selected ? new Color(.016f, .018f, .011f)
                : new Color(.80f, .65f, .88f);
        DrawTitleMenuIcon(new Rect(rect.x + 19f, rect.y + 23f,
            70f, 66f), index, ink);

        var labelStyle = new GUIStyle(phoneButtonLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 25,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(4, 4, 0, 0),
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        labelStyle.normal.textColor = ink;
        var subtitleStyle = new GUIStyle(phoneNavStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 11,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(2, 2, 0, 0),
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        subtitleStyle.normal.textColor = new Color(ink.r, ink.g, ink.b,
            enabled ? .88f : .72f);
        GUI.color = Color.white;
        var textRect = new Rect(rect.x + 96f, rect.y + 22f,
            rect.width - 112f, 41f);
        GUI.Label(textRect, label, labelStyle);
        GUI.Label(new Rect(textRect.x, rect.y + 66f, textRect.width, 22f),
            subtitle, subtitleStyle);
        if (!enabled) return false;
        if (hovered) UseHandCursor(rect);
        return UiButton(rect, GUIContent.none, GUIStyle.none);
    }

    private void DrawTitlePixelPlate(Rect rect, Color face, Color edge,
        bool selected)
    {
        if (selected && studioLampGlowTexture != null)
        {
            GUI.color = new Color(.62f, 1f, .03f, .13f);
            GUI.DrawTexture(new Rect(rect.x - 13f, rect.y - 11f,
                rect.width + 26f, rect.height + 28f),
                studioLampGlowTexture, ScaleMode.StretchToFill, true);
        }

        DrawTitleCutPanel(new Rect(rect.x, rect.y + 11f, rect.width,
            rect.height), new Color(.075f, .025f, .105f, .98f));
        DrawTitleCutPanel(new Rect(rect.x, rect.y + 6f, rect.width,
            rect.height), new Color(.15f, .055f, .20f, .98f));
        DrawTitleCutPanel(rect, face);

        DrawTitlePixelRect(new Rect(rect.x + 9f, rect.y, rect.width - 18f,
            3f), edge);
        DrawTitlePixelRect(new Rect(rect.x + 9f, rect.yMax - 3f,
            rect.width - 18f, 3f), edge);
        DrawTitlePixelRect(new Rect(rect.x, rect.y + 9f, 3f,
            rect.height - 18f), edge);
        DrawTitlePixelRect(new Rect(rect.xMax - 3f, rect.y + 9f, 3f,
            rect.height - 18f), edge);
        DrawTitlePixelCorner(rect, edge, false, false);
        DrawTitlePixelCorner(rect, edge, true, false);
        DrawTitlePixelCorner(rect, edge, false, true);
        DrawTitlePixelCorner(rect, edge, true, true);

        var highlight = selected
            ? new Color(1f, 1f, .74f, .62f)
            : new Color(.91f, .70f, 1f, .25f);
        DrawTitlePixelRect(new Rect(rect.x + 15f, rect.y + 7f,
            rect.width - 30f, 2f), highlight);
        GUI.color = Color.white;
    }

    private void DrawTitleCutPanel(Rect rect, Color color)
    {
        DrawTitlePixelRect(new Rect(rect.x + 8f, rect.y,
            rect.width - 16f, rect.height), color);
        DrawTitlePixelRect(new Rect(rect.x + 4f, rect.y + 4f,
            rect.width - 8f, rect.height - 8f), color);
        DrawTitlePixelRect(new Rect(rect.x, rect.y + 8f,
            rect.width, rect.height - 16f), color);
    }

    private void DrawTitlePixelCorner(Rect rect, Color color, bool right,
        bool bottom)
    {
        var x = right ? rect.xMax : rect.x;
        var y = bottom ? rect.yMax : rect.y;
        DrawTitlePixelRect(new Rect(x + (right ? -8f : 4f),
            y + (bottom ? -7f : 4f), 4f, 3f), color);
        DrawTitlePixelRect(new Rect(x + (right ? -5f : 2f),
            y + (bottom ? -10f : 7f), 3f, 4f), color);
    }

    private void DrawTitleMenuIcon(Rect rect, int index, Color color)
    {
        if (index == 0)
            DrawTitleCassetteIcon(rect, color);
        else if (index == 1)
            DrawTitleNewTrackIcon(rect, color);
        else
            DrawTitleGearIcon(rect, color);
    }

    private void DrawTitleCassetteIcon(Rect rect, Color color)
    {
        var cassette = new Rect(rect.x + 5f, rect.y + 4f, 59f, 38f);
        DrawTitlePixelOutline(cassette, color, 4f);
        DrawTitlePixelOutline(new Rect(cassette.x + 10f, cassette.y + 10f,
            11f, 11f), color, 3f);
        DrawTitlePixelOutline(new Rect(cassette.xMax - 21f,
            cassette.y + 10f, 11f, 11f), color, 3f);
        DrawTitlePixelRect(new Rect(cassette.x + 25f, cassette.y + 17f,
            9f, 3f), color);
        DrawTitlePixelRect(new Rect(cassette.x + 12f, cassette.yMax - 9f,
            cassette.width - 24f, 3f), color);
        for (var row = 0; row < 5; row++)
        {
            var arrowWidth = 5f + (2f - Mathf.Abs(2f - row)) * 6f;
            DrawTitlePixelRect(new Rect(rect.x + 28f,
                rect.y + 45f + row * 3f, arrowWidth, 3f), color);
        }
    }

    private void DrawTitleNewTrackIcon(Rect rect, Color color)
    {
        DrawTitlePixelRect(new Rect(rect.x + 7f, rect.y + 18f, 32f, 10f),
            color);
        DrawTitlePixelRect(new Rect(rect.x + 18f, rect.y + 7f, 10f, 32f),
            color);
        DrawTitlePixelRect(new Rect(rect.x + 38f, rect.y + 25f, 16f, 8f),
            color);
        DrawTitlePixelRect(new Rect(rect.x + 32f, rect.y + 33f, 16f, 8f),
            color);
        DrawTitlePixelRect(new Rect(rect.x + 27f, rect.y + 41f, 14f, 8f),
            color);
        DrawTitlePixelRect(new Rect(rect.x + 32f, rect.y + 49f, 8f, 9f),
            color);
        DrawTitlePixelRect(new Rect(rect.x + 49f, rect.y + 48f, 5f, 10f),
            color);
        DrawTitlePixelRect(new Rect(rect.x + 57f, rect.y + 41f, 5f, 17f),
            color);
        DrawTitlePixelRect(new Rect(rect.x + 65f, rect.y + 31f, 5f, 27f),
            color);
    }

    private void DrawTitleGearIcon(Rect rect, Color color)
    {
        var hub = new Rect(rect.x + 19f, rect.y + 15f, 34f, 34f);
        DrawTitlePixelOutline(hub, color, 6f);
        DrawTitlePixelOutline(new Rect(hub.x + 11f, hub.y + 11f, 12f,
            12f), color, 4f);
        DrawTitlePixelRect(new Rect(hub.x + 10f, hub.y - 7f, 14f, 8f),
            color);
        DrawTitlePixelRect(new Rect(hub.x + 10f, hub.yMax - 1f, 14f, 8f),
            color);
        DrawTitlePixelRect(new Rect(hub.x - 7f, hub.y + 10f, 8f, 14f),
            color);
        DrawTitlePixelRect(new Rect(hub.xMax - 1f, hub.y + 10f, 8f, 14f),
            color);
        DrawTitlePixelRect(new Rect(hub.x - 3f, hub.y - 3f, 9f, 9f),
            color);
        DrawTitlePixelRect(new Rect(hub.xMax - 6f, hub.y - 3f, 9f, 9f),
            color);
        DrawTitlePixelRect(new Rect(hub.x - 3f, hub.yMax - 6f, 9f, 9f),
            color);
        DrawTitlePixelRect(new Rect(hub.xMax - 6f, hub.yMax - 6f, 9f, 9f),
            color);
    }

    private void DrawTitlePixelOutline(Rect rect, Color color,
        float thickness)
    {
        DrawTitlePixelRect(new Rect(rect.x, rect.y, rect.width, thickness),
            color);
        DrawTitlePixelRect(new Rect(rect.x, rect.yMax - thickness,
            rect.width, thickness), color);
        DrawTitlePixelRect(new Rect(rect.x, rect.y, thickness, rect.height),
            color);
        DrawTitlePixelRect(new Rect(rect.xMax - thickness, rect.y,
            thickness, rect.height), color);
    }

    private void DrawTitlePixelRect(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(rect, whiteTexture);
    }

    private void DrawTitleNewGameConfirmation()
    {
        GUI.color = new Color(0f, 0f, 0f, .76f);
        GUI.DrawTexture(new Rect(0f, 0f, TitleCanvasWidth,
            TitleCanvasHeight), whiteTexture);

        var panel = new Rect(310f, 226f, 560f, 292f);
        GUI.color = new Color(.010f, .006f, .021f, .99f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = beatRose;
        GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 4f),
            whiteTexture);
        GUI.color = beatLavender;
        GUI.DrawTexture(new Rect(panel.x, panel.yMax - 3f,
            panel.width, 3f), whiteTexture);
        GUI.color = Color.white;

        var headingStyle = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 28,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.Label(new Rect(panel.x + 32f, panel.y + 28f,
            panel.width - 64f, 48f), Loc("title.confirm.heading"),
            headingStyle);
        var copyStyle = new GUIStyle(bodyStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 17,
            wordWrap = true,
            padding = new RectOffset(10, 10, 0, 0)
        };
        GUI.color = new Color(.82f, .78f, .86f);
        GUI.Label(new Rect(panel.x + 48f, panel.y + 89f,
            panel.width - 96f, 72f), Loc(titleNewGameResetFailed
                ? "title.reset.failed" : "title.confirm.body"), copyStyle);
        GUI.color = Color.white;

        var cancel = new Rect(panel.x + 40f, panel.yMax - 92f,
            222f, 54f);
        var confirm = new Rect(panel.xMax - 262f, panel.yMax - 92f,
            222f, 54f);
        if (DrawTitleConfirmButton(cancel, Loc("title.confirm.cancel"),
                beatLavender))
        {
            PlayDialogueChoiceConfirm();
            titleNewGameConfirm = false;
        }
        if (DrawTitleConfirmButton(confirm, Loc("title.confirm.start"),
                beatRose))
            StartNewCareerFromTitle();
    }

    private bool DrawTitleConfirmButton(Rect rect, string label, Color edge)
    {
        var hovered = rect.Contains(Event.current.mousePosition);
        GUI.color = new Color(.025f, .014f, .038f, .98f);
        GUI.DrawTexture(rect, whiteTexture);
        GUI.color = hovered ? edge : new Color(edge.r, edge.g, edge.b, .58f);
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2f,
            rect.width, 2f), whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, 2f, rect.height), whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - 2f, rect.y,
            2f, rect.height), whiteTexture);
        GUI.color = Color.white;
        var style = new GUIStyle(phoneButtonLabelStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 18,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(6, 6, 0, 0)
        };
        GUI.Label(rect, label, style);
        if (hovered) UseHandCursor(rect);
        return UiButton(rect, GUIContent.none, GUIStyle.none);
    }

    private void DrawTitleNewGameLoading()
    {
        GUI.color = new Color(0f, 0f, 0f, .86f);
        GUI.DrawTexture(new Rect(0f, 0f, TitleCanvasWidth,
            TitleCanvasHeight), whiteTexture);

        var panel = new Rect(330f, 266f, 520f, 228f);
        GUI.color = new Color(.010f, .006f, .021f, .995f);
        GUI.DrawTexture(panel, whiteTexture);
        GUI.color = beatRose;
        GUI.DrawTexture(new Rect(panel.x, panel.y, panel.width, 4f),
            whiteTexture);
        GUI.color = beatLavender;
        GUI.DrawTexture(new Rect(panel.x, panel.yMax - 3f,
            panel.width, 3f), whiteTexture);

        var headingStyle = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 27,
            fontStyle = FontStyle.Bold,
            padding = new RectOffset(0, 0, 0, 0)
        };
        var dotCount = 1 + Mathf.FloorToInt(Time.unscaledTime * 3f) % 3;
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 30f, panel.y + 31f,
                panel.width - 60f, 45f),
            Loc("title.loading.heading") + new string('.', dotCount),
            headingStyle);

        var copyStyle = new GUIStyle(bodyStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 16,
            padding = new RectOffset(0, 0, 0, 0)
        };
        GUI.color = new Color(.78f, .74f, .84f);
        GUI.Label(new Rect(panel.x + 36f, panel.y + 86f,
                panel.width - 72f, 30f),
            Loc(freshCareerResetComplete
                ? "title.loading.scene" : "title.loading.reset"),
            copyStyle);

        var track = new Rect(panel.x + 52f, panel.y + 146f,
            panel.width - 104f, 14f);
        GUI.color = new Color(.16f, .12f, .22f, 1f);
        GUI.DrawTexture(track, whiteTexture);
        var progress = freshCareerSceneLoad == null
            ? .04f
            : Mathf.Clamp01(freshCareerSceneLoad.progress / .9f);
        GUI.color = Color.Lerp(beatRose, acid, progress);
        GUI.DrawTexture(new Rect(track.x, track.y,
            Mathf.Max(8f, track.width * progress), track.height),
            whiteTexture);
        GUI.color = Color.white;
    }

    private void UpdateTitleScreenInput()
    {
        if (freshCareerReloadPending) return;
        if (settingsOpen)
        {
            if (Input.GetKeyDown(KeyCode.Escape)) CloseSettings();
            return;
        }
        if (titleNewGameConfirm)
        {
            if (Input.GetKeyDown(KeyCode.Escape))
                titleNewGameConfirm = false;
            else if (Input.GetKeyDown(KeyCode.Return) ||
                     Input.GetKeyDown(KeyCode.KeypadEnter))
                StartNewCareerFromTitle();
            return;
        }

        if (Input.GetKeyDown(KeyCode.LeftArrow) ||
            Input.GetKeyDown(KeyCode.A))
            MoveTitleMenuSelection(-1);
        if (Input.GetKeyDown(KeyCode.RightArrow) ||
            Input.GetKeyDown(KeyCode.D))
            MoveTitleMenuSelection(1);
        if (!Input.GetKeyDown(KeyCode.Return) &&
            !Input.GetKeyDown(KeyCode.KeypadEnter) &&
            !Input.GetKeyDown(KeyCode.Space)) return;

        if (titleMenuSelection == 0 && careerSaveAvailable)
            ContinueCareerFromTitle();
        else if (titleMenuSelection == 1)
            RequestNewCareerFromTitle();
        else if (titleMenuSelection == 2)
        {
            PlayDialogueChoiceConfirm();
            settingsOpen = true;
        }
    }

    private void MoveTitleMenuSelection(int direction)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            titleMenuSelection = (titleMenuSelection + direction + 3) % 3;
            if (titleMenuSelection != 0 || careerSaveAvailable) break;
        }
        PlayReleaseSfx(releaseTickClip,
            .96f + titleMenuSelection * .035f, .28f);
    }

    private void ContinueCareerFromTitle()
    {
        if (!careerSaveAvailable) return;
        PlayDialogueChoiceConfirm();
        settingsOpen = false;
        titleScreenOpen = false;
        phoneNotificationWasPending = false;
        ResumeFreestyleAfterCareerLoadIfReady();
    }

    private void StartTitleScreenMusicImmediately()
    {
        if (lobbyBgmSource == null || lobbyBgmSource.clip == null ||
            lobbyBgmSource.isPlaying) return;
        lobbyBgmSource.time = Mathf.Min(8f,
            Mathf.Max(0f, lobbyBgmSource.clip.length - .05f));
        lobbyBgmSource.volume = .14f;
        lobbyBgmSource.Play();
    }

    private void RequestNewCareerFromTitle()
    {
        titleNewGameResetFailed = false;
        // An orphaned library/sample still belongs to the old career even if
        // its main save is missing or unreadable.
        try
        {
            if (careerSaveAvailable || CareerResetStorage.HasData(Application.persistentDataPath))
            {
                PlayDialogueChoiceConfirm();
                titleNewGameConfirm = true;
                return;
            }
        }
        catch (Exception exception)
        {
            ShowNewCareerResetFailure(exception);
            return;
        }
        StartNewCareerFromTitle();
    }

    private void StartNewCareerFromTitle()
    {
        if (freshCareerReloadPending) return;
        PlayDialogueChoiceConfirm();
        titleNewGameConfirm = false;
        titleNewGameResetFailed = false;
        suppressCareerSaveForTitleReload = true;
        freshCareerReloadPending = true;
        freshCareerResetComplete = false;
        freshCareerSceneLoad = null;
        freshCareerLoadingRequestedFrame = Time.frameCount;
    }

    private void ReloadFreshCareerSceneIfPending()
    {
        if (!freshCareerReloadPending) return;

        // The click arrives during an IMGUI pass. Keep the current scene alive
        // through the following frame so the loading overlay is actually
        // presented before filesystem work or scene initialization can block.
        if (Time.frameCount <= freshCareerLoadingRequestedFrame + 1) return;

        try
        {
            if (!freshCareerResetComplete)
            {
                StopCustomMelodyCapture(true);
                CancelMixAlchemyRender();
                StopAlchemySourcePreview();
                DeleteCareerFilesForNewGame();
                DemoPreferences.ResetCareerProgress();
                startFreshCareerAfterReload = true;
                freshCareerResetComplete = true;
            }

            if (freshCareerSceneLoad != null)
            {
                if (freshCareerSceneLoad.progress >= .9f)
                    freshCareerSceneLoad.allowSceneActivation = true;
                return;
            }

            // Unity can restore an unsaved editor session as
            // Temp/__Backupscenes/0.backup. Reloading the active scene in
            // that state leaves New Game pointing at the temporary recovery
            // scene. Resolve the real game scene from Build Settings instead.
            var buildIndex = SceneUtility.GetBuildIndexByScenePath(
                MainGameScenePath);
            if (buildIndex >= 0)
                freshCareerSceneLoad = SceneManager.LoadSceneAsync(buildIndex);
            else
                freshCareerSceneLoad = SceneManager.LoadSceneAsync(
                    MainGameSceneName);
            if (freshCareerSceneLoad == null)
                throw new InvalidOperationException(
                    "Unity did not create the new-game scene load operation.");
            // Hold activation until a later Update. Besides keeping the loading
            // UI responsive while Unity reads the scene, this prevents a very
            // fast load from replacing the scene in the same frame it began.
            freshCareerSceneLoad.allowSceneActivation = false;
        }
        catch (Exception exception)
        {
            suppressCareerSaveForTitleReload = false;
            ShowNewCareerResetFailure(exception);
        }
    }

    private static void DeleteCareerFilesForNewGame()
    {
        CareerResetStorage.Clear(Application.persistentDataPath);
    }

    private void ShowNewCareerResetFailure(Exception exception)
    {
        startFreshCareerAfterReload = false;
        freshCareerReloadPending = false;
        freshCareerResetComplete = false;
        freshCareerSceneLoad = null;
        titleNewGameConfirm = true;
        titleNewGameResetFailed = true;
        Debug.LogWarning("New game reset failed: " + exception.Message);
    }
}
