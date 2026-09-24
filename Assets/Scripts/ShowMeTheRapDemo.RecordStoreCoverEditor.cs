using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private static readonly Dictionary<string, string>
        RecordStoreCoverAssetNamesZh = new Dictionary<string, string>
        {
            { "night_city", "城市夜景" }, { "alley", "暗巷" },
            { "subway", "地铁" }, { "rooftop", "屋顶" },
            { "basement", "地下室" }, { "empty_road", "空路" },
            { "powerlines", "电线天空" }, { "static_room", "静止房间" },
            { "desktop_noise", "屏幕噪点" }, { "black_void", "纯黑" },
            { "paper_wall", "纸墙" }, { "purple_abstract", "暗紫抽象" },
            { "bg_blue_sky", "蓝天" }, { "bg_cloud_sea", "云海" },
            { "bg_palm_sunset", "棕榈夕阳" },
            { "bg_ocean_sunset", "海边落日" },
            { "bg_concrete_slabs", "水泥墙" },
            { "bg_red_brick", "砖墙" }, { "bg_fence_city", "城市铁网" },
            { "bg_poster_wall", "海报墙" },
            { "bg_vhs_static", "电视噪点" },
            { "bg_iridescent", "镭射" },
            { "bg_dirty_checker", "旧棋盘格" },
            { "bg_graffiti_doodles", "手绘涂鸦" },
            { "texture_blocks", "色块纹理" },
            { "texture_cracks", "裂纹" }, { "texture_dust", "灰尘" },
            { "texture_grain", "胶片颗粒" },
            { "texture_mesh", "网纹" }, { "texture_paper", "纸张纹理" },
            { "texture_photocopy", "复印纹理" },
            { "texture_purple_dust", "紫色粉尘" },
            { "texture_rgb_lines", "彩色扫描线" },
            { "texture_scanlines", "扫描线" },
            { "human_silhouette", "人物剪影" },
            { "hooded_person", "兜帽人物" }, { "back_view", "背影" },
            { "hair_silhouette", "长发剪影" },
            { "hands_on_head", "抱头人物" }, { "skull", "骷髅" },
            { "hood_mask", "兜帽面具" }, { "bucket_mask", "桶形面具" },
            { "purple_rapper", "紫衣说唱者" }, { "angel", "天使" },
            { "black_cat", "黑猫" }, { "crow", "乌鸦" },
            { "microphone_hand", "手持麦克风" },
            { "balaclava", "头套" }, { "prayer_hands", "祈祷之手" },
            { "crt", "老电视" }, { "boombox", "收录机" },
            { "cassette", "磁带" }, { "cd", "CD" },
            { "headphones", "耳机" }, { "cigarette", "香烟" },
            { "cup", "杯子" }, { "street_light", "路灯" },
            { "chain_fence", "铁丝网" }, { "dumpster", "垃圾箱" },
            { "hydrant", "消防栓" }, { "telephone", "电话" },
            { "medicine", "药瓶" }, { "spray_can", "喷漆罐" },
            { "lighter", "打火机" }, { "trash_bag", "垃圾袋" },
            { "banana", "香蕉" }, { "toilet", "马桶" },
            { "microwave", "微波炉" }, { "old_computer", "旧电脑" },
            { "traffic_cone", "路锥" }, { "plastic_chair", "塑料椅" },
            { "pizza", "披萨" }, { "fish", "鱼" },
            { "star", "星星" }, { "heart", "心脏" },
            { "cross", "十字" }, { "fire", "火焰" },
            { "broken_heart", "心碎" }, { "eye", "眼睛" },
            { "smiley", "笑脸" }, { "barcode", "条形码" },
            { "advisory", "警示标签" }, { "warning", "警告" },
            { "cursor", "光标" }, { "love", "LOVE" },
            { "sad_face", "悲伤脸" }, { "target", "靶心" },
            { "rose", "玫瑰" }, { "blue_fire", "蓝色火焰" },
            { "meme_cat_white", "白猫" }, { "meme_cat_shout", "呐喊猫" },
            { "meme_cat_blue", "蓝猫" }, { "meme_cat_black", "黑猫梗图" },
            { "meme_cat_tuxedo", "燕尾服猫" },
            { "meme_hamster", "仓鼠" }, { "meme_pigeon", "鸽子" },
            { "meme_alien", "外星人" }, { "meme_mannequin", "假人" },
            { "meme_t_pose", "T形人物" }, { "meme_404", "404" },
            { "meme_wtf", "WTF" }, { "meme_lol", "LOL" },
            { "meme_bruh", "BRUH" }, { "meme_no_signal", "无信号" },
            { "meme_loading", "载入中" }, { "meme_error", "错误" },
            { "meme_giant_cursor", "巨大光标" },
            { "meme_hourglass", "沙漏" }, { "meme_sad_file", "悲伤文件" },
            { "meme_system_popup", "系统弹窗" },
            { "meme_warning_popup", "警告弹窗" },
            { "meme_loading_popup", "载入弹窗" },
            { "meme_trash_cat", "垃圾桶猫" },
            { "graphic_checker", "棋盘格" }, { "graphic_grid", "网格" },
            { "graphic_wire", "线框" }, { "graphic_spiral", "螺旋" },
            { "graphic_globe", "地球" }, { "graphic_waveform", "波形" },
            { "graphic_flames", "火焰纹" },
            { "graphic_window_frame", "窗口框" },
            { "manga_girl_awkward", "漫画女孩·尴尬" },
            { "manga_girl_side_eye", "漫画女孩·侧目" },
            { "manga_girl_shocked", "漫画女孩·震惊" },
            { "manga_girl_tired", "漫画女孩·疲惫" },
            { "manga_girl_smirk", "漫画女孩·冷笑" },
            { "manga_girl_tearful", "漫画女孩·落泪" },
            { "manga_girl_confused", "漫画女孩·困惑" },
            { "manga_girl_angry", "漫画女孩·压怒" }
        };

    private static readonly string[] RecordStoreCoverFontIds =
    {
        "bold", "handwritten", "industrial", "pixel", "typewriter"
    };

    private static readonly string[] RecordStoreCoverFontNamesZh =
    {
        "粗体", "手写", "工业", "像素", "打字机"
    };

    [NonSerialized] private AlbumCoverCatalog recordStoreCoverCatalog;
    [NonSerialized] private AlbumCoverRenderer recordStoreCoverRenderer;
    [NonSerialized] private AlbumCoverData recordStoreCoverRecipe;
    [NonSerialized] private Texture2D recordStoreCoverPreviewTexture;
    [NonSerialized] private string[] recordStoreCoverBackgroundIds =
        Array.Empty<string>();
    [NonSerialized] private string[] recordStoreCoverBackgroundNames =
        Array.Empty<string>();
    [NonSerialized] private string[] recordStoreCoverPatternIds =
        Array.Empty<string>();
    [NonSerialized] private string[] recordStoreCoverPatternNames =
        Array.Empty<string>();
    private bool recordStoreCoverPreviewDirty;
    private int recordStoreCoverPaletteTab;
    private Vector2 recordStoreCoverAssetScroll;
    private int recordStoreCoverSelectedLayer = -1;
    private bool recordStoreCoverLayerDragging;
    private Vector2 recordStoreCoverLayerDragOffset;
    private string recordStoreCoverPaletteDragAsset = "";

    private void BeginRecordStoreCoverEditor()
    {
        DisposeRecordStoreCoverEditor();
        recordStoreCoverCatalog = AlbumCoverService.LoadCatalog();
        BuildRecordStoreCoverPalettes();
        recordStoreCoverRenderer =
            new AlbumCoverRenderer(recordStoreCoverCatalog);
        var seedText = string.Join("|", recordStoreSelectedSongIds) + "|" +
                       DateTime.UtcNow.Ticks;
        var seed = AlbumCoverGenerator.StableSeed(seedText);
        recordStoreCoverRecipe = new AlbumCoverData
        {
            version = 1,
            seed = seed,
            size = 512,
            catalogVersion = recordStoreCoverCatalog.version,
            composition = "player_custom",
            palette = "purple",
            title = "",
            printedTitle = "UNTITLED",
            pngFile = "record_album_" + ((uint)seed).ToString("x8") +
                      "_v1.png",
            published = true,
            tags = new AlbumCoverVisualTags()
        };
        recordStoreCoverRecipe.layers.Add(new AlbumCoverLayer
        {
            assetId = "black_void",
            category = "background",
            x = 0f,
            y = 0f,
            width = 1f,
            height = 1f,
            opacity = 1f,
            tint = "#FFFFFF"
        });
        recordStoreCoverRecipe.layers.Add(new AlbumCoverLayer
        {
            category = "text",
            text = "UNTITLED",
            fontPreset = "pixel",
            x = .09f,
            y = .08f,
            width = .82f,
            height = .18f,
            opacity = 1f,
            tint = "#FFFFFF"
        });
        recordStoreCoverPaletteTab = 0;
        recordStoreCoverAssetScroll = Vector2.zero;
        recordStoreCoverSelectedLayer = 1;
        recordStoreCoverPreviewDirty = true;
    }

    private void DrawRecordStoreCoverEditor()
    {
        if (recordStoreCoverRecipe == null) BeginRecordStoreCoverEditor();
        GUI.color = new Color(.006f, .004f, .016f, .91f);
        GUI.DrawTexture(new Rect(0f, 60f, 1180f, 700f), whiteTexture);
        GUI.color = Color.white;

        var heading = new GUIStyle(titleStyle)
        {
            fontSize = 29,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(0, 0, 0, 0)
        };
        heading.normal.textColor = Color.white;
        GUI.Label(new Rect(58f, 76f, 480f, 54f),
            SettingsText("制作专辑封面", "MAKE THE ALBUM COVER"), heading);
        var hint = new GUIStyle(bodyStyle)
        {
            fontSize = 13,
            alignment = TextAnchor.MiddleLeft
        };
        hint.normal.textColor = beatLavender;
        GUI.Label(new Rect(60f, 122f, 680f, 28f), SettingsText(
            "拖入图案，然后移动、缩放、翻转或删除。",
            "DRAG IN ART, THEN MOVE, SCALE, FLIP OR DELETE."), hint);

        var canvas = new Rect(58f, 166f, 472f, 472f);
        GUI.color = new Color(.01f, .006f, .018f, 1f);
        GUI.DrawTexture(new Rect(canvas.x - 8f, canvas.y - 8f,
            canvas.width + 16f, canvas.height + 16f), whiteTexture);
        var preview = RecordStoreCoverPreview();
        GUI.color = Color.white;
        if (preview != null)
            GUI.DrawTexture(canvas, preview, ScaleMode.StretchToFill, false);
        DrawRecordStoreCoverCanvasSelection(canvas);
        HandleRecordStoreCoverCanvasInput(canvas);

        var side = new Rect(562f, 92f, 588f, 546f);
        DrawRecordStoreOverlayPanel(side, new Color(.30f, .22f, .38f));
        DrawRecordStoreCoverTabs(side);
        if (recordStoreCoverPaletteTab == 0)
            DrawRecordStoreCoverAssetPalette(side,
                recordStoreCoverBackgroundIds,
                recordStoreCoverBackgroundNames, true);
        else if (recordStoreCoverPaletteTab == 1)
            DrawRecordStoreCoverAssetPalette(side,
                recordStoreCoverPatternIds,
                recordStoreCoverPatternNames, false);
        else
            DrawRecordStoreCoverTextPalette(side);
        DrawRecordStoreCoverLayerControls(side);
        FinishRecordStoreCoverPaletteDrag(canvas);

        var finish = new Rect(850f, 656f, 300f, 72f);
        if (DrawRecordStorePrimaryButton(finish,
                SettingsText("完成封面  →", "FINISH COVER  →")))
        {
            SyncRecordStoreCoverTitleLayer();
            recordStorePage = RecordStorePageAlbumPressing;
        }
    }

    private void DrawRecordStoreCoverTabs(Rect side)
    {
        var names = new[]
        {
            SettingsText("背景", "BACKGROUND"),
            SettingsText("图案", "ART"),
            SettingsText("文字", "TEXT")
        };
        for (var index = 0; index < names.Length; index++)
        {
            var rect = new Rect(side.x + 18f + index * 182f,
                side.y + 18f, 170f, 44f);
            var active = recordStoreCoverPaletteTab == index;
            GUI.color = active ? beatRose : new Color(.055f, .035f, .075f);
            GUI.DrawTexture(rect, whiteTexture);
            GUI.color = Color.white;
            var style = new GUIStyle(phoneNavStyle)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 13,
                fontStyle = FontStyle.Bold
            };
            style.normal.textColor = active
                ? new Color(.04f, .01f, .04f) : beatLavender;
            if (UiButton(rect, names[index], style))
            {
                if (recordStoreCoverPaletteTab != index)
                    recordStoreCoverAssetScroll = Vector2.zero;
                recordStoreCoverPaletteTab = index;
            }
        }
    }

    private void BuildRecordStoreCoverPalettes()
    {
        var backgrounds = new List<string>();
        var backgroundNames = new List<string>();
        var patterns = new List<string>();
        var patternNames = new List<string>();
        if (recordStoreCoverCatalog == null ||
            recordStoreCoverCatalog.assets == null) return;

        for (var index = 0; index < recordStoreCoverCatalog.assets.Count;
             index++)
        {
            var asset = recordStoreCoverCatalog.assets[index];
            if (asset == null ||
                (asset.category != "background" &&
                 asset.category != "texture")) continue;
            backgrounds.Add(asset.id);
            backgroundNames.Add(RecordStoreCoverAssetName(asset.id));
        }

        // These are the same five transparent pools used by the automatic
        // single-cover generator. Keep symbols first for the common stickers,
        // then expose every character, object, graphic and meme asset.
        var categories = new[]
            { "symbol", "subject", "object", "graphic", "meme" };
        for (var categoryIndex = 0;
             categoryIndex < categories.Length; categoryIndex++)
        for (var assetIndex = 0;
             assetIndex < recordStoreCoverCatalog.assets.Count; assetIndex++)
        {
            var asset = recordStoreCoverCatalog.assets[assetIndex];
            if (asset == null || !asset.cutout ||
                asset.category != categories[categoryIndex]) continue;
            patterns.Add(asset.id);
            patternNames.Add(RecordStoreCoverAssetName(asset.id));
        }

        recordStoreCoverBackgroundIds = backgrounds.ToArray();
        recordStoreCoverBackgroundNames = backgroundNames.ToArray();
        recordStoreCoverPatternIds = patterns.ToArray();
        recordStoreCoverPatternNames = patternNames.ToArray();
    }

    private static string RecordStoreCoverAssetName(string id)
    {
        if (!string.IsNullOrEmpty(id) &&
            RecordStoreCoverAssetNamesZh.TryGetValue(id, out var name))
            return name;
        return string.IsNullOrEmpty(id) ? "—" : id.Replace('_', ' ');
    }

    private void DrawRecordStoreCoverAssetPalette(Rect side, string[] ids,
        string[] chineseNames, bool background)
    {
        var viewport = new Rect(side.x + 18f, side.y + 76f,
            side.width - 36f, side.height - 190f);
        var rows = Mathf.CeilToInt(ids.Length / 4f);
        var content = new Rect(0f, 0f, viewport.width - 18f,
            Mathf.Max(viewport.height, rows * 112f + 6f));
        recordStoreCoverAssetScroll = GUI.BeginScrollView(viewport,
            recordStoreCoverAssetScroll, content, false, true);
        for (var index = 0; index < ids.Length; index++)
        {
            var column = index % 4;
            var row = index / 4;
            var tile = new Rect(2f + column * 134f,
                4f + row * 112f, 126f, 100f);
            var selected = background &&
                recordStoreCoverRecipe.layers.Count > 0 &&
                recordStoreCoverRecipe.layers[0].assetId == ids[index];
            GUI.color = selected ? new Color(.15f, .055f, .16f) :
                new Color(.03f, .02f, .045f);
            GUI.DrawTexture(tile, whiteTexture);
            GUI.color = selected ? beatRose : new Color(.25f, .19f, .32f);
            DrawLivehousePixelFrame(tile, selected ? 2f : 1f);
            var thumb = RecordStoreCoverAssetTexture(ids[index]);
            if (thumb != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(tile.x + 7f, tile.y + 6f,
                    tile.width - 14f, 68f), thumb, ScaleMode.ScaleToFit,
                    true);
            }
            var label = new GUIStyle(smallStyle)
            {
                fontSize = 10,
                alignment = TextAnchor.MiddleCenter
            };
            label.normal.textColor = beatLavender;
            GUI.color = Color.white;
            GUI.Label(new Rect(tile.x + 4f, tile.y + 75f,
                tile.width - 8f, 20f), SettingsText(chineseNames[index],
                ids[index].Replace('_', ' ').ToUpperInvariant()), label);
            UseHandCursor(tile);
            var current = Event.current;
            if (current.type != EventType.MouseDown || current.button != 0 ||
                !tile.Contains(current.mousePosition)) continue;
            if (background)
            {
                recordStoreCoverRecipe.layers[0].assetId = ids[index];
                MarkRecordStoreCoverDirty();
            }
            else
                recordStoreCoverPaletteDragAsset = ids[index];
            current.Use();
        }
        GUI.EndScrollView();
    }

    private void DrawRecordStoreCoverTextPalette(Rect side)
    {
        var label = new GUIStyle(smallStyle) { fontSize = 12 };
        label.normal.textColor = beatLavender;
        GUI.Label(new Rect(side.x + 24f, side.y + 92f, 180f, 24f),
            SettingsText("专辑名称", "ALBUM TITLE"), label);
        var field = new Rect(side.x + 24f, side.y + 122f,
            side.width - 48f, 48f);
        GUI.color = new Color(.12f, .075f, .15f, 1f);
        GUI.DrawTexture(field, whiteTexture);
        GUI.color = new Color(.62f, .35f, .72f);
        DrawLivehousePixelFrame(field, 2f);
        GUI.color = Color.white;
        var input = new GUIStyle(bodyStyle)
        {
            fontSize = 18,
            alignment = TextAnchor.MiddleLeft,
            padding = new RectOffset(12, 12, 0, 0)
        };
        // Unity positions an empty TextField's caret from padding.top even
        // when the style uses MiddleLeft. Symmetric vertical padding keeps the
        // caret on the same centered baseline as typed text and placeholder.
        var inputLineHeight = Mathf.Max(input.lineHeight, input.fontSize + 2f);
        var centeredInputPadding = Mathf.Max(0, Mathf.RoundToInt(
            (field.height - inputLineHeight) * .5f));
        input.padding = new RectOffset(12, 12, centeredInputPadding,
            centeredInputPadding);
        input.normal.background = null;
        input.hover.background = null;
        input.active.background = null;
        input.focused.background = null;
        input.normal.textColor = Color.white;
        input.focused.textColor = Color.white;
        var previous = recordStoreAlbumTitle ?? "";
        recordStoreAlbumTitle = GUI.TextField(field, previous, 32, input);
        if (recordStoreAlbumTitle != previous)
        {
            SyncRecordStoreCoverTitleLayer();
            MarkRecordStoreCoverDirty();
        }
        if (string.IsNullOrEmpty(recordStoreAlbumTitle))
        {
            var placeholder = new GUIStyle(input);
            placeholder.normal.textColor = new Color(.66f, .55f, .72f);
            GUI.Label(field,
                SettingsText("输入专辑名称…", "ENTER ALBUM TITLE…"),
                placeholder);
        }

        GUI.Label(new Rect(side.x + 24f, side.y + 196f, 240f, 24f),
            SettingsText("预设字形", "TYPE PRESET"), label);
        var textLayer = RecordStoreCoverTitleLayer();
        for (var index = 0; index < RecordStoreCoverFontIds.Length; index++)
        {
            var rect = new Rect(side.x + 24f + index % 3 * 174f,
                side.y + 230f + index / 3 * 54f, 162f, 42f);
            var active = textLayer != null &&
                textLayer.fontPreset == RecordStoreCoverFontIds[index];
            GUI.color = active ? beatRose : new Color(.055f, .035f, .075f);
            GUI.DrawTexture(rect, whiteTexture);
            GUI.color = Color.white;
            var style = new GUIStyle(phoneNavStyle)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleCenter,
                fontStyle = index == 0 || index == 2
                    ? FontStyle.Bold : index == 1
                        ? FontStyle.Italic : FontStyle.Normal
            };
            style.normal.textColor = active
                ? new Color(.04f, .01f, .04f) : beatLavender;
            if (!UiButton(rect, SettingsText(
                    RecordStoreCoverFontNamesZh[index],
                    RecordStoreCoverFontIds[index].ToUpperInvariant()),
                    style)) continue;
            if (textLayer != null)
                textLayer.fontPreset = RecordStoreCoverFontIds[index];
            recordStoreCoverSelectedLayer =
                recordStoreCoverRecipe.layers.IndexOf(textLayer);
            MarkRecordStoreCoverDirty();
        }
    }

    private void DrawRecordStoreCoverLayerControls(Rect side)
    {
        var y = side.yMax - 98f;
        GUI.color = new Color(.29f, .22f, .37f);
        GUI.DrawTexture(new Rect(side.x + 20f, y - 12f,
            side.width - 40f, 1f), whiteTexture);
        GUI.color = Color.white;
        var selected = RecordStoreCoverSelectedLayer();
        var controls = new[]
        {
            SettingsText("缩小", "SMALLER"),
            SettingsText("放大", "LARGER"),
            SettingsText("翻转", "FLIP"),
            SettingsText("删除", "DELETE")
        };
        var controlStyle = new GUIStyle(buttonStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            // The shared button style reserves 12 px above and below its
            // label. These compact 46 px controls need the full height for
            // the font line, otherwise the lower glyph pixels are clipped.
            padding = new RectOffset(12, 12, 0, 0),
            margin = new RectOffset(0, 0, 0, 0)
        };
        for (var index = 0; index < controls.Length; index++)
        {
            var rect = new Rect(side.x + 20f + index * 138f,
                y + 12f, 126f, 46f);
            var allowed = selected != null &&
                (index != 3 || selected.category != "text");
            var enabled = GUI.enabled;
            GUI.enabled = enabled && allowed;
            if (UiButton(rect, controls[index], controlStyle))
                ApplyRecordStoreCoverLayerCommand(index);
            GUI.enabled = enabled;
        }
    }

    private void ApplyRecordStoreCoverLayerCommand(int command)
    {
        var layer = RecordStoreCoverSelectedLayer();
        if (layer == null) return;
        if (command == 0)
        {
            layer.width = Mathf.Max(.08f, layer.width * .88f);
            layer.height = Mathf.Max(.08f, layer.height * .88f);
        }
        else if (command == 1)
        {
            layer.width = Mathf.Min(1.25f, layer.width * 1.14f);
            layer.height = Mathf.Min(1.25f, layer.height * 1.14f);
        }
        else if (command == 2)
            layer.flip = !layer.flip;
        else if (command == 3 && layer.category != "text")
        {
            recordStoreCoverRecipe.layers.RemoveAt(
                recordStoreCoverSelectedLayer);
            recordStoreCoverSelectedLayer = -1;
        }
        MarkRecordStoreCoverDirty();
    }

    private void HandleRecordStoreCoverCanvasInput(Rect canvas)
    {
        var current = Event.current;
        if (current == null || !string.IsNullOrEmpty(
                recordStoreCoverPaletteDragAsset)) return;
        if (current.type == EventType.MouseDown && current.button == 0 &&
            canvas.Contains(current.mousePosition))
        {
            recordStoreCoverSelectedLayer = -1;
            for (var index = recordStoreCoverRecipe.layers.Count - 1;
                 index >= 1; index--)
            {
                var rect = RecordStoreCoverLayerRect(canvas,
                    recordStoreCoverRecipe.layers[index]);
                if (!rect.Contains(current.mousePosition)) continue;
                recordStoreCoverSelectedLayer = index;
                recordStoreCoverLayerDragging = true;
                recordStoreCoverLayerDragOffset =
                    current.mousePosition - rect.position;
                break;
            }
            current.Use();
        }
        else if (current.type == EventType.MouseDrag &&
                 current.button == 0 && recordStoreCoverLayerDragging)
        {
            var layer = RecordStoreCoverSelectedLayer();
            if (layer != null)
            {
                var local = current.mousePosition - canvas.position -
                            recordStoreCoverLayerDragOffset;
                layer.x = Mathf.Clamp(local.x / canvas.width,
                    -layer.width * .35f, 1f - layer.width * .65f);
                layer.y = Mathf.Clamp(local.y / canvas.height,
                    -layer.height * .35f, 1f - layer.height * .65f);
                MarkRecordStoreCoverDirty();
            }
            current.Use();
        }
        else if (current.type == EventType.MouseUp && current.button == 0 &&
                 recordStoreCoverLayerDragging)
        {
            recordStoreCoverLayerDragging = false;
            current.Use();
        }
    }

    private void FinishRecordStoreCoverPaletteDrag(Rect canvas)
    {
        if (string.IsNullOrEmpty(recordStoreCoverPaletteDragAsset)) return;
        var current = Event.current;
        var texture = RecordStoreCoverAssetTexture(
            recordStoreCoverPaletteDragAsset);
        if (texture != null)
        {
            GUI.color = new Color(1f, 1f, 1f, .78f);
            GUI.DrawTexture(new Rect(current.mousePosition.x - 34f,
                current.mousePosition.y - 34f, 68f, 68f), texture,
                ScaleMode.ScaleToFit, true);
            GUI.color = Color.white;
        }
        if (current.type != EventType.MouseUp || current.button != 0) return;
        if (canvas.Contains(current.mousePosition))
        {
            var width = .30f;
            var height = .30f;
            if (texture != null && texture.width > 0 && texture.height > 0)
            {
                var aspect = texture.width / (float)texture.height;
                if (aspect > 1f) height /= aspect;
                else width *= aspect;
            }
            var catalogAsset = recordStoreCoverCatalog?.assets?.Find(
                asset => asset != null &&
                         asset.id == recordStoreCoverPaletteDragAsset);
            var layer = new AlbumCoverLayer
            {
                assetId = recordStoreCoverPaletteDragAsset,
                category = catalogAsset == null
                    ? "symbol" : catalogAsset.category,
                x = Mathf.Clamp01((current.mousePosition.x - canvas.x) /
                                  canvas.width - width * .5f),
                y = Mathf.Clamp01((current.mousePosition.y - canvas.y) /
                                  canvas.height - height * .5f),
                width = width,
                height = height,
                opacity = 1f,
                tint = "#FFFFFF"
            };
            recordStoreCoverRecipe.layers.Add(layer);
            recordStoreCoverSelectedLayer =
                recordStoreCoverRecipe.layers.Count - 1;
            MarkRecordStoreCoverDirty();
        }
        recordStoreCoverPaletteDragAsset = "";
        current.Use();
    }

    private void DrawRecordStoreCoverCanvasSelection(Rect canvas)
    {
        var layer = RecordStoreCoverSelectedLayer();
        if (layer == null) return;
        var rect = RecordStoreCoverLayerRect(canvas, layer);
        GUI.color = beatRose;
        GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width, 2f),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.yMax - 2f, rect.width, 2f),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.x, rect.y, 2f, rect.height),
            whiteTexture);
        GUI.DrawTexture(new Rect(rect.xMax - 2f, rect.y, 2f, rect.height),
            whiteTexture);
        GUI.color = Color.white;
    }

    private static Rect RecordStoreCoverLayerRect(Rect canvas,
        AlbumCoverLayer layer)
    {
        return new Rect(canvas.x + layer.x * canvas.width,
            canvas.y + layer.y * canvas.height,
            layer.width * canvas.width, layer.height * canvas.height);
    }

    private AlbumCoverLayer RecordStoreCoverSelectedLayer()
    {
        if (recordStoreCoverRecipe == null ||
            recordStoreCoverRecipe.layers == null ||
            recordStoreCoverSelectedLayer < 1 ||
            recordStoreCoverSelectedLayer >=
            recordStoreCoverRecipe.layers.Count) return null;
        return recordStoreCoverRecipe.layers[recordStoreCoverSelectedLayer];
    }

    private AlbumCoverLayer RecordStoreCoverTitleLayer()
    {
        if (recordStoreCoverRecipe == null ||
            recordStoreCoverRecipe.layers == null) return null;
        for (var index = 0; index < recordStoreCoverRecipe.layers.Count;
             index++)
            if (recordStoreCoverRecipe.layers[index] != null &&
                recordStoreCoverRecipe.layers[index].category == "text")
                return recordStoreCoverRecipe.layers[index];
        return null;
    }

    private void SyncRecordStoreCoverTitleLayer()
    {
        var layer = RecordStoreCoverTitleLayer();
        if (layer == null) return;
        var value = string.IsNullOrWhiteSpace(recordStoreAlbumTitle)
            ? "UNTITLED" : recordStoreAlbumTitle.Trim();
        layer.text = value;
        recordStoreCoverRecipe.title = value;
        recordStoreCoverRecipe.printedTitle = value;
        MarkRecordStoreCoverDirty();
    }

    private Texture2D RecordStoreCoverPreview()
    {
        if (recordStoreCoverRecipe == null) return null;
        if (!recordStoreCoverPreviewDirty &&
            recordStoreCoverPreviewTexture != null)
            return recordStoreCoverPreviewTexture;
        if (Event.current != null &&
            Event.current.type != EventType.Repaint)
            return recordStoreCoverPreviewTexture;
        try
        {
            if (recordStoreCoverRenderer == null)
            {
                recordStoreCoverCatalog = AlbumCoverService.LoadCatalog();
                recordStoreCoverRenderer =
                    new AlbumCoverRenderer(recordStoreCoverCatalog);
            }
            if (recordStoreCoverPreviewTexture != null)
                AlbumCoverRenderer.Destroy(recordStoreCoverPreviewTexture);
            recordStoreCoverPreviewTexture =
                recordStoreCoverRenderer.RenderAlbumCover(
                    recordStoreCoverRecipe);
            recordStoreCoverPreviewDirty = false;
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Record-store cover preview failed: " +
                             exception.Message);
        }
        return recordStoreCoverPreviewTexture;
    }

    private Texture2D RecordStoreCoverAssetTexture(string id)
    {
        try
        {
            if (recordStoreCoverRenderer == null)
            {
                recordStoreCoverCatalog = AlbumCoverService.LoadCatalog();
                recordStoreCoverRenderer =
                    new AlbumCoverRenderer(recordStoreCoverCatalog);
            }
            return recordStoreCoverRenderer.AssetTexture(id);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Record-store cover asset failed: " +
                             exception.Message);
            return null;
        }
    }

    private void MarkRecordStoreCoverDirty()
    {
        recordStoreCoverPreviewDirty = true;
    }

    private static AlbumCoverData CloneRecordStoreCoverRecipe(
        AlbumCoverData source)
    {
        return source == null ? null : JsonUtility.FromJson<AlbumCoverData>(
            JsonUtility.ToJson(source));
    }

    private Texture2D PersistRecordStoreAlbumCover(AlbumCoverData cover)
    {
        if (cover == null) return null;
        try
        {
            // Return the exact freshly-rendered artwork as well as persisting
            // it, so the pressing reveal cannot fall back to a stale editor
            // preview when MAKE ALBUM was clicked between repaint events.
            return CoverService().Get(cover, MusicLibraryDirectory(),
                !suppressCareerSaveForTitleReload, true);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Record-store album cover could not be saved: " +
                             exception.Message);
            return null;
        }
    }

    private void DisposeRecordStoreCoverEditor()
    {
        if (recordStoreCoverPreviewTexture != null)
            AlbumCoverRenderer.Destroy(recordStoreCoverPreviewTexture);
        recordStoreCoverPreviewTexture = null;
        recordStoreCoverRenderer?.Dispose();
        recordStoreCoverRenderer = null;
        recordStoreCoverCatalog = null;
        recordStoreCoverRecipe = null;
        recordStoreCoverPaletteDragAsset = "";
        recordStoreCoverAssetScroll = Vector2.zero;
        recordStoreCoverLayerDragging = false;
        recordStoreCoverSelectedLayer = -1;
        recordStoreCoverPreviewDirty = false;
    }
}
