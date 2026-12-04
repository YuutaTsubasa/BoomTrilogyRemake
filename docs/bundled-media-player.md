# 用執行包播放一張圖與一段聲音

在資料夾放入本機執行包，執行播放器並指定 PNG 與 WAV 的素材 ID。例如下列指令會顯示 Fire & Ice 的標誌，播放一次開場音樂。Esc 可以略過。播放期間調整視窗，圖像會維持原比例。

```shell
Boom.Player boom.assets.zip fi.title.sonic-logo fi.music.title
```

要依素材包記錄的事件模式播放，使用 `sound-event` 並指定事件 ID。單次事件會播到尾音結束，循環事件會持續到按 Esc 或關閉視窗。兩個事件可以指向同一份 WAV。

```shell
Boom.Player sound-event boom.boomassets fi.title.sonic-logo fi.music.title.event
```

可在專案根目錄建立獨立 Windows 版本。將 publish 目錄和已建立的執行包複製到播放端即可使用。

```shell
dotnet publish src/Boom.Player -c Release -r win-x64 --self-contained true
```

共用遊戲視窗的呼叫端可使用 `BundleMediaScreen.Play(window, bundle, pictureId, soundId)`。回傳值分別標示播完、按 Esc 略過及關閉視窗；顯示圖像時僅建立暫用的 SDL renderer，返回後同一扇視窗可繼續切換畫面。
