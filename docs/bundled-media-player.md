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
