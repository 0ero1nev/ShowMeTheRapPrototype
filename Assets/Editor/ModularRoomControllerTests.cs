using NUnit.Framework;
using UnityEngine;

public sealed class ModularRoomControllerTests
{
    private GameObject root;
    private ModularRoomController controller;

    [SetUp]
    public void SetUp()
    {
        root = new GameObject("ModularRoomTest");
        controller = root.AddComponent<ModularRoomController>();
        controller.Initialize();
    }

    [TearDown]
    public void TearDown()
    {
        if (root != null) Object.DestroyImmediate(root);
    }

    [Test]
    public void BuildsRequiredFixedRoomHierarchy()
    {
        Assert.NotNull(root.transform.Find("Room/BackgroundLayer"));
        Assert.NotNull(root.transform.Find("Room/FurnitureLayer"));
        Assert.NotNull(root.transform.Find(
            "Room/FloorSlots/MicrophoneStandSlot"));
        Assert.NotNull(root.transform.Find(
            "Room/DeskSlots/ComputerSlot"));
        Assert.NotNull(root.transform.Find("Room/DeskSlots/MidiSlot"));
        Assert.NotNull(root.transform.Find(
            "Room/DeskSlots/SpeakerLeftSlot"));
        Assert.NotNull(root.transform.Find(
            "Room/DeskSlots/SpeakerRightSlot"));
        Assert.NotNull(root.transform.Find(
            "Room/DecorationLayer/LampRoot/LampSprite"));
        Assert.NotNull(root.transform.Find("Room/AnimalLayer/CatRoot/Shadow"));
        Assert.NotNull(root.transform.Find(
            "Room/AnimalLayer/CatRoot/CatSprite"));
        Assert.NotNull(root.transform.Find(
            "Room/AnimationLayer/MonitorAnimation/ScreenOverlay"));
        Assert.NotNull(root.transform.Find(
            "Room/AnimationLayer/LampAnimation/GlowOverlay"));
        Assert.NotNull(root.transform.Find(
            "Room/InteractionLayer/MicrophoneHotspot"));
        Assert.NotNull(root.transform.Find("Room/UILayer"));
    }

    [Test]
    public void InitializeRepairsFurnitureCachesAfterHotReload()
    {
        var flags = System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic;
        var slots = (System.Collections.IDictionary)typeof(
            ModularRoomController).GetField("slots", flags).GetValue(
                controller);
        var decorations = (System.Collections.IDictionary)typeof(
            ModularRoomController).GetField("decorations", flags).GetValue(
                controller);
        slots.Clear();
        decorations.Clear();

        Assert.IsFalse(controller.RuntimeDataReady);
        controller.Initialize();

        Assert.IsTrue(controller.RuntimeDataReady);
        Assert.NotNull(controller.GetSlot("ComputerSlot"));
        Assert.NotNull(controller.GetSlot(
            ModularRoomController.MidiPlacementKey));
        Assert.NotNull(controller.GetDecorationTexture(
            ModularRoomController.ChairPlacementKey));
    }

