# 用執行包播放一張圖與一段聲音

在資料夾放入本機執行包，執行播放器並指定 PNG 與 WAV 的素材 ID。例如下列指令會顯示 Fire & Ice 的標誌，播放一次開場音樂。Esc 可以略過。播放期間調整視窗，圖像會維持原比例。

```shell
Boom.Player boom.boomassets fi.title.sonic-logo fi.music.title
```

在專案根目錄用 PowerShell 執行下列指令，可從現成的執行包建立獨立 Windows 版本。Linux x64 版使用 `-RuntimeIdentifier linux-x64`。若已有整包的 SHA-256，可加上 `-BundleSha256 <雜湊值>` 一併核對。

```shell
./tools/publish.ps1 -RuntimeIdentifier win-x64 -Bundle ./boom.boomassets
```

腳本會逐項驗證素材，成功後印出本次的發佈目錄。將整個目錄複製到播放端，在該目錄執行 `.\Boom.Player.exe boom.local.boomassets fi.title.sonic-logo fi.music.title`。Linux 使用 `./Boom.Player`，兩個素材 ID 可替換為包內其他 PNG 和 WAV。

共用遊戲視窗的呼叫端可使用 `BundleMediaScreen.Play(window, bundle, pictureId, soundId)`。回傳值分別標示播完、按 Esc 略過及關閉視窗；顯示圖像時僅建立暫用的 SDL renderer，返回後同一扇視窗可繼續切換畫面。

## 依素材 ID 播放包內影片

`cinema` 可播放已建入同一份本機包的 MP4。以下假設包內有影片 `demo.clip` 和字幕 `demo.cues`，第二個指令會播放第二條音軌並顯示字幕。

```shell
Boom.Player cinema boom.local.boomassets demo.clip
Boom.Player cinema boom.local.boomassets demo.clip --audio-track 1 --captions demo.cues
```

音軌從 0 起算，只計音訊串流。省略 `--audio-track` 時播放第一軌，無音軌時靜音。省略 `--captions` 時不顯示字幕。明確指定的音軌或字幕不存在時會報錯。字幕使用開場影片的 JSON 格式，每句標示起訖毫秒、說話者及文字。

```json
[{"startMilliseconds":0,"endMilliseconds":400,"speaker":"Narrator","text":"First line"}]
```

在程式內呼叫 `BundledOpeningMovie.PlayMovie(window, bundle, movieId, audioTrack, captionsId)`，影片缺少時回傳 null，播完、略過或關閉時回傳播放結果。Esc 可略過。呼叫端可在播完或略過後沿用同一扇視窗。

## 三部曲選檔入口

`Boom.Player menu <bundle> [存檔目錄]` 開啟三款共用的選檔畫面。方向鍵、十字鍵或左搖桿可移動，Enter 或手把確認鍵可選取，Esc 或返回鍵可回上一頁。每款各有三槽。選取空槽並確認會交出新遊戲的槽位，既有檔顯示儲存的關卡與可用的完成百分比。按 Y 或手把刪除鍵、連續確認兩次可封存檔案。

省略存檔目錄時會使用本機應用程式資料下的 `BoomTrilogyRemake/saves`。首次開啟且該目錄為空時，會從旁邊的 `BoomTriedRemake/saves` 複製三款遊戲仍在使用的存檔槽。之後的存檔與封存都在 Trilogy 目錄內進行。指定存檔目錄時會直接使用該路徑。選檔後命令會印出遊戲與從 1 起算的檔案編號。需要接進關流程時，在持有同一個 `PlayWindow` 的呼叫端使用 `CheckpointMenu.Run(window, bundle, directory)`，其結果帶有 `SaveKey` 與從 0 起算的 `SlotIndex`，離開選單則傳回 null。
