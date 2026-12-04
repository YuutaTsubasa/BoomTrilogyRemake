# 使用本機 bundle 的聲音事件

拾環與標題音樂各有一份 `sound-event` 配方。其 `selector` 指定 FEV 事件，`waveId` 指向同款遊戲的 WAV 配方。數個事件可共用一份 WAV。

以 Shattered Crystal 拾環為例，在本機先各匯入一次事件與取樣：

```powershell
dotnet run --project src/Boom.AssetLinks -- import-cci <card> assets/links/sc.sfx.ring.event.asset.json <media-directory>
dotnet run --project src/Boom.AssetLinks -- import-cci <card> assets/links/sc.sfx.ring.asset.json <media-directory>
```

將這兩張配方放進同一個配方目錄，即可執行 `pack-local <recipe-directory> <media-directory> <bundle.assets.zip>` 及 `verify-local <bundle.assets.zip>`。事件內的 bank、sample 和播放方式取自卡匣。建置本機包時會檢查事件宣告的 WAV 配方和實際目標 ID。

`LocalBundleReader.TryReadSoundEvent(id, out var sound)` 開啟本機包內的 JSON 與 WAV。`sound.Start()` 建立該次播放的 `PcmPlayback`。一次性事件讀到 WAV 最後一個音框；重複事件先讀開頭，然後循環 WAV 的 `smpl` 區間，沒有該區間時循環整首。

三部曲選單切換到兩款掌機遊戲時會優先播放事件。先前建立、只有標題 WAV 的本機包仍會重複播放既有曲目。