    [Test]
    public void InternetWideRoomUsesIndependentEditableLayout()
    {
        Assert.NotNull(controller.StaticBackground);
        Assert.NotNull(controller.InternetStaticBackground);
        Assert.AreNotSame(controller.StaticBackground,
            controller.InternetStaticBackground);

        controller.UseInternetPlacementLayout = true;
        var keys = new[]
        {
            ModularRoomController.InternetCouchPlacementKey,
            ModularRoomController.InternetEquipmentRackPlacementKey,
            ModularRoomController.InternetRugPlacementKey,
            ModularRoomController.InternetRoadCasesPlacementKey,
            ModularRoomController.InternetMicrophonePlacementKey,
            ModularRoomController.InternetComputerPlacementKey,
            ModularRoomController.InternetMidiPlacementKey,
            ModularRoomController.InternetSpeakerLeftPlacementKey,
            ModularRoomController.InternetSpeakerRightPlacementKey,
            ModularRoomController.InternetChairPlacementKey,
            ModularRoomController.InternetCatPlacementKey,
            ModularRoomController.InternetCollectionShelfPlacementKey
        };
        for (var i = 0; i < keys.Length; i++)
        {
            RoomPlacementEditItem item;
            Assert.IsTrue(controller.TryGetPlacementEditItem(keys[i],
                out item), keys[i]);
            Assert.NotNull(controller.GetDecorationTexture(keys[i]),
                keys[i]);
            Assert.IsFalse(controller.IsPlacementLocked(keys[i]), keys[i]);
        }

        RoomPlacementEditItem internetMicrophone;
        Assert.IsTrue(controller.TryGetPlacementEditItem(
            ModularRoomController.InternetMicrophonePlacementKey,
            out internetMicrophone));
        Assert.AreEqual("mic_condenser_pro_02",
            internetMicrophone.assetId);

        RoomPlacementEditItem shelf;
        Assert.IsTrue(controller.TryGetPlacementEditItem(
            ModularRoomController.InternetReleaseShelfPlacementKey,
            out shelf));
        Assert.IsTrue(shelf.supportsSizeEditing);
        Assert.AreEqual(620f, shelf.visualRect.width, .001f);
        Assert.AreEqual(180f, shelf.visualRect.height, .001f);
        Assert.IsFalse(controller.IsPlacementLocked(shelf.key));
        var resizedShelf = new Vector2(700f, 195f);
        Assert.IsTrue(controller.ApplyPlacementEditWithSize(shelf.key,
            shelf.position + new Vector2(20f, 10f), shelf.scale,
            resizedShelf, shelf.sortingOrder, false));
        RoomPlacementEditItem editedShelf;
        Assert.IsTrue(controller.TryGetPlacementEditItem(shelf.key,
            out editedShelf));
        Assert.AreEqual(resizedShelf, editedShelf.visualRect.size);

        RoomPlacementEditItem sfxDisplay;
        Assert.IsTrue(controller.TryGetPlacementEditItem(
            ModularRoomController.InternetSfxShelfDisplayPlacementKey,
            out sfxDisplay));
        var movedSfxDisplay = sfxDisplay.position +
                              new Vector2(42f, 18f);
        Assert.IsTrue(controller.ApplyPlacementEdit(sfxDisplay.key,
            movedSfxDisplay, 1.1f, sfxDisplay.sortingOrder, false));
        RoomPlacementEditItem editedSfxDisplay;
        Assert.IsTrue(controller.TryGetPlacementEditItem(sfxDisplay.key,
            out editedSfxDisplay));
        Assert.AreEqual(movedSfxDisplay, editedSfxDisplay.position);
        Assert.AreEqual(1.1f, editedSfxDisplay.scale, .001f);

        RoomPlacementEditItem internetSampler;
        Assert.IsTrue(controller.TryGetPlacementEditItem(
            ModularRoomController.SfxSamplerDevicePlacementKey,
            out internetSampler));
        var internetSamplerMoved = internetSampler.position +
                                   new Vector2(31f, -14f);
        Assert.IsTrue(controller.ApplyPlacementEdit(internetSampler.key,
            internetSamplerMoved, 1.2f,
            internetSampler.sortingOrder + 2, false));

        RoomPlacementEditItem couch;
        Assert.IsTrue(controller.TryGetPlacementEditItem(
            ModularRoomController.InternetCouchPlacementKey, out couch));
        Assert.AreEqual("studio_couch_worn_angled_02", couch.assetId);
        var moved = couch.position + new Vector2(24f, -11f);
        Assert.IsTrue(controller.ApplyPlacementEdit(couch.key, moved,
            couch.scale + .02f, couch.sortingOrder + 1, false));

        controller.UseInternetPlacementLayout = false;
        RoomPlacementEditItem absentFromHome;
        Assert.IsFalse(controller.TryGetPlacementEditItem(couch.key,
            out absentFromHome));
        Assert.IsFalse(controller.TryGetPlacementEditItem(
            ModularRoomController.InternetSfxShelfDisplayPlacementKey,
            out absentFromHome));
        Assert.NotNull(controller.GetDecorationTexture(
            ModularRoomController.ChairPlacementKey));
        RoomPlacementEditItem homeSampler;
        Assert.IsTrue(controller.TryGetPlacementEditItem(
            ModularRoomController.SfxSamplerDevicePlacementKey,
            out homeSampler));
        Assert.AreNotEqual(internetSamplerMoved, homeSampler.position);

        controller.UseInternetPlacementLayout = true;
        RoomPlacementEditItem edited;
        Assert.IsTrue(controller.TryGetPlacementEditItem(couch.key,
            out edited));
        Assert.AreEqual(moved, edited.position);
        RoomPlacementEditItem editedSampler;
        Assert.IsTrue(controller.TryGetPlacementEditItem(
            ModularRoomController.SfxSamplerDevicePlacementKey,
            out editedSampler));
        Assert.AreEqual(internetSamplerMoved, editedSampler.position);
        Assert.AreEqual(1.2f, editedSampler.scale, .001f);
        Assert.IsTrue(controller.TryGetPlacementEditItem(
            ModularRoomController.InternetSfxShelfDisplayPlacementKey,
            out editedSfxDisplay));
        Assert.AreEqual(movedSfxDisplay, editedSfxDisplay.position);

        RoomPlacementEditItem upgradedComputer;
        Assert.IsTrue(controller.TryGetPlacementEditItem(
            ModularRoomController.InternetComputerPlacementKey,
            out upgradedComputer));
        Assert.AreEqual("computer_ultrawide_pro_01",
            upgradedComputer.assetId);

        RoomPlacementEditItem screenOverlay;
        Assert.IsTrue(controller.TryGetPlacementEditItem(
            ModularRoomController.InternetComputerScreenOverlayPlacementKey,
            out screenOverlay));
        Assert.AreEqual("internet_computer_screen_waveform_overlay",
            screenOverlay.assetId);
        Assert.IsTrue(screenOverlay.supportsSizeEditing);
        Assert.GreaterOrEqual(screenOverlay.visualRect.xMin,
            upgradedComputer.visualRect.xMin);
        Assert.LessOrEqual(screenOverlay.visualRect.xMax,
            upgradedComputer.visualRect.xMax);
        Assert.GreaterOrEqual(screenOverlay.visualRect.yMin,
            upgradedComputer.visualRect.yMin);
        Assert.LessOrEqual(screenOverlay.visualRect.yMax,
            upgradedComputer.visualRect.yMax);
        var movedScreen = screenOverlay.position + new Vector2(12f, -7f);
        var resizedScreen = new Vector2(210f, 86f);
        Assert.IsTrue(controller.ApplyPlacementEditWithSize(
            screenOverlay.key, movedScreen, 1f, resizedScreen,
            screenOverlay.sortingOrder, false));
        Assert.IsTrue(controller.TryGetPlacementEditItem(screenOverlay.key,
            out screenOverlay));
        Assert.AreEqual(movedScreen, screenOverlay.position);
        Assert.AreEqual(resizedScreen, screenOverlay.visualRect.size);
    }

