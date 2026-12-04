# 三部曲選單

在同一份執行包內放入 #60 的八張標題圖層、`rol.title.save-slot-atlas` 及三首 `<遊戲代號>.music.title` WAV。打包時附上專案的 `assets/share.json`，加入 Barlow Semi Condensed 字圖與字元間距。字型授權隨 Windows 發行目錄置於 `licenses/Barlow-OFL.txt`。

素材匯入與打包指令見[本機執行包說明](local-runtime-assets.md)。

```shell
Boom.Player menu boom.boomassets
```

要建立可直接開啟的 Windows 執行包，將已匯入的本機素材包傳給 `dotnet publish`。PowerShell 範例如下。

```powershell
$bundle = (Resolve-Path ./boom.boomassets).Path
dotnet publish src/Boom.Player -c Release -r win-x64 --self-contained true "-p:BoomBundle=$bundle" -o ./artifacts/player
```

發布步驟會將 `BoomBundle` 指定的素材包複製為 `artifacts/player/boom.boomassets`，也可以指定已有的 `boom.assets.zip` 作為輸入。可將整個目錄移至沒有 ROM、匯入工具或 .NET SDK 的 Windows 電腦。

直接開啟 `Boom.Player.exe` 時，播放器會先找執行檔同目錄的 `boom.boomassets`。若只有舊名 `boom.assets.zip`，播放器會開啟該檔。也可以用 `Boom.Player menu <素材包路徑>` 指定檔案。

左右方向鍵在三個原版標題之間切換。選中的遊戲展開至 42%，其餘兩個各佔 29%。Enter 依序開啟單一標題與三個存檔欄，Esc 返回上一頁。標題曲隨焦點切換，進入同一款遊戲的檔案頁時會延續播放。這版畫面使用配方指定時間的靜態圖層。

遊戲端可用 `BundledTrilogyMenu.Run` 重用既有 SDL 視窗，從回傳的 `TrilogyMenu` 取得遊戲與欄位。獨立播放器會在選定後列印存檔檔名。欄位沿用實驗版命名，預設從 `%LOCALAPPDATA%/BoomTriedRemake/saves` 讀取是否存在，也可以用第三個參數指定測試存檔資料夾。這個入口只讀取存檔位置。

下列指令用同一套繪圖流程擷取 Fire & Ice 的第二欄，適合核對原版構圖。可切換遊戲代號 `rol`、`sc`、`fi` 與頁面 `library`、`title`、`slots`。

```shell
Boom.Player menu-preview boom.boomassets fi slots 2 fire-ice-files.png
```
