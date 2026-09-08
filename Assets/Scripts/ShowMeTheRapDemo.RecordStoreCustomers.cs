using System;
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private const string RecordStoreCustomerAtlasResource =
        "UI/RecordStoreCustomers";
    private const int RecordStoreCustomerAtlasColumns = 13;
    private const int RecordStoreCustomerAtlasRows = 3;
    private const float RecordStoreCustomerMoveSpeed = 50f;
    private const float RecordStoreCustomerDrawHeight = 176f;
    private const float RecordStoreCustomerDrawWidth = 108f;

    // Fixed design-space waypoints. The store UI is authored at 1180 x 760.
    private static readonly Vector2 RecordStoreCustomerDoor =
        new Vector2(-46f, 616f);
    private static readonly Vector2 RecordStoreCustomerLeftShelf =
        new Vector2(370f, 610f);
    private static readonly Vector2 RecordStoreCustomerRightShelf =
        new Vector2(642f, 610f);
    private static readonly Vector2 RecordStoreCustomerCounterPoint =
        new Vector2(860f, 626f);

    private enum RecordStoreCustomerState
    {
        WalkingToShelf,
        Browsing,
        PickingUp,
        WalkingToCounter,
        Paying,
        Leaving
    }

    private sealed class RecordStoreCustomer
    {
        public int variant;
        public int albumIndex;
        public Vector2 position;
        public Vector2 shelfPoint;
        public RecordStoreCustomerState state;
        public float stateEndsAt;
        public float animationClock;
        public float opacity = 1f;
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
        recordStoreNextCustomerSpawnAt = Time.unscaledTime +
                                         UnityEngine.Random.Range(.8f, 1.8f);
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
            recordStorePlacementEditMode) return;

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
        if (recordStoreCustomers.Count >=
            RecordStoreCustomerCapacityForPopularity(fans))
        {
            recordStoreNextCustomerSpawnAt = now + 1f;
            return;
        }

        if (TrySpawnRecordStoreCustomer(now))
            recordStoreNextCustomerSpawnAt = now +
                RecordStoreCustomerSpawnDelayForPopularity(fans);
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
                    customer.state = RecordStoreCustomerState.PickingUp;
                    customer.animationClock = 0f;
                    customer.stateEndsAt = now + 1.15f;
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
                        RecordStoreCustomerCounterPoint, delta))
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
                    customer.state = RecordStoreCustomerState.Leaving;
                    customer.animationClock = 0f;
                    customer.stateEndsAt = now + 1.25f;
                }
                break;
            case RecordStoreCustomerState.Leaving:
                customer.opacity = Mathf.Clamp01(
                    (customer.stateEndsAt - now) / 1.25f);
                break;
        }
    }

    private static bool MoveRecordStoreCustomer(
        RecordStoreCustomer customer, Vector2 target, float delta)
    {
        customer.position = Vector2.MoveTowards(customer.position, target,
            RecordStoreCustomerMoveSpeed * delta);
        return (customer.position - target).sqrMagnitude <= .01f;
    }

    private bool TrySpawnRecordStoreCustomer(float now)
    {
        var albumIndex = ChoosePendingRecordStoreAlbum();
        if (albumIndex < 0) return false;

        var usesLeftShelf = albumIndex <
                            RecordStoreAlbumRowCount / 2 *
                            RecordStoreAlbumSlotsPerRow;
        var rowOffset = (albumIndex / RecordStoreAlbumSlotsPerRow % 4 - 1.5f)
                        * 5f;
        var laneOffset = recordStoreCustomers.Count * 7f;
        var shelfPoint = usesLeftShelf
            ? RecordStoreCustomerLeftShelf
            : RecordStoreCustomerRightShelf;
        shelfPoint += new Vector2(rowOffset, laneOffset);

        recordStoreCustomers.Add(new RecordStoreCustomer
        {
            variant = UnityEngine.Random.Range(0,
                RecordStoreCustomerAtlasRows),
            albumIndex = albumIndex,
            position = RecordStoreCustomerDoor +
                       new Vector2(0f, laneOffset),
            shelfPoint = shelfPoint,
            state = RecordStoreCustomerState.WalkingToShelf,
            stateEndsAt = now
        });
        return true;
    }

    private int ChoosePendingRecordStoreAlbum()
    {
        if (recordStoreAlbumLedger?.albums == null) return -1;
        var totalWeight = 0f;
        for (var index = 0; index < recordStoreAlbumLedger.albums.Count;
             index++)
        {
            var album = recordStoreAlbumLedger.albums[index];
            var available = RecordStoreAlbumVisualSalesAvailable(album,
                index);
            if (available <= 0) continue;
            totalWeight += RecordStoreAlbumCustomerWeight(album, available);
        }
        if (totalWeight <= 0f) return -1;

        var pick = UnityEngine.Random.value * totalWeight;
        for (var index = 0; index < recordStoreAlbumLedger.albums.Count;
             index++)
        {
            var album = recordStoreAlbumLedger.albums[index];
            var available = RecordStoreAlbumVisualSalesAvailable(album,
                index);
            if (available <= 0) continue;
            pick -= RecordStoreAlbumCustomerWeight(album, available);
            if (pick <= 0f) return index;
        }
        return -1;
    }

    private int RecordStoreAlbumVisualSalesAvailable(
        RecordStoreAlbumData album, int albumIndex)
    {
        if (album == null || RecordStoreAlbumStock(album) <= 0) return 0;
        var reserved = 0;
        for (var index = 0; index < recordStoreCustomers.Count; index++)
        {
            var customer = recordStoreCustomers[index];
            if (customer.albumIndex == albumIndex &&
                customer.state < RecordStoreCustomerState.Paying)
                reserved++;
        }
        return Mathf.Max(0,
            album.sold - album.customerSalesVisualized - reserved);
    }

    private static float RecordStoreAlbumCustomerWeight(
        RecordStoreAlbumData album, int available)
    {
        return available * (1f + Mathf.Max(0, album.weeklySold));
    }

    private void CommitRecordStoreCustomerSale(
        RecordStoreCustomer customer, float now)
    {
        if (recordStoreAlbumLedger?.albums == null ||
            customer.albumIndex < 0 ||
            customer.albumIndex >= recordStoreAlbumLedger.albums.Count)
            return;
        var album = recordStoreAlbumLedger.albums[customer.albumIndex];
        if (album == null || album.customerSalesVisualized >= album.sold)
            return;

        // The sale and its income already exist in the settlement ledger.
        // Only mark that this one sale has now been shown to the player.
        album.customerSalesVisualized++;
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
        var uv = new Rect(frame * uvWidth,
            1f - (row + 1) * uvHeight, uvWidth, uvHeight);
        var body = new Rect(
            customer.position.x - RecordStoreCustomerDrawWidth * .5f,
            customer.position.y - RecordStoreCustomerDrawHeight,
            RecordStoreCustomerDrawWidth, RecordStoreCustomerDrawHeight);

        GUI.color = new Color(1f, 1f, 1f, customer.opacity);
        GUI.DrawTextureWithTexCoords(body, recordStoreCustomerAtlas, uv,
            true);
        if (RecordStoreCustomerCarriesAlbum(customer.state) &&
            customer.albumIndex >= 0 &&
            recordStoreAlbumLedger?.albums != null &&
            customer.albumIndex < recordStoreAlbumLedger.albums.Count)
        {
            var cover = new Rect(body.x + 70f, body.y + 54f, 27f, 27f);
            GUI.color = new Color(1f, 1f, 1f, customer.opacity);
            DrawRecordStoreAlbumCover(cover,
                recordStoreAlbumLedger.albums[customer.albumIndex]);
        }
        GUI.color = Color.white;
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
                return 7 + Mathf.Min(3,
                    Mathf.FloorToInt(customer.animationClock * 3f));
            case RecordStoreCustomerState.WalkingToCounter:
                return 10 + Mathf.FloorToInt(customer.animationClock * 2f) % 3;
            case RecordStoreCustomerState.Paying:
            case RecordStoreCustomerState.Leaving:
                return 10 + Mathf.FloorToInt(customer.animationClock * 1.5f) % 3;
            default:
                return 0;
        }
    }

    private static bool RecordStoreCustomerCarriesAlbum(
        RecordStoreCustomerState state)
    {
        return state == RecordStoreCustomerState.PickingUp ||
               state == RecordStoreCustomerState.WalkingToCounter ||
               state == RecordStoreCustomerState.Paying ||
               state == RecordStoreCustomerState.Leaving;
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