    [Test]
    public void InternetWideRoomMigratesSavedFrontFacingCouchPlacement()
    {
        controller.UseInternetPlacementLayout = true;
        var savedPosition = new Vector2(318f, 744f);
        controller.ApplyPlacementEditState(new RoomPlacementEditState
        {
            items = new[]
            {
                new RoomPlacementEditEntry
                {
                    key = ModularRoomController.InternetCouchPlacementKey,
                    assetId = "studio_couch_worn_01",
                    position = savedPosition,
                    scale = .27f,
                    sortingOrder = 48
                }
            }
        });

        RoomPlacementEditItem couch;
        Assert.IsTrue(controller.TryGetPlacementEditItem(
            ModularRoomController.InternetCouchPlacementKey, out couch));
        Assert.AreEqual("studio_couch_worn_angled_02", couch.assetId);
        Assert.AreEqual(savedPosition, couch.position);
        Assert.AreEqual(.27f, couch.scale, .001f);
        Assert.AreEqual(48, couch.sortingOrder);
    }

    [Test]
    public void InternetWideRoomMigratesSavedOldMicrophonePlacement()
    {
        controller.UseInternetPlacementLayout = true;
        var savedPosition = new Vector2(390f, 715f);
        controller.ApplyPlacementEditState(new RoomPlacementEditState
        {
            items = new[]
            {
                new RoomPlacementEditEntry
                {
                    key = ModularRoomController.InternetMicrophonePlacementKey,
                    assetId = "mic_condenser_01",
                    position = savedPosition,
                    scale = .30f,
                    sortingOrder = 43
                }
            }
        });

        RoomPlacementEditItem microphone;
        Assert.IsTrue(controller.TryGetPlacementEditItem(
            ModularRoomController.InternetMicrophonePlacementKey,
            out microphone));
        Assert.AreEqual("mic_condenser_pro_02", microphone.assetId);
        Assert.AreEqual(savedPosition, microphone.position);
        Assert.AreEqual(.276f, microphone.scale, .001f);
        Assert.AreEqual(43, microphone.sortingOrder);
    }

