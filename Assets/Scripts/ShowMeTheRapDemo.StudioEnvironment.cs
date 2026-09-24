using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private Texture2D studioEnvironmentVignetteTexture;
    private Texture2D studioDeskOcclusionTexture;

    /// <summary>
    /// Draws a physical room sprite through the shared studio palette. The
    /// base multiply pulls every imported asset into the purple-black room,
    /// while narrow in-sprite bands provide directional warmth without the
    /// cut-out look of a full orange silhouette.
    /// </summary>
    private void DrawStudioEnvironmentIntegratedSprite(Rect rect,
        Texture texture, string placementKey)
    {
        if (texture == null) return;

        GUI.color = StudioEnvironmentSpriteTint(rect, placementKey);
        GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit, true);

        var shelf = StudioEnvironmentIsFurnitureShelf(placementKey);
        var lampPosition = internetStudioActive
            ? new Vector2(330f, 190f)
            : new Vector2(245f, 154f);
        var lampDistance = Vector2.Distance(rect.center, lampPosition);
        var warmInfluence = Mathf.Clamp01(1f - lampDistance / 850f);
        var warmStrength = (shelf ? .075f : .045f) +
                           warmInfluence * (shelf ? .055f : .075f);

        // Both bands stay inside the sprite's existing alpha. This reads as
        // light catching the lamp-facing material, never as an orange stroke.
        DrawStudioSpriteSection(rect, texture, 0f, .16f,
            new Color(1f, .58f, .30f, warmStrength * .42f));
        DrawStudioSpriteSection(rect, texture, 0f, .065f,
            new Color(1f, .72f, .43f, warmStrength));

        // Back-facing material loses brightness and saturation. The shelf is
        // deliberately pushed farther into the room's purple-black falloff.
        var backShade = shelf ? .20f : .085f;
        DrawStudioSpriteSection(rect, texture, .50f, .50f,
            new Color(.12f, .075f, .18f, backShade * .55f));
        DrawStudioSpriteSection(rect, texture, .72f, .28f,
            new Color(.075f, .04f, .13f, backShade));

        // The imported chair and microphone already contain strong orange
        // highlights. A restrained purple multiply settles those baked rims
        // into the same dim room palette instead of adding another light.
        if (internetStudioActive &&
            placementKey == ModularRoomController.InternetChairPlacementKey)
        {
            DrawStudioSpriteRegion(rect, texture, 0f, 0f, 1f, 1f,
                new Color(.14f, .095f, .19f, .115f));
            DrawStudioSpriteRegion(rect, texture, 0f, .02f,
                .20f, .96f, new Color(.10f, .070f, .16f, .075f));
        }
        else if (internetStudioActive && placementKey ==
                 ModularRoomController.InternetMicrophonePlacementKey)
        {
            DrawStudioSpriteRegion(rect, texture, 0f, 0f, 1f, 1f,
                new Color(.13f, .085f, .18f, .095f));
        }

        // The chapter-one shelf sits far from the lamp and close to the right
        // wall. Shade only pixels belonging to the sprite: the right-facing
        // structure and lower half settle into the room's purple ambient,
        // while the upper-left wood keeps the restrained warm key light.
        if (!internetStudioActive &&
            placementKey == ModularRoomController.CollectionShelfPlacementKey)
        {
            DrawStudioSpriteRegion(rect, texture,
                .48f, .08f, .52f, .92f,
                new Color(.055f, .026f, .105f, .10f));
            DrawStudioSpriteRegion(rect, texture,
                .10f, .48f, .90f, .52f,
                new Color(.042f, .020f, .085f, .11f));
            DrawStudioSpriteRegion(rect, texture,
                .58f, .58f, .42f, .42f,
                new Color(.030f, .014f, .070f, .08f));
        }
        GUI.color = Color.white;
    }

    private Color StudioEnvironmentSpriteTint(Rect rect,
        string placementKey)
    {
        var horizontalFalloff = Mathf.Clamp01(rect.center.x / 1180f);
        var ambient = Color.Lerp(
            new Color(.78f, .68f, .72f, 1f),
            new Color(.60f, .55f, .70f, 1f), horizontalFalloff);

        if (StudioEnvironmentIsFurnitureShelf(placementKey))
            return internetStudioActive
                ? new Color(.68f, .61f, .72f, 1f)
                : new Color(.68f, .62f, .72f, 1f);
        if (StudioEnvironmentIsChair(placementKey))
            return Color.Lerp(ambient,
                new Color(.58f, .52f, .65f, 1f), .48f);
        return ambient;
    }

    private static void DrawStudioSpriteSection(Rect rect, Texture texture,
        float normalizedX, float normalizedWidth, Color color)
    {
        if (rect.width <= 0f || rect.height <= 0f || texture == null ||
            normalizedWidth <= 0f)
            return;
        normalizedX = Mathf.Clamp01(normalizedX);
        normalizedWidth = Mathf.Clamp(normalizedWidth, 0f,
            1f - normalizedX);
        GUI.color = color;
        GUI.DrawTextureWithTexCoords(new Rect(
                rect.x + rect.width * normalizedX, rect.y,
                rect.width * normalizedWidth, rect.height), texture,
            new Rect(normalizedX, 0f, normalizedWidth, 1f), true);
    }

    private static void DrawStudioSpriteRegion(Rect rect, Texture texture,
        float normalizedX, float normalizedY, float normalizedWidth,
        float normalizedHeight, Color color)
    {
        if (rect.width <= 0f || rect.height <= 0f || texture == null ||
            normalizedWidth <= 0f || normalizedHeight <= 0f)
            return;
        normalizedX = Mathf.Clamp01(normalizedX);
        normalizedY = Mathf.Clamp01(normalizedY);
        normalizedWidth = Mathf.Clamp(normalizedWidth, 0f,
            1f - normalizedX);
        normalizedHeight = Mathf.Clamp(normalizedHeight, 0f,
            1f - normalizedY);
        GUI.color = color;
        GUI.DrawTextureWithTexCoords(new Rect(
                rect.x + rect.width * normalizedX,
                rect.y + rect.height * normalizedY,
                rect.width * normalizedWidth,
                rect.height * normalizedHeight), texture,
            new Rect(normalizedX,
                1f - normalizedY - normalizedHeight,
                normalizedWidth, normalizedHeight), true);
    }

    /// <summary>
    /// Contact shadows are authored by support type rather than by a generic
    /// bounding-box outline: desk equipment hugs the desktop, wheels get
    /// individual soft pools, and the collection shelf has four grounded feet.
    /// </summary>
    private void DrawStudioEnvironmentContactShadows(
        RoomPlacementEditItem[] items)
    {
        if (modularRoomController == null ||
            modularRoomController.ContactShadowTexture == null ||
            items == null)
            return;

        DrawStudioDeskLegContactShadows();
        for (var index = 0; index < items.Length; index++)
        {
            var item = items[index];
            if (item.hidden) continue;
            var body = item.visualRect;

            if (internetStudioActive &&
                item.key == ModularRoomController.InternetRugPlacementKey)
            {
                DrawInternetRugEdgeOcclusion(item);
                continue;
            }
            if (StudioEnvironmentIsChair(item.key))
            {
                // The chapter-two chair shadow belongs above the rug, so it
                // is drawn immediately before the chair rather than in this
                // floor-level prepass.
                if (item.key ==
                    ModularRoomController.InternetChairPlacementKey)
                    continue;
                DrawStudioSupportPointShadows(body,
                    new[] { .20f, .39f, .61f, .80f }, .945f, .16f,
                    .040f, .34f);
                continue;
            }
            if (StudioEnvironmentIsEquipmentRack(item.key))
            {
                // The chapter-two equipment rack sits beside the desk rather
                // than flush against the wall. A copied silhouette to its
                // right read as an artificial dark column, so keep only its
                // floor-contact shadows.
                DrawStudioSupportPointShadows(body,
                    new[] { .075f, .925f }, .988f, .12f,
                    .030f, .50f);
                DrawStudioContactShadow(new Rect(
                    body.x + body.width * .035f,
                    body.yMax - body.height * .020f,
                    body.width * .93f,
                    Mathf.Max(7f, body.height * .040f)), .20f);
                continue;
            }
            if (StudioEnvironmentIsCollectionShelf(item.key))
            {
                DrawStudioShelfWallShadow(item);
                if (item.key ==
                        ModularRoomController.CollectionShelfPlacementKey ||
                    item.key == ModularRoomController
                        .InternetCollectionShelfPlacementKey)
                {
                    DrawStudioShelfFootPixelContactShadows(item);
                    continue;
                }

                // A tight, dense core directly under each sole establishes
                // weight. The wider pass fades quickly into the floor in the
                // lamp's lower-right shadow direction; neither pass outlines
                // the furniture body.
                DrawStudioSupportPointShadows(body,
                    new[] { .065f, .935f }, .992f, .060f,
                    .012f, internetStudioActive ? .62f : .54f);
                DrawStudioSupportPointShadows(body,
                    new[] { .074f, .944f }, .994f, .135f,
                    .036f, internetStudioActive ? .23f : .19f);
                DrawStudioContactShadow(new Rect(
                    body.x + body.width * .025f,
                    body.yMax - body.height * .018f,
                    body.width * .95f,
                    Mathf.Max(6f, body.height * .040f)),
                    internetStudioActive ? .12f : .10f);
                continue;
            }
            if (StudioEnvironmentIsMicrophone(item.key))
            {
                if (item.key ==
                    ModularRoomController.InternetMicrophonePlacementKey)
                    continue;
                DrawStudioContactShadow(new Rect(
                    body.center.x - body.width * .27f,
                    body.yMax - body.height * .032f,
                    body.width * .54f,
                    Mathf.Max(7f, body.height * .045f)), .45f);
                continue;
            }
            if (StudioEnvironmentIsDeskDevice(item.key))
            {
                DrawStudioContactShadow(new Rect(
                    body.center.x - body.width * .39f,
                    body.yMax - Mathf.Max(4f, body.height * .045f),
                    body.width * .78f,
                    Mathf.Max(5f, body.height * .075f)), .30f);
            }
        }
        GUI.color = Color.white;
    }

    /// <summary>
    /// Draws contact marks that must sit above the chapter-two rug but below
    /// the corresponding furniture sprite. This is called from the sorted
    /// furniture loop immediately before each object is rendered.
    /// </summary>
    private void DrawInternetFurnitureOnRugContactShadow(
        RoomPlacementEditItem item)
    {
        if (!internetStudioActive || item.hidden || whiteTexture == null)
            return;
        if (item.key == ModularRoomController.InternetChairPlacementKey)
            DrawInternetChairWheelContactShadows(item);
        else if (item.key ==
                 ModularRoomController.InternetMicrophonePlacementKey)
            DrawInternetMicrophoneBaseContactShadow(item);
        GUI.color = Color.white;
    }

    private Rect StudioEnvironmentRenderedItemRect(
        RoomPlacementEditItem item)
    {
        var placement = StudioHomeSourcePixelRectToGuiRect(item.visualRect);
        if (modularRoomController == null) return placement;
        Texture texture = modularRoomController.GetDecorationTexture(item.key);
        if (texture == null)
        {
            var slot = modularRoomController.GetSlot(item.key);
            if (slot != null) texture = slot.DisplayTexture;
        }
        return texture == null
            ? placement
            : StudioTextureRenderedRect(placement, texture.width,
                texture.height, ScaleMode.ScaleToFit);
    }

    private void DrawInternetRugEdgeOcclusion(RoomPlacementEditItem item)
    {
        if (whiteTexture == null) return;
        var rug = StudioEnvironmentRenderedItemRect(item);

        // Back and side edges receive only a one-pixel floor-darkening mark.
        // Most of these strips are covered by the rug itself; the irregular
        // transparent fringe reveals just enough to remove the pasted-panel
        // read without creating a drop shadow.
        DrawStudioHardPixelRect(new Rect(
                rug.x + rug.width * .018f,
                rug.y + rug.height * .019f,
                rug.width * .964f, 1f),
            new Color(.105f, .045f, .070f, .24f));
        DrawStudioHardPixelRect(new Rect(
                rug.x + rug.width * .007f,
                rug.y + rug.height * .045f,
                2f, rug.height * .90f),
            new Color(.080f, .032f, .065f, .30f));
        DrawStudioHardPixelRect(new Rect(
                rug.x + rug.width * .991f,
                rug.y + rug.height * .055f,
                2f, rug.height * .89f),
            new Color(.080f, .032f, .065f, .28f));

        // The near edge is the strongest contact. Short stepped segments
        // avoid a perfectly straight UI-like rule while staying 2-3 px deep.
        DrawInternetRugFrontOcclusionSegment(rug, .012f, .145f, 0f, 2f);
        DrawInternetRugFrontOcclusionSegment(rug, .165f, .150f, 1f, 2f);
        DrawInternetRugFrontOcclusionSegment(rug, .323f, .165f, 0f, 3f);
        DrawInternetRugFrontOcclusionSegment(rug, .497f, .158f, 1f, 2f);
        DrawInternetRugFrontOcclusionSegment(rug, .664f, .145f, 0f, 3f);
        DrawInternetRugFrontOcclusionSegment(rug, .818f, .168f, 1f, 2f);
        GUI.color = Color.white;
    }

    private void DrawInternetRugFrontOcclusionSegment(Rect rug,
        float normalizedX, float normalizedWidth, float yOffset,
        float height)
    {
        DrawStudioHardPixelRect(new Rect(
                rug.x + rug.width * normalizedX,
                rug.y + rug.height * .978f + yOffset,
                rug.width * normalizedWidth, height),
            new Color(.070f, .024f, .055f, .52f));
    }

    private void DrawInternetChairWheelContactShadows(
        RoomPlacementEditItem item)
    {
        var chair = StudioEnvironmentRenderedItemRect(item);

        // A restrained, stepped AO patch beneath the hub remains subordinate
        // to the five discrete wheel contacts.
        DrawStudioHardPixelRect(new Rect(
                chair.x + chair.width * .38f,
                chair.y + chair.height * .805f,
                chair.width * .24f, 5f),
            new Color(.105f, .024f, .070f, .065f));
        DrawStudioHardPixelRect(new Rect(
                chair.x + chair.width * .32f,
                chair.y + chair.height * .835f,
                chair.width * .36f, 7f),
            new Color(.095f, .021f, .065f, .080f));
        DrawStudioHardPixelRect(new Rect(
                chair.x + chair.width * .36f,
                chair.y + chair.height * .875f,
                chair.width * .29f, 5f),
            new Color(.090f, .020f, .060f, .070f));

        DrawInternetChairWheelContact(chair, .265f, .904f, 15f);
        DrawInternetChairWheelContact(chair, .365f, .900f, 12f);
        DrawInternetChairWheelContact(chair, .500f, .934f, 16f);
        DrawInternetChairWheelContact(chair, .635f, .912f, 12f);
        DrawInternetChairWheelContact(chair, .730f, .905f, 15f);
    }

    private void DrawInternetChairWheelContact(Rect chair,
        float normalizedX, float normalizedY, float width)
    {
        var x = Mathf.Round(chair.x + chair.width * normalizedX);
        var y = Mathf.Round(chair.y + chair.height * normalizedY);
        DrawStudioHardPixelRect(new Rect(x - width * .62f, y + 2f,
                width * 1.24f, 1f),
            new Color(.135f, .038f, .085f, .20f));
        DrawStudioHardPixelRect(new Rect(x - width * .50f, y + 1f,
                width, 2f),
            new Color(.105f, .025f, .072f, .48f));
        DrawStudioHardPixelRect(new Rect(x - width * .34f, y,
                width * .68f, 2f),
            new Color(.062f, .016f, .052f, .82f));
        DrawStudioHardPixelRect(new Rect(x - width * .24f + 1f, y + 3f,
                width * .48f, 1f),
            new Color(.120f, .030f, .078f, .30f));
    }

    private void DrawInternetMicrophoneBaseContactShadow(
        RoomPlacementEditItem item)
    {
        var microphone = StudioEnvironmentRenderedItemRect(item);
        var centerX = Mathf.Round(microphone.x + microphone.width * .194f);
        var soleY = Mathf.Round(microphone.y + microphone.height * .996f);
        var width = Mathf.Max(24f, Mathf.Round(microphone.width * .405f));

        // A very short cast shadow follows the shared upper-left key light.
        // It remains much weaker than the contact core and never becomes a
        // generic ellipse.
        DrawStudioHardPixelRect(new Rect(centerX - width * .28f + 5f,
                soleY + 2f, width * 1.08f, 2f),
            new Color(.125f, .030f, .070f, .18f));
        DrawStudioHardPixelRect(new Rect(centerX + width * .08f + 8f,
                soleY + 4f, width * .72f, 1f),
            new Color(.140f, .038f, .082f, .12f));
        DrawInternetMicrophonePoleCastShadow(centerX, soleY, width);

        DrawStudioHardPixelRect(new Rect(centerX - width * .50f,
                soleY + 1f, width, 2f),
            new Color(.125f, .030f, .070f, .48f));
        DrawStudioHardPixelRect(new Rect(centerX - width * .42f,
                soleY, width * .84f, 2f),
            new Color(.070f, .016f, .052f, .84f));
        DrawStudioHardPixelRect(new Rect(centerX - width * .31f + 1f,
                soleY + 3f, width * .62f, 1f),
            new Color(.140f, .035f, .078f, .28f));
    }

    private void DrawInternetMicrophonePoleCastShadow(float baseCenterX,
        float soleY, float baseWidth)
    {
        var startX = baseCenterX + baseWidth * .30f;
        DrawStudioHardPixelRect(new Rect(startX, soleY + 1f, 8f, 1f),
            new Color(.130f, .034f, .078f, .14f));
        DrawStudioHardPixelRect(new Rect(startX + 7f, soleY + 2f, 8f, 1f),
            new Color(.130f, .034f, .078f, .12f));
        DrawStudioHardPixelRect(new Rect(startX + 14f, soleY + 3f, 7f, 1f),
            new Color(.130f, .034f, .078f, .095f));
        DrawStudioHardPixelRect(new Rect(startX + 20f, soleY + 4f, 6f, 1f),
            new Color(.130f, .034f, .078f, .070f));
    }

    private void DrawStudioHardPixelRect(Rect rect, Color color)
    {
        GUI.color = color;
        GUI.DrawTexture(new Rect(Mathf.Round(rect.x), Mathf.Round(rect.y),
            Mathf.Max(1f, Mathf.Round(rect.width)),
            Mathf.Max(1f, Mathf.Round(rect.height))), whiteTexture);
    }

    private void DrawStudioShelfWallShadow(
        RoomPlacementEditItem item)
    {
        var texture = modularRoomController.GetDecorationTexture(item.key);
        if (texture == null)
        {
            var slot = modularRoomController.GetSlot(item.key);
            if (slot != null) texture = slot.DisplayTexture;
        }
        if (texture == null) return;

        // Three low-opacity silhouettes spread toward the lower-right. Most
        // of each pass is covered by the real shelf; only the soft offset is
        // visible on the nearby wall and floor.
        var body = StudioHomeSourcePixelRectToGuiRect(item.visualRect);
        var offsets = new[]
        {
            new Vector2(5f, 4f),
            new Vector2(9f, 7f),
            new Vector2(14f, 11f)
        };
        for (var index = 0; index < offsets.Length; index++)
        {
            var spread = index * 1.5f;
            var shadow = new Rect(body.x + offsets[index].x - spread,
                body.y + offsets[index].y - spread,
                body.width + spread * 2f,
                body.height + spread * 2f);
            var opacity = index == 0 ? .050f : .032f;
            if (item.key == ModularRoomController.CollectionShelfPlacementKey)
                opacity *= 1.35f;
            else if (internetStudioActive)
                opacity *= 1.28f;
            GUI.color = new Color(.035f, .016f, .070f, opacity);
            GUI.DrawTexture(shadow, texture, ScaleMode.ScaleToFit, true);
        }
        GUI.color = Color.white;
    }

    private void DrawStudioCollectionShelfBoardDepth(Rect body)
    {
        if (modularRoomController == null ||
            modularRoomController.ContactShadowTexture == null)
            return;

        // Ratios follow the three authored wooden boards in
        // studio_collection_shelf_01.png. These shadows sit just below the
        // front lips, giving the shelves thickness without adding UI rules.
        var undersideRatios = new[] { .145f, .485f, .858f };
        for (var index = 0; index < undersideRatios.Length; index++)
        {
            var height = Mathf.Clamp(body.height * .024f, 4f, 12f);
            var shadow = new Rect(body.x + body.width * .060f,
                body.y + body.height * undersideRatios[index],
                body.width * .88f, height);
            var opacity = internetStudioActive
                ? index == 2 ? .17f : .145f
                : index == 2 ? .22f : .18f;
            GUI.color = new Color(.035f, .017f, .075f, opacity);
            GUI.DrawTexture(shadow,
                modularRoomController.ContactShadowTexture,
                ScaleMode.StretchToFill, true);
        }
        GUI.color = Color.white;
    }

    private void DrawStudioDeskLegContactShadows()
    {
        if (internetStudioActive)
        {
            DrawStudioContactShadow(new Rect(438f, 646f, 112f, 22f), .34f);
            DrawStudioContactShadow(new Rect(979f, 646f, 112f, 22f), .34f);
        }
        else
        {
            DrawStudioContactShadow(new Rect(205f, 842f, 100f, 21f), .38f);
            DrawStudioContactShadow(new Rect(958f, 842f, 108f, 21f), .38f);
        }
    }

    private void DrawStudioSupportPointShadows(Rect body,
        float[] normalizedPoints, float normalizedY, float widthRatio,
        float heightRatio, float opacity)
    {
        for (var point = 0; point < normalizedPoints.Length; point++)
            DrawStudioContactShadow(new Rect(
                body.x + body.width * normalizedPoints[point] -
                body.width * widthRatio * .5f,
                body.y + body.height * normalizedY -
                body.height * heightRatio * .5f,
                body.width * widthRatio,
                Mathf.Max(5f, body.height * heightRatio)), opacity);
    }

    /// <summary>
    /// Draws two short, stepped pixel shadows at the angled shelf's actual
    /// painted soles. The sprite is ScaleToFit inside its placement rect, so
    /// using the placement bottom directly would leave a visible gap below
    /// the feet because the PNG contains transparent padding.
    /// </summary>
    private void DrawStudioShelfFootPixelContactShadows(
        RoomPlacementEditItem item)
    {
        if (modularRoomController == null || whiteTexture == null) return;

        Texture texture = modularRoomController.GetDecorationTexture(item.key);
        if (texture == null)
        {
            var slot = modularRoomController.GetSlot(item.key);
            if (slot != null) texture = slot.DisplayTexture;
        }

        var placement = StudioHomeSourcePixelRectToGuiRect(item.visualRect);
        var sprite = texture == null
            ? placement
            : StudioTextureRenderedRect(placement, texture.width,
                texture.height, ScaleMode.ScaleToFit);

        // Values follow the two independent foot silhouettes in the angled
        // shelf PNG. Each resulting mark is only five logical pixels tall.
        DrawStudioShelfFootPixelContactShadow(sprite,
            .088f, .962f, .072f);
        DrawStudioShelfFootPixelContactShadow(sprite,
            .944f, .958f, .060f);
        GUI.color = Color.white;
    }

    private void DrawStudioShelfFootPixelContactShadow(Rect sprite,
        float normalizedX, float normalizedBottomY,
        float normalizedFootWidth)
    {
        var centerX = Mathf.Round(sprite.x + sprite.width * normalizedX);
        var soleY = Mathf.Round(sprite.y +
                                sprite.height * normalizedBottomY);
        var width = Mathf.Max(9f, Mathf.Round(
            sprite.width * normalizedFootWidth * 1.20f));

        // Discrete one-pixel rows keep the mark in the room's pixel language:
        // a dark core directly under the sole, then irregular stepped edges.
        GUI.color = new Color(.080f, .040f, .125f, .48f);
        DrawStudioShelfShadowPixelRow(centerX, soleY + 2f,
            width, 0f);
        GUI.color = new Color(.068f, .032f, .110f, .64f);
        DrawStudioShelfShadowPixelRow(centerX, soleY + 1f,
            width * .86f, -1f);
        GUI.color = new Color(.052f, .024f, .092f, .86f);
        DrawStudioShelfShadowPixelRow(centerX, soleY,
            width * .62f, 0f);
        DrawStudioShelfShadowPixelRow(centerX, soleY - 1f,
            width * .42f, 0f);
        GUI.color = new Color(.088f, .043f, .135f, .34f);
        DrawStudioShelfShadowPixelRow(centerX, soleY + 3f,
            width * .68f, 1f);
    }

    private void DrawStudioShelfShadowPixelRow(float centerX, float y,
        float width, float xOffset)
    {
        var snappedWidth = Mathf.Max(3f, Mathf.Round(width));
        GUI.DrawTexture(new Rect(
            Mathf.Round(centerX - snappedWidth * .5f + xOffset),
            Mathf.Round(y), snappedWidth, 1f), whiteTexture);
    }

    private void DrawStudioContactShadow(Rect sourceRect, float opacity)
    {
        GUI.color = new Color(.72f, .62f, .86f, opacity);
        GUI.DrawTexture(StudioHomeSourcePixelRectToGuiRect(sourceRect),
            modularRoomController.ContactShadowTexture,
            ScaleMode.StretchToFill, true);
    }

    /// <summary>
    /// Grades only the studio world. The call site deliberately precedes all
    /// HUD, placement, toast and dialogue rendering.
    /// </summary>
    private void DrawStudioWorldEnvironmentIntegration()
    {
        EnsureStudioEnvironmentTextures();
        var room = StudioHomeBackgroundCanvasRect();

        // One restrained purple-black ambient wash puts the background and
        // every foreground object in the same air without making the room
        // brighter or turning the window into a second key light.
        GUI.color = new Color(.024f, .014f, .052f, .045f);
        GUI.DrawTexture(room, whiteTexture);

        // The desk top occludes the hanging lamp. This broad, feathered shape
        // is intentionally strongest immediately below the top and includes
        // the chair's lower half, so the chair sits inside the desk cavity.
        var deskOcclusionSource = internetStudioActive
            ? new Rect(365f, 500f, 770f, 310f)
            : new Rect(168f, 595f, 955f, 330f);
        GUI.color = new Color(.010f, .004f, .026f,
            internetStudioActive ? .22f : .31f);
        GUI.DrawTexture(StudioHomeSourcePixelRectToGuiRect(
                deskOcclusionSource), studioDeskOcclusionTexture,
            ScaleMode.StretchToFill, true);

        // Gentle right-side falloff supports the left/top key-light read and
        // further settles the tall collection shelf into the wall and floor.
        if (studioLampGlowTexture != null)
        {
            GUI.color = new Color(.016f, .009f, .040f, .105f);
            GUI.DrawTexture(new Rect(760f, 155f, 520f, 650f),
                studioLampGlowTexture, ScaleMode.StretchToFill, true);
        }

        GUI.color = Color.white;
        GUI.DrawTexture(room, studioEnvironmentVignetteTexture,
            ScaleMode.StretchToFill, true);

        if (noiseTexture != null)
        {
            GUI.color = new Color(.18f, .10f, .27f, .022f);
            GUI.DrawTexture(room, noiseTexture, ScaleMode.StretchToFill,
                true);
        }
        GUI.color = Color.white;
    }

    private void EnsureStudioEnvironmentTextures()
    {
        if (studioEnvironmentVignetteTexture == null)
            studioEnvironmentVignetteTexture =
                BuildStudioEnvironmentVignetteTexture();
        if (studioDeskOcclusionTexture == null)
            studioDeskOcclusionTexture = BuildStudioDeskOcclusionTexture();
    }

    private static Texture2D BuildStudioEnvironmentVignetteTexture()
    {
        const int width = 96;
        const int height = 64;
        var texture = new Texture2D(width, height, TextureFormat.RGBA32,
            false)
        {
            name = "Studio World Vignette",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };
        var pixels = new Color32[width * height];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var nx = Mathf.Abs((x + .5f) / width * 2f - 1f);
            var ny = Mathf.Abs((y + .5f) / height * 2f - 1f);
            var edge = Mathf.Clamp01(Mathf.Max(nx * .88f, ny));
            var alpha = Mathf.Pow(edge, 2.7f) * .18f;
            pixels[y * width + x] = new Color32(10, 4, 24,
                (byte)Mathf.RoundToInt(alpha * 255f));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private static Texture2D BuildStudioDeskOcclusionTexture()
    {
        const int width = 64;
        const int height = 32;
        var texture = new Texture2D(width, height, TextureFormat.RGBA32,
            false)
        {
            name = "Studio Desk Occlusion",
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            hideFlags = HideFlags.DontSave
        };
        var pixels = new Color32[width * height];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var nx = (x + .5f) / width;
            var ny = (y + .5f) / height;
            var side = Mathf.SmoothStep(0f, 1f,
                           Mathf.Clamp01(nx * 8f)) *
                       Mathf.SmoothStep(0f, 1f,
                           Mathf.Clamp01((1f - nx) * 8f));
            var top = Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01(ny * 10f));
            var bottom = 1f - Mathf.SmoothStep(.70f, 1f, ny) * .58f;
            var alpha = side * top * bottom;
            pixels[y * width + x] = new Color32(255, 255, 255,
                (byte)Mathf.RoundToInt(alpha * 255f));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, false);
        return texture;
    }

    private void DisposeStudioEnvironmentResources()
    {
        if (studioEnvironmentVignetteTexture != null)
            Destroy(studioEnvironmentVignetteTexture);
        if (studioDeskOcclusionTexture != null)
            Destroy(studioDeskOcclusionTexture);
        studioEnvironmentVignetteTexture = null;
        studioDeskOcclusionTexture = null;
    }

    private static bool StudioEnvironmentIsCollectionShelf(string key) =>
        key == ModularRoomController.CollectionShelfPlacementKey ||
        key == ModularRoomController.InternetCollectionShelfPlacementKey;

    private static bool StudioEnvironmentIsEquipmentRack(string key) =>
        key == ModularRoomController.InternetEquipmentRackPlacementKey;

    private static bool StudioEnvironmentIsFurnitureShelf(string key) =>
        StudioEnvironmentIsCollectionShelf(key) ||
        StudioEnvironmentIsEquipmentRack(key);

    private static bool StudioEnvironmentIsChair(string key) =>
        key == ModularRoomController.ChairPlacementKey ||
        key == ModularRoomController.InternetChairPlacementKey;

    private static bool StudioEnvironmentIsMicrophone(string key) =>
        key == "MicrophoneSlot" ||
        key == ModularRoomController.InternetMicrophonePlacementKey;

    private static bool StudioEnvironmentIsDeskDevice(string key) =>
        key == "ComputerSlot" || key == "SpeakerLeftSlot" ||
        key == "SpeakerRightSlot" ||
        key == ModularRoomController.MidiPlacementKey ||
        key == ModularRoomController.VoiceChangerPlacementKey ||
        key == ModularRoomController.InternetComputerPlacementKey ||
        key == ModularRoomController.InternetSpeakerLeftPlacementKey ||
        key == ModularRoomController.InternetSpeakerRightPlacementKey ||
        key == ModularRoomController.InternetMidiPlacementKey;

    private static bool StudioEnvironmentUsesAuthoredContactShadow(
        string key) =>
        StudioEnvironmentIsChair(key) ||
        StudioEnvironmentIsFurnitureShelf(key) ||
        StudioEnvironmentIsMicrophone(key) ||
        StudioEnvironmentIsDeskDevice(key);
}
