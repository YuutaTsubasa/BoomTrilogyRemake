# 三部曲選單

在同一份執行包內放入 #60 的八張標題圖層、`rol.title.save-slot-atlas` 及三首 `<遊戲代號>.music.title` WAV。打包時附上專案的 `assets/share.json`，加入 Barlow Semi Condensed 字圖與字元間距。字型授權隨 Windows 發行目錄置於 `licenses/Barlow-OFL.txt`。

```shell
Boom.AssetLinks pack-local title-recipes imported boom.assets.zip assets/share.json
Boom.Player menu boom.assets.zip
```

左右方向鍵在三個原版標題之間切換。選中的遊戲展開至 42%，其餘兩個各佔 29%。Enter 依序開啟單一標題與三個存檔欄，Esc 返回上一頁。標題曲隨焦點切換，進入同一款遊戲的檔案頁時會延續播放。

Windows 版會從執行包讀取三段 `*.menu.motion`，透過系統的 Media Foundation 解碼，並在原有 SDL 視窗播放。三個標題共享播放時鐘，按各自的片長循環。只匯入 PNG 的舊包、其他作業系統或缺少 Windows 媒體元件時會顯示原本的靜態圖層。Logo 與掌機選檔美術仍採用 PNG。

遊戲端可用 `BundledTrilogyMenu.Run` 重用既有 SDL 視窗，從回傳的 `TrilogyMenu` 取得遊戲與欄位。獨立播放器會在選定後列印存檔檔名。欄位沿用實驗版命名，預設從 `%LOCALAPPDATA%/BoomTriedRemake/saves` 讀取是否存在，也可以用第三個參數指定測試存檔資料夾。這個入口只讀取存檔位置。

下列指令用同一套繪圖流程擷取 Fire & Ice 的第二欄，適合核對原版構圖。可切換遊戲代號 `rol`、`sc`、`fi` 與頁面 `library`、`title`、`slots`。

```shell
Boom.Player menu-preview boom.assets.zip fi slots 2 fire-ice-files.png
Boom.Player menu-preview boom.assets.zip sc library 1 titles-at-8s.png saves 8000
```