    [Test]
    public void EquippingKeepsSlotTransformFixed()
    {
        var slot = controller.GetSlot("MicrophoneSlot");
        var position = slot.transform.localPosition;
        var rotation = slot.transform.localRotation;
        var scale = slot.transform.localScale;

        Assert.IsTrue(controller.EquipToSlot("MicrophoneSlot",
            "mic_condenser_01"));
        Assert.AreEqual(position, slot.transform.localPosition);
        Assert.AreEqual(rotation, slot.transform.localRotation);
        Assert.AreEqual(scale, slot.transform.localScale);
    }

    [Test]
    public void RejectsEquipmentForWrongSlotType()
    {
        Assert.IsFalse(controller.EquipToSlot("ComputerSlot",
            "mic_condenser_01"));
        Assert.AreEqual("computer_old_01",
            controller.GetSlot("ComputerSlot").CurrentEquipmentId);
    }

    [Test]
    public void CapturesAllPhaseOneEquipmentIds()
    {
        var state = controller.CaptureState();
        Assert.AreEqual("mic_condenser_01", state.microphoneId);
        Assert.AreEqual("computer_old_01", state.computerId);
        Assert.AreEqual("midi_small_01", state.midiId);
        Assert.AreEqual("speaker_monitor_01", state.speakerLeftId);
        Assert.AreEqual("speaker_monitor_01", state.speakerRightId);
    }

    [Test]
    public void EquipmentContactPointsLandOnTheirFinalAuthoredAnchors()
    {
        var slots = controller.GetPlacementSlots();
        for (var i = 0; i < slots.Length; i++)
        {
            Assert.That(Vector2.Distance(slots[i].AnchorPoint,
                slots[i].SpriteContactPoint), Is.LessThan(.001f),
                slots[i].name);
        }
        Assert.That(Vector2.Distance(controller.CatAnchorPoint,
            controller.CatContactPoint), Is.LessThan(.001f));
    }

    [Test]
    public void UsesAuthoredVisualRatiosAndSeparatedComposition()
    {
        var laptop = controller.GetSlot("ComputerSlot").SourcePixelRect;
        var left = controller.GetSlot("SpeakerLeftSlot").SourcePixelRect;
        var right = controller.GetSlot("SpeakerRightSlot").SourcePixelRect;
        var midi = controller.GetSlot("MidiSlot").SourcePixelRect;
        var cat = controller.CatSpriteSourcePixelRect;

        Assert.That(left.width / laptop.width, Is.InRange(.45f, .55f));
        Assert.That(right.width / laptop.width, Is.InRange(.45f, .55f));
        Assert.That(midi.width / laptop.width, Is.InRange(.75f, 1f));
        Assert.That(cat.width / laptop.width, Is.InRange(.65f, .8f));
        Assert.That(cat.xMin - midi.xMax, Is.GreaterThan(80f));
        Assert.That(left.center.x, Is.LessThan(laptop.center.x));
        Assert.That(right.center.x, Is.GreaterThan(laptop.center.x));
    }

    [Test]
    public void FinalCompositionDoesNotUseLegacySafeRects()
    {
        var deskSlots = new[]
        {
            controller.GetSlot("SpeakerLeftSlot"),
            controller.GetSlot("ComputerSlot"),
            controller.GetSlot("SpeakerRightSlot"),
            controller.GetSlot("MidiSlot")
        };
        for (var i = 0; i < deskSlots.Length; i++)
        {
            var safe = deskSlots[i].VisualSafeRect;
            Assert.That(safe.width, Is.EqualTo(0f), deskSlots[i].name);
            Assert.That(safe.height, Is.EqualTo(0f), deskSlots[i].name);
        }

        var catSafe = controller.CatVisualSafeRect;
        Assert.That(catSafe.width, Is.EqualTo(0f));
        Assert.That(catSafe.height, Is.EqualTo(0f));

        var microphone = controller.GetSlot("MicrophoneSlot");
        Assert.AreEqual(RoomPlacementSurface.Floor,
            microphone.PlacementSurface);
        Assert.That(microphone.VisualSafeRect.width, Is.EqualTo(0f));
        Assert.That(microphone.VisualSafeRect.height, Is.EqualTo(0f));
    }

