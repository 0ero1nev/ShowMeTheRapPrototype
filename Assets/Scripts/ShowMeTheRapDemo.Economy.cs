using UnityEngine;

public sealed partial class ShowMeTheRapDemo
{
    private void MigrateRecordStoreEconomyClock(int saveVersion)
    {
        if (recordStoreAlbumLedger == null)
            recordStoreAlbumLedger = new RecordStoreAlbumLedger();

        var currentGameDay = economyGameClock.CurrentGameDay;
        recordStoreAlbumLedger.lastSettlementGameDay = saveVersion >= 34
            ? Mathf.Clamp(recordStoreAlbumLedger.lastSettlementGameDay,
                0f, currentGameDay)
            : currentGameDay;

        if (recordStoreAlbumLedger.albums == null) return;
        for (var index = 0;
             index < recordStoreAlbumLedger.albums.Count; index++)
        {
            var album = recordStoreAlbumLedger.albums[index];
            if (album == null) continue;
            album.releaseGameDay = saveVersion >= 34
                ? Mathf.Clamp(album.releaseGameDay, 0f, currentGameDay)
                : currentGameDay;
            album.salesRemainder = saveVersion >= 34
                ? Mathf.Clamp(album.salesRemainder, 0f, .9999f)
                : 0f;
        }
    }
}
