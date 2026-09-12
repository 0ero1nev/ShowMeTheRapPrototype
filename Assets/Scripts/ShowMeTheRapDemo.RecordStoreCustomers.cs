using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const string RecordStoreCustomerAtlasResource =
        "UI/RecordStoreCustomers";
    private const int RecordStoreCustomerAtlasColumns = 12;
    private const int RecordStoreCustomerAtlasRows = 3;
    private const float RecordStoreCustomerMoveSpeed = 50f;
    private const float RecordStoreCustomerDrawHeight = 235f;
    private const float RecordStoreCustomerDrawWidth = 144f;
    private const int RecordStoreShowcaseCustomerCapacity = 3;

    private enum RecordStoreCustomerState
    {
        WalkingToShelf,
        Browsing,
        PickingUp,
        WalkingToCounter,
        Paying,
        WalkingToExit,
        Leaving
    }

    private sealed class RecordStoreCustomer
    {
        public int variant;
        public int albumIndex;
        public bool willBuy;
        public Vector2 position;
        public Vector2 shelfPoint;
        public RecordStoreCustomerState state;
        public float stateEndsAt;
        public float animationClock;
        public float opacity = 1f;
        public float moveSpeedScale = 1f;
        public bool showcaseOnly;
    }

    private sealed class RecordStoreSalePopup
    {
        public Vector2 position;
        public float startedAt;
    }

    private readonly List<RecordStoreCustomer> recordStoreCustomers =
        new List<RecordStoreCustomer>();
    private readonly List<RecordStoreSalePopup> recordStoreSalePopups =
        new List<RecordStoreSalePopup>();
    private Texture2D recordStoreCustomerAtlas;
    private float recordStoreNextCustomerSpawnAt;

    private void ResetRecordStoreCustomers()
    {
        recordStoreCustomers.Clear();
        recordStoreSalePopups.Clear();
        var now = Time.unscaledTime;
        recordStoreNextCustomerSpawnAt = now +
            (RecordStoreVideoShowcaseMode
                ? UnityEngine.Random.Range(.35f, .8f)
                : UnityEngine.Random.Range(.8f, 1.8f));
    }

    private void ClearRecordStoreCustomers()
    {
        recordStoreCustomers.Clear();
        recordStoreSalePopups.Clear();
        recordStoreNextCustomerSpawnAt = 0f;
    }

    private void UpdateRecordStoreCustomers()
    {
        if (!recordStoreOpen || settingsOpen ||
            recordStorePlacementEditMode ||
            RecordStoreSigningEventIsModalPage()) return;

        var now = Time.unscaledTime;
        var delta = Mathf.Min(.1f, Mathf.Max(0f, Time.unscaledDeltaTime));
        for (var index = recordStoreCustomers.Count - 1; index >= 0;
             index--)
        {
            var customer = recordStoreCustomers[index];
            customer.animationClock += delta;
            UpdateRecordStoreCustomer(customer, now, delta);
            if (customer.state == RecordStoreCustomerState.Leaving &&
                customer.opacity <= 0f)
                recordStoreCustomers.RemoveAt(index);
        }

        for (var index = recordStoreSalePopups.Count - 1; index >= 0;
             index--)
            if (now - recordStoreSalePopups[index].startedAt >= 1.45f)
                recordStoreSalePopups.RemoveAt(index);

        if (now < recordStoreNextCustomerSpawnAt) return;
        if (recordStoreCustomers.Count >= RecordStoreCustomerCapacity())
        {
            recordStoreNextCustomerSpawnAt = now + 1f;
            return;
        }
        if (RecordStoreVideoShowcaseMode &&
            RecordStoreCustomerIsEntering())
        {
            // Let the current arrival clear the doorway before another one
            // enters. This keeps the capture traffic staggered and prevents
            // several customers from tracing the same path together.
            recordStoreNextCustomerSpawnAt = now +
                UnityEngine.Random.Range(.45f, .9f);
            return;
        }

        if (TrySpawnRecordStoreCustomer(now))
            recordStoreNextCustomerSpawnAt = now +
                RecordStoreCustomerSpawnDelay();
        else
            recordStoreNextCustomerSpawnAt = now + 2f;
    }

    private void UpdateRecordStoreCustomer(RecordStoreCustomer customer,
        float now, float delta)
    {
        switch (customer.state)
        {
            case RecordStoreCustomerState.WalkingToShelf:
                if (MoveRecordStoreCustomer(customer, customer.shelfPoint,
                        delta))
                {
                    customer.state = RecordStoreCustomerState.Browsing;
                    customer.stateEndsAt = now +
                        UnityEngine.Random.Range(2.8f, 4.8f);
                }
                break;
            case RecordStoreCustomerState.Browsing:
                if (now >= customer.stateEndsAt)
                {
                    customer.animationClock = 0f;
                    if (customer.willBuy)
                    {
                        customer.state = RecordStoreCustomerState.PickingUp;
                        customer.stateEndsAt = now + 1.15f;
                    }
                    else
                    {
                        customer.state =
                            RecordStoreCustomerState.WalkingToExit;
                    }
                }
                break;
            case RecordStoreCustomerState.PickingUp:
                if (now >= customer.stateEndsAt)
                {
                    customer.state =
                        RecordStoreCustomerState.WalkingToCounter;
                    customer.animationClock = 0f;
                }
                break;
            case RecordStoreCustomerState.WalkingToCounter:
                if (MoveRecordStoreCustomer(customer,
                        RecordStoreCustomerWaypoint(3), delta))
                {
                    customer.state = RecordStoreCustomerState.Paying;
                    customer.animationClock = 0f;
                    customer.stateEndsAt = now + 1.15f;
                    CommitRecordStoreCustomerSale(customer, now);
                }
                break;
            case RecordStoreCustomerState.Paying:
                if (now >= customer.stateEndsAt)
                {
                    customer.state =
                        RecordStoreCustomerState.WalkingToExit;
                    customer.animationClock = 0f;
                }
                break;
            case RecordStoreCustomerState.WalkingToExit:
                if (MoveRecordStoreCustomer(customer,
                        RecordStoreCustomerWaypoint(0), delta))
                {
                    customer.state = RecordStoreCustomerState.Leaving;
                    customer.animationClock = 0f;
                    customer.stateEndsAt = now + .45f;
                }
                break;
            case RecordStoreCustomerState.Leaving:
                customer.opacity = Mathf.Clamp01(
                    (customer.stateEndsAt - now) / .45f);
                break;
        }
    }

    private static bool MoveRecordStoreCustomer(
        RecordStoreCustomer customer, Vector2 target, float delta)
    {
        customer.position = Vector2.MoveTowards(customer.position, target,
            RecordStoreCustomerMoveSpeed * customer.moveSpeedScale * delta);
        return (customer.position - target).sqrMagnitude <= .01f;
    }

    private bool RecordStoreCustomerIsEntering()
    {
        for (var index = 0; index < recordStoreCustomers.Count; index++)
            if (recordStoreCustomers[index].state ==
                RecordStoreCustomerState.WalkingToShelf)
                return true;
        return false;
    }

    private bool TrySpawnRecordStoreCustomer(float now)
    {
        var showcaseOnly = RecordStoreVideoShowcaseMode;
        var albumIndex = showcaseOnly
            ? UnityEngine.Random.Range(0,
                RecordStoreAlbumRowCount * RecordStoreAlbumSlotsPerRow)
            : ChooseRecordStoreCustomerAlbum();
        if (albumIndex < 0) return false;
        var willBuy = true;

        var usesLeftShelf = albumIndex <
                            RecordStoreAlbumRowCount / 2 *
                            RecordStoreAlbumSlotsPerRow;
        var rowOffset = (albumIndex / RecordStoreAlbumSlotsPerRow % 4 - 1.5f)
                        * 5f;
        var laneOffset = UnityEngine.Random.Range(-9f, 18f);
        var shelfPoint = usesLeftShelf
            ? RecordStoreCustomerWaypoint(1)
            : RecordStoreCustomerWaypoint(2);
        shelfPoint += new Vector2(rowOffset, laneOffset);

        recordStoreCustomers.Add(new RecordStoreCustomer
        {
            variant = UnityEngine.Random.Range(0,
                RecordStoreCustomerAtlasRows),
            albumIndex = albumIndex,
            willBuy = willBuy,
            position = RecordStoreCustomerWaypoint(0) +
                       new Vector2(0f, laneOffset),
            shelfPoint = shelfPoint,
            state = RecordStoreCustomerState.WalkingToShelf,
            stateEndsAt = now,
            moveSpeedScale = UnityEngine.Random.Range(.86f, 1.12f),
            showcaseOnly = showcaseOnly
        });
        return true;
    }

    private Vector2 RecordStoreCustomerWaypoint(int waypoint)
    {
        return RecordStorePlacementPosition(
            RecordStoreCustomerWaypointPlacementStart +
            Mathf.Clamp(waypoint, 0,
                RecordStoreCustomerWaypointCount - 1));
    }

    private int ChooseRecordStoreCustomerAlbum()
    {
        if (recordStoreAlbumLedger?.albums == null) return -1;
        var totalWeight = 0f;
        for (var index = 0; index < recordStoreAlbumLedger.albums.Count;
             index++)
        {
            var album = recordStoreAlbumLedger.albums[index];
            if (RecordStoreAlbumStock(album) <=
                RecordStoreAlbumReservedPurchases(index)) continue;
            totalWeight += RecordStoreAlbumCustomerWeight(album);
        }
        if (totalWeight <= 0f) return -1;

        var pick = UnityEngine.Random.value * totalWeight;
        for (var index = 0; index < recordStoreAlbumLedger.albums.Count;
             index++)
        {
            var album = recordStoreAlbumLedger.albums[index];
            if (RecordStoreAlbumStock(album) <=
                RecordStoreAlbumReservedPurchases(index)) continue;
            pick -= RecordStoreAlbumCustomerWeight(album);
            if (pick <= 0f) return index;
        }
        return -1;
    }

    private int RecordStoreAlbumReservedPurchases(int albumIndex)
    {
        var reserved = 0;
        for (var index = 0; index < recordStoreCustomers.Count; index++)
        {
            var customer = recordStoreCustomers[index];
            if (customer.willBuy && customer.albumIndex == albumIndex &&
                customer.state < RecordStoreCustomerState.Paying)
                reserved++;
        }
        return reserved;
    }

    private static float RecordStoreAlbumCustomerWeight(
        RecordStoreAlbumData album)
    {
        return 1f + Mathf.Max(0, album.weeklySold);
    }

    private void CommitRecordStoreCustomerSale(
        RecordStoreCustomer customer, float now)
    {
        if (customer.showcaseOnly)
        {
            recordStoreSalePopups.Add(new RecordStoreSalePopup
            {
                position = customer.position + new Vector2(10f, -132f),
                startedAt = now
            });
            PlayReleaseSfx(releaseTickClip, 1.08f, .22f);
            return;
        }
        if (!customer.willBuy || recordStoreAlbumLedger?.albums == null ||
            customer.albumIndex < 0 ||
            customer.albumIndex >= recordStoreAlbumLedger.albums.Count)
            return;
        var album = recordStoreAlbumLedger.albums[customer.albumIndex];
        if (album == null) return;

        if (album.customerSalesVisualized < album.sold)
        {
            // This sale already exists in the weekly settlement; only mark
            // that its customer has now been shown in the store.
            album.customerSalesVisualized++;
        }
        else
        {
            if (RecordStoreAlbumStock(album) <= 0) return;
            var income = RecordStoreAlbumUnitPrice(album);
            album.sold++;
            album.weeklySold++;
            album.weeklyIncome += income;
            album.cumulativeIncome += income;
            album.customerSalesVisualized++;
            recordStoreAlbumLedger.statementUnread = true;
            recordStoreStatementNoticeUntil = Time.unscaledTime + 6f;
        }
        recordStoreSalePopups.Add(new RecordStoreSalePopup
        {
            position = customer.position + new Vector2(10f, -132f),
            startedAt = now
        });
        PlayReleaseSfx(releaseTickClip, 1.08f, .22f);
        SaveCareerProgress();
    }

    private static int RecordStoreCustomerCapacityForPopularity(
        int popularity)
    {
        if (popularity < 100) return 1;
        if (popularity < 300) return 2;
        if (popularity < 600) return 3;
        if (popularity < 1000) return 4;
        return 5;
    }

    private int RecordStoreCustomerCapacity()
    {
        return RecordStoreVideoShowcaseMode
            ? RecordStoreShowcaseCustomerCapacity
            : RecordStoreCustomerCapacityForPopularity(fans);
    }

    private static Vector2 RecordStoreCustomerSpawnRangeForPopularity(
        int popularity)
    {
        if (popularity < 100) return new Vector2(25f, 35f);
        if (popularity < 300) return new Vector2(18f, 28f);
        if (popularity < 600) return new Vector2(12f, 20f);
        if (popularity < 1000) return new Vector2(8f, 15f);
        return new Vector2(6f, 12f);
    }

    private static float RecordStoreCustomerSpawnDelayForPopularity(
        int popularity)
    {
        var range = RecordStoreCustomerSpawnRangeForPopularity(popularity);
        return UnityEngine.Random.Range(range.x, range.y);
    }

    private float RecordStoreCustomerSpawnDelay()
    {
        return RecordStoreVideoShowcaseMode
            ? UnityEngine.Random.Range(1.4f, 2.6f)
            : RecordStoreCustomerSpawnDelayForPopularity(fans);
    }

    private void DrawRecordStoreCustomers()
    {
        if (recordStoreCustomerAtlas == null)
        {
            recordStoreCustomerAtlas = Resources.Load<Texture2D>(
                RecordStoreCustomerAtlasResource);
            if (recordStoreCustomerAtlas != null)
            {
                recordStoreCustomerAtlas.filterMode = FilterMode.Point;
                recordStoreCustomerAtlas.wrapMode = TextureWrapMode.Clamp;
            }
        }
        if (recordStoreCustomerAtlas == null) return;

        for (var index = 0; index < recordStoreCustomers.Count; index++)
            DrawRecordStoreCustomer(recordStoreCustomers[index]);
        DrawRecordStoreSalePopups();
    }

    private void DrawRecordStoreCounterForeground()
    {
        if (recordStoreCustomers.Count == 0 ||
            recordStoreCounterTexture == null) return;
        GUI.color = Color.white;
        GUI.DrawTexture(RecordStorePlacementRect(2),
            recordStoreCounterTexture, ScaleMode.StretchToFill, true);
    }

    private void DrawRecordStoreCustomer(RecordStoreCustomer customer)
    {
        var frame = RecordStoreCustomerFrame(customer);
        var row = Mathf.Clamp(customer.variant, 0,
            RecordStoreCustomerAtlasRows - 1);
        var uvWidth = 1f / RecordStoreCustomerAtlasColumns;
        var uvHeight = 1f / RecordStoreCustomerAtlasRows;
        const float sourceCellHeight = 256f;
        var bottomPadding = RecordStoreCustomerBottomPadding(row, frame);
        var topTrim = RecordStoreCustomerTopTrim(row, frame);
        var visibleHeightRatio = 1f - topTrim / sourceCellHeight;
        var uv = new Rect(frame * uvWidth,
            1f - (row + 1) * uvHeight, uvWidth,
            uvHeight * visibleHeightRatio);
        if (RecordStoreCustomerFacesLeft(customer))
        {
            uv.x += uv.width;
            uv.width = -uv.width;
        }
        var walkOffset = RecordStoreCustomerCarryWalkOffset(customer);
        var footOffset = bottomPadding / sourceCellHeight *
                         RecordStoreCustomerDrawHeight;
        var drawHeight = RecordStoreCustomerDrawHeight * visibleHeightRatio;
        var body = new Rect(
            customer.position.x - RecordStoreCustomerDrawWidth * .5f +
            walkOffset.x,
            customer.position.y - drawHeight +
            footOffset + walkOffset.y,
            RecordStoreCustomerDrawWidth, drawHeight);

        GUI.color = new Color(1f, 1f, 1f, customer.opacity);
        // The pickup/carry frames already include the record artwork. Keep the
        // authored animation intact instead of compositing an album cover here.
        GUI.DrawTextureWithTexCoords(body, recordStoreCustomerAtlas, uv,
            true);
        GUI.color = Color.white;
    }

    private static float RecordStoreCustomerBottomPadding(int row,
        int frame)
    {
        frame = Mathf.Clamp(frame, 0,
            RecordStoreCustomerAtlasColumns - 1);
        // Rows are sampled top-to-bottom by the GUI UV calculation. The top
        // character row already touches its cell bottom; the bottom row has
        // the largest transparent foot margin.
        if (row == 0) return 0f;
        if (row == 1)
        {
            if (frame == 0) return 21f;
            if (frame <= 7) return 25f;
            if (frame <= 9 || frame == 11) return 24f;
            return 23f;
        }
        if (frame <= 1) return 52f;
        if (frame <= 3) return 53f;
        if (frame <= 7) return 56f;
        return 53f;
    }

    private static float RecordStoreCustomerTopTrim(int row, int frame)
    {
        // A few opaque pixels from the cell above leaked into the second
        // character row. Its actual hair starts much lower, so removing 8 px
        // clears the strip without clipping the character.
        return row == 1 ? 8f : 0f;
    }

    private static Vector2 RecordStoreCustomerCarryWalkOffset(
        RecordStoreCustomer customer)
    {
        var carryingAndMoving =
            customer.state == RecordStoreCustomerState.WalkingToCounter ||
            customer.state == RecordStoreCustomerState.WalkingToExit &&
            customer.willBuy;
        if (!carryingAndMoving) return Vector2.zero;

        // Four crisp pixel steps give the fixed carry pose a readable walk
        // cycle without making the record jump between incompatible frames.
        switch (Mathf.FloorToInt(customer.animationClock * 8f) % 4)
        {
            case 1: return new Vector2(-1f, -4f);
            case 3: return new Vector2(1f, -4f);
            default: return Vector2.zero;
        }
    }

    private static bool RecordStoreCustomerFacesLeft(
        RecordStoreCustomer customer)
    {
        return customer.state == RecordStoreCustomerState.WalkingToExit ||
               customer.state == RecordStoreCustomerState.Leaving;
    }

    private static int RecordStoreCustomerFrame(
        RecordStoreCustomer customer)
    {
        switch (customer.state)
        {
            case RecordStoreCustomerState.WalkingToShelf:
                return Mathf.FloorToInt(customer.animationClock * 4f) % 4;
            case RecordStoreCustomerState.Browsing:
                return 4 + Mathf.FloorToInt(customer.animationClock * 2f) % 4;
            case RecordStoreCustomerState.PickingUp:
                if (customer.animationClock < .38f) return 7;
                if (customer.animationClock < .76f) return 8;
                return 10;
            case RecordStoreCustomerState.WalkingToCounter:
                // The two carry poses are not a walk cycle; alternating them
                // makes the record jump between the customer's hands.
                return 10;
            case RecordStoreCustomerState.Paying:
                return 11;
            case RecordStoreCustomerState.WalkingToExit:
                return customer.willBuy
                    // Use the two-hand carry pose. Frame 8 leaves the
                    // woman's free hand hanging behind her after mirroring,
                    // which reads as an uncropped extra hand.
                    ? 10
                    : Mathf.FloorToInt(customer.animationClock * 4f) % 4;
            case RecordStoreCustomerState.Leaving:
                return customer.willBuy
                    ? 10
                    : Mathf.FloorToInt(customer.animationClock * 4f) % 4;
            default:
                return 0;
        }
    }

    private float RecordStoreOwnerCheckoutAnimationClock()
    {
        var checkoutClock = float.MaxValue;
        for (var index = 0; index < recordStoreCustomers.Count; index++)
        {
            var customer = recordStoreCustomers[index];
            if (customer.state != RecordStoreCustomerState.Paying) continue;
            checkoutClock = Mathf.Min(checkoutClock,
                Mathf.Max(0f, customer.animationClock));
        }
        return checkoutClock == float.MaxValue ? -1f : checkoutClock;
    }

    private void DrawRecordStoreSalePopups()
    {
        var style = new GUIStyle(titleStyle)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = 20,
            fontStyle = FontStyle.Bold
        };
        style.normal.textColor = acid;
        var now = Time.unscaledTime;
        for (var index = 0; index < recordStoreSalePopups.Count; index++)
        {
            var popup = recordStoreSalePopups[index];
            var progress = Mathf.Clamp01((now - popup.startedAt) / 1.45f);
            GUI.color = new Color(1f, 1f, 1f, 1f - progress);
            GUI.Label(new Rect(popup.position.x - 55f,
                    popup.position.y - progress * 24f, 110f, 32f),
                SettingsText("销售 +¥40", "SALE +¥40"), style);
        }
        GUI.color = Color.white;
    }
}