    [Test]
    public void VisualAnchorsAreAuthoredInsideSpritesNotTakenFromPngBottom()
    {
        var ids = new[]
        {
            "mic_condenser_01", "computer_old_01", "midi_small_01",
            "speaker_monitor_01"
        };
        for (var i = 0; i < ids.Length; i++)
        {
            var definition = Resources.Load<EquipmentDefinition>(
                "Room/Definitions/" + ids[i]);
            Assert.NotNull(definition);
            Assert.That(definition.roomPlacement.contactPointPixels.y,
                Is.LessThan(definition.roomPlacement
                    .authoredDisplaySizePixels.y), ids[i]);
        }
    }

    [Test]
    public void EveryPhaseOneObjectHasShortContactShadow()
    {
        var slots = controller.GetPlacementSlots();
        for (var i = 0; i < slots.Length; i++)
        {
            var shadow = slots[i].ShadowPixelRect;
            Assert.That(shadow.height, Is.GreaterThan(0f));
            Assert.That(shadow.height, Is.LessThan(12f));
            Assert.That(Mathf.Abs(shadow.center.y -
                slots[i].AnchorPoint.y), Is.LessThan(8f));
            Assert.IsFalse(slots[i].InvalidPerspective);
        }
        Assert.That(controller.CatShadowSourcePixelRect.height,
            Is.LessThan(14f));
    }

    [Test]
    public void VariantOffsetKeepsEffectiveAnchorAndContactCoincident()
    {
        var slot = RoomSlotPlacement.Create(new Vector2(400f, 600f), 1f,
            5, new Vector2(100f, 100f), Vector2.zero);
        var asset = RoomPlacementProfile.Create(new Vector2(200f, 100f),
            new Vector2(100f, 100f), .8f, new Vector2(80f, 8f),
            Vector2.zero, .2f);
        asset.localOffsetPixels = new Vector2(3f, -2f);
        var resolved = RoomPlacementResolver.Resolve(slot, asset);
        Assert.That(Vector2.Distance(resolved.slotAnchor,
            resolved.spriteContactPoint), Is.LessThan(.001f));
    }

    [Test]
    public void RuntimePlacementEditCanMoveAndResetCat()
    {
        var original = controller.CatResolvedPlacement;
        var editedPosition = original.slotAnchor + new Vector2(7f, -3f);

        Assert.IsFalse(controller.IsPlacementLocked(
            ModularRoomController.CatPlacementKey));
        Assert.IsTrue(controller.ApplyPlacementEdit(
            ModularRoomController.CatPlacementKey,
            editedPosition, 1.12f, 31, true));
        var edited = controller.CatResolvedPlacement;
        Assert.AreEqual(editedPosition, edited.slotAnchor);
        Assert.That(edited.scale, Is.EqualTo(1.12f).Within(.001f));
        Assert.AreEqual(31, edited.sortingOrder);
        Assert.IsTrue(controller.CatEditHidden);

        Assert.IsTrue(controller.ResetPlacementEdit(
            ModularRoomController.CatPlacementKey));
        var reset = controller.CatResolvedPlacement;
        Assert.AreEqual(original.slotAnchor, reset.slotAnchor);
        Assert.That(reset.scale,
            Is.EqualTo(original.scale).Within(.001f));
        Assert.AreEqual(original.sortingOrder, reset.sortingOrder);
        Assert.IsFalse(controller.CatEditHidden);
    }

