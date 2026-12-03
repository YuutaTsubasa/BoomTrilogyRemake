# 掌機開場影片字幕

`HandheldMovieCaptions.Read` 接受 `HandheldScriptReader` 解出的電影腳本及 `HandheldStringTable` 語系表。兩款開場的腳本分別位於 `/Scripts/Movies/MOV_Intro.xmb` 和 `/Scripts/Movies/MOV01_FireIceIntro.xmb`。本機英語驗證採用 `/GUI/Strings_English.str`。

每個 `Subtitle` 節點都指定開始秒數、持續秒數、字串鍵與說話者。讀取後的區間使用整數毫秒，起點包含在內，終點排除。Fire & Ice 開場末段有兩句台詞重疊 200 毫秒，查詢時採用最近開始的一句。非對白時段回傳空值。

| 開場 | 字幕數 | 第一句開始 | 最後一句結束 | 角色 |
| --- | ---: | ---: | ---: | --- |
| Shattered Crystal | 19 | 2.700 秒 | 80.100 秒 | Amy、Lyric、Sonic |
| Fire & Ice | 11 | 0.500 秒 | 113.900 秒 | Eggman、Amy、Sonic、Tails |

## 從卡匣建立字幕檔

以 `import-cci <card> assets/links/sc.movie.intro.captions.en.asset.json <output-directory>` 匯入 Shattered Crystal 英語字幕。Fire & Ice 使用 `fi.movie.intro.captions.en.asset.json`。兩份配方的 `selector` 都是 `English`。其他已驗證的原版字串表為 `French`、`German`、`Italian`、`Japanese`、`Spanish`，可用不同 asset ID 各自匯出。

產物是包含 `startMilliseconds`、`endMilliseconds`、`speaker`、`text` 及 `colorRgb` 的 JSON 陣列。匯入器從同張卡匣的 `/Scripts/Tuning.xmb` 讀取 `Movie.SubtitleColor.<Speaker>`，並將原始 RGBA 的不透明顏色存成 24 位元 RGB。先前產生的字幕即使缺少 `colorRgb` 也能讀取。

用 `pack-local` 將配方與產物裝入本機包後，執行端即可透過 ID 讀出完整台詞與字色。