    [Test]
    public void WorkstationPlacementsAreLockedAtCurrentConfiguration()
    {
        var workstationKeys = new[]
        {
            "MicrophoneSlot", "ComputerSlot",
            "SpeakerLeftSlot", "SpeakerRightSlot"
        };

        for (var i = 0; i < workstationKeys.Length; i++)
        {
            RoomPlacementEditItem before;
            Assert.IsTrue(controller.TryGetPlacementEditItem(
                workstationKeys[i], out before));
            Assert.IsTrue(controller.IsPlacementLocked(workstationKeys[i]));

            var editedPosition = before.position + new Vector2(25f, 25f);
            var editedScale = before.scale + .5f;
            var editedOrder = before.sortingOrder + 10;
            Assert.IsFalse(controller.ApplyPlacementEdit(workstationKeys[i],
                editedPosition, editedScale, editedOrder, true));

            RoomPlacementEditItem edited;
            Assert.IsTrue(controller.TryGetPlacementEditItem(
                workstationKeys[i], out edited));
            Assert.AreEqual(before.position, edited.position,
                workstationKeys[i]);
            Assert.That(edited.scale, Is.EqualTo(before.scale).Within(.001f),
                workstationKeys[i]);
            Assert.AreEqual(before.sortingOrder, edited.sortingOrder,
                workstationKeys[i]);
            Assert.IsFalse(edited.hidden, workstationKeys[i]);

            Assert.IsFalse(controller.ResetPlacementEdit(workstationKeys[i]));
            RoomPlacementEditItem reset;
            Assert.IsTrue(controller.TryGetPlacementEditItem(
                workstationKeys[i], out reset));
            Assert.AreEqual(before.position, reset.position,
                workstationKeys[i]);
            Assert.That(reset.scale,
                Is.EqualTo(before.scale).Within(.001f), workstationKeys[i]);
            Assert.AreEqual(before.sortingOrder, reset.sortingOrder,
                workstationKeys[i]);
            Assert.IsFalse(reset.hidden, workstationKeys[i]);
        }

        Assert.IsFalse(controller.IsPlacementLocked(
            ModularRoomController.CatPlacementKey));
        Assert.IsTrue(controller.IsPlacementLocked(
            ModularRoomController.CollectionShelfPlacementKey));
    }

    [Test]
    public void MidiKeyboardAndChairCanBeMoved()
    {
        var movableKeys = new[]
        {
            ModularRoomController.MidiPlacementKey,
            ModularRoomController.ChairPlacementKey
        };

        for (var i = 0; i < movableKeys.Length; i++)
        {
            RoomPlacementEditItem before;
            Assert.IsTrue(controller.TryGetPlacementEditItem(
                movableKeys[i], out before), movableKeys[i]);
            Assert.IsFalse(controller.IsPlacementLocked(movableKeys[i]),
                movableKeys[i]);

            var moved = before.position + new Vector2(18f, -12f);
            Assert.IsTrue(controller.ApplyPlacementEdit(movableKeys[i],
                moved, before.scale, before.sortingOrder, false),
                movableKeys[i]);

            RoomPlacementEditItem edited;
            Assert.IsTrue(controller.TryGetPlacementEditItem(
                movableKeys[i], out edited));
            Assert.AreEqual(moved, edited.position, movableKeys[i]);
        }
    }

    [Test]
    public void CollectionShelfUsesFinalAuthoredPosition()
    {
        var shelf = controller.GetSlot(
            ModularRoomController.CollectionShelfPlacementKey);
        Assert.NotNull(shelf);
        Assert.That(shelf.AnchorPoint.x, Is.EqualTo(1700f).Within(.001f));
        Assert.That(shelf.AnchorPoint.y, Is.EqualTo(954f).Within(.001f));
        Assert.That(shelf.SourcePixelRect.width,
            Is.EqualTo(500f).Within(1f));
        Assert.IsTrue(controller.IsPlacementLocked(
            ModularRoomController.CollectionShelfPlacementKey));
    }

    [Test]
    public void ReleaseShelfDisplayCanBePositionedWithoutUnlockingRoomGear()
    {
        RoomPlacementEditItem before;
        Assert.IsTrue(controller.TryGetPlacementEditItem(
            ModularRoomController.ReleaseShelfDisplayPlacementKey,
            out before));
        Assert.IsFalse(controller.IsPlacementLocked(
            ModularRoomController.ReleaseShelfDisplayPlacementKey));

        var moved = before.position + new Vector2(-40f, 25f);
        Assert.IsTrue(controller.ApplyPlacementEdit(
            ModularRoomController.ReleaseShelfDisplayPlacementKey,
            moved, 1.12f, before.sortingOrder, false));

        RoomPlacementEditItem edited;
        Assert.IsTrue(controller.TryGetPlacementEditItem(
            ModularRoomController.ReleaseShelfDisplayPlacementKey,
            out edited));
        Assert.AreEqual(moved, edited.position);
        Assert.That(edited.scale, Is.EqualTo(1.12f).Within(.001f));
        Assert.IsTrue(controller.IsPlacementLocked("ComputerSlot"));
    }

    [Test]
    public void SfxShelfStartsReleaseWidthAndCanBePositionedIndependently()
    {
        RoomPlacementEditItem release;
        RoomPlacementEditItem sfx;
        Assert.IsTrue(controller.TryGetPlacementEditItem(
            ModularRoomController.ReleaseShelfDisplayPlacementKey,
            out release));
        Assert.IsTrue(controller.TryGetPlacementEditItem(
            ModularRoomController.SfxShelfDisplayPlacementKey, out sfx));
        Assert.IsFalse(controller.IsPlacementLocked(
            ModularRoomController.SfxShelfDisplayPlacementKey));
        Assert.That(sfx.visualRect.width,
            Is.EqualTo(release.visualRect.width).Within(.001f));
        Assert.That(sfx.visualRect.height,
            Is.EqualTo(release.visualRect.height).Within(.001f));

        var moved = sfx.position + new Vector2(-55f, 28f);
        Assert.IsTrue(controller.ApplyPlacementEdit(
            ModularRoomController.SfxShelfDisplayPlacementKey,
            moved, sfx.scale, sfx.sortingOrder, false));

        RoomPlacementEditItem edited;
        Assert.IsTrue(controller.TryGetPlacementEditItem(
            ModularRoomController.SfxShelfDisplayPlacementKey,
            out edited));
        Assert.AreEqual(moved, edited.position);
        Assert.That(edited.visualRect.width,
            Is.EqualTo(release.visualRect.width).Within(.001f));
    }

    [Test]
    public void VoiceChangerCanBePositionedAndResetInPlacementEditMode()
    {
        RoomPlacementEditItem before;
        Assert.IsTrue(controller.TryGetPlacementEditItem(
            ModularRoomController.VoiceChangerPlacementKey, out before));
        Assert.IsFalse(controller.IsPlacementLocked(
            ModularRoomController.VoiceChangerPlacementKey));
        Assert.AreEqual(new Vector2(1186f, 575f), before.position);
        Assert.That(before.scale, Is.EqualTo(1f).Within(.001f));

        var moved = before.position + new Vector2(34f, -18f);
        Assert.IsTrue(controller.ApplyPlacementEdit(
            ModularRoomController.VoiceChangerPlacementKey,
            moved, 1.16f, before.sortingOrder + 1, false));

        RoomPlacementEditItem edited;
        Assert.IsTrue(controller.TryGetPlacementEditItem(
            ModularRoomController.VoiceChangerPlacementKey, out edited));
        Assert.AreEqual(moved, edited.position);
        Assert.That(edited.scale, Is.EqualTo(1.16f).Within(.001f));

        Assert.IsTrue(controller.ResetPlacementEdit(
            ModularRoomController.VoiceChangerPlacementKey));
        RoomPlacementEditItem reset;
        Assert.IsTrue(controller.TryGetPlacementEditItem(
            ModularRoomController.VoiceChangerPlacementKey, out reset));
        Assert.AreEqual(before.position, reset.position);
        Assert.That(reset.scale, Is.EqualTo(before.scale).Within(.001f));
    }

    [Test]
    public void LockedPlacementCaptureKeepsItemsVisible()
    {
        var runtime = controller.CapturePlacementEditState(true);
        var saved = controller.CapturePlacementEditState(false);
        var runtimeCat = System.Array.Find(runtime.items,
            entry => entry.key == ModularRoomController.CatPlacementKey);
        var savedCat = System.Array.Find(saved.items,
            entry => entry.key == ModularRoomController.CatPlacementKey);
        Assert.IsFalse(runtimeCat.hidden);
        Assert.IsFalse(savedCat.hidden);
        Assert.AreEqual(runtimeCat.position, savedCat.position);
        Assert.AreEqual(runtimeCat.scale, savedCat.scale);
        Assert.AreEqual(runtimeCat.sortingOrder, savedCat.sortingOrder);
    }

    [Test]
    public void PlacementSnapshotCannotOverrideLockedConfiguration()
    {
        var before = controller.CapturePlacementEditState();
        var requested = System.Array.Find(before.items,
            entry => entry.key == "ComputerSlot");
        var original = controller.GetSlot("ComputerSlot");
        var originalPosition = original.AnchorPoint;
        var originalScale = original.ResolvedScale;
        var originalOrder = original.ResolvedSortingOrder;
        requested.position = new Vector2(930f, 604f);
        requested.scale = .72f;
        requested.sortingOrder = 12;
        requested.hidden = true;
        controller.ApplyPlacementEditState(before);
        var computer = controller.GetSlot("ComputerSlot");
        Assert.AreEqual(originalPosition, computer.AnchorPoint);
        Assert.That(computer.ResolvedScale,
            Is.EqualTo(originalScale).Within(.001f));
        Assert.AreEqual(originalOrder, computer.ResolvedSortingOrder);
        Assert.IsFalse(computer.EditHidden);
    }

    [Test]
    public void MonitorOverlayTracksRepositionedComputerScreen()
    {
        var computer = controller.GetSlot("ComputerSlot").SourcePixelRect;
        var screen = controller.MonitorScreenSourcePixelRect;
        Assert.That(screen.xMin, Is.GreaterThan(computer.xMin));
        Assert.That(screen.xMax, Is.LessThan(computer.xMax));
        Assert.That(screen.yMin, Is.GreaterThan(computer.yMin));
        Assert.That(screen.yMax, Is.LessThan(computer.yMax));
    }

    [Test]
    public void CatIdleUsesFourCompleteSpriteFramesAtTwoFps()
    {
        Assert.AreEqual(0, RoomAnimationController.EvaluateCatIdleFrame(0f));
        Assert.AreEqual(1, RoomAnimationController.EvaluateCatIdleFrame(.5f));
        Assert.AreEqual(2, RoomAnimationController.EvaluateCatIdleFrame(1f));
        Assert.AreEqual(3, RoomAnimationController.EvaluateCatIdleFrame(1.5f));
        Assert.AreEqual(0, RoomAnimationController.EvaluateCatIdleFrame(2f));
    }

    [Test]
    public void AuthoredEquipmentUsesSpritePrefabs()
    {
        var definition = Resources.Load<EquipmentDefinition>(
            "Room/Definitions/computer_old_01");
        Assert.NotNull(definition);
        Assert.NotNull(definition.sprite);
        Assert.NotNull(definition.prefab);
        Assert.NotNull(definition.prefab.transform.Find("ComputerBody"));
        Assert.NotNull(definition.prefab.transform.Find("ScreenOverlay"));
        Assert.NotNull(definition.prefab.transform.Find("Shadow"));
        Assert.NotNull(definition.prefab.GetComponent<Collider2D>());

        var ids = new[]
        {
            "mic_condenser_01", "midi_small_01", "speaker_monitor_01"
        };
        for (var i = 0; i < ids.Length; i++)
        {
            var item = Resources.Load<EquipmentDefinition>(
                "Room/Definitions/" + ids[i]);
            Assert.NotNull(item);
            Assert.NotNull(item.prefab.transform.Find("Shadow"), ids[i]);
        }
    }

    [Test]
    public void CatPrefabHasOneCompleteSpriteAndFixedShadow()
    {
        var cat = Resources.Load<GameObject>("Room/Prefabs/Cat");
        Assert.NotNull(cat);
        Assert.AreEqual(4, controller.CatIdleFrames.Length);
        for (var i = 0; i < controller.CatIdleFrames.Length; i++)
            Assert.NotNull(controller.CatIdleFrames[i]);
        Assert.NotNull(cat.transform.Find("Shadow"));
        Assert.NotNull(cat.transform.Find("CatSprite"));
        Assert.Null(cat.transform.Find("Body"));
        Assert.Null(cat.transform.Find("Tail"));
        var animator = cat.GetComponent<Animator>();
        Assert.NotNull(animator);
        Assert.NotNull(animator.runtimeAnimatorController);
    }
}
