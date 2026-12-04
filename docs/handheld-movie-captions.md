# 掌機開場影片字幕

`HandheldMovieCaptions.Read` 接受 `HandheldScriptReader` 解出的電影腳本及 `HandheldStringTable` 語系表。兩款開場的腳本分別位於 `/Scripts/Movies/MOV_Intro.xmb` 和 `/Scripts/Movies/MOV01_FireIceIntro.xmb`。本機英語驗證採用 `/GUI/Strings_English.str`。

每個 `Subtitle` 節點都指定開始秒數、持續秒數、字串鍵與說話者。讀取後的區間使用整數毫秒，起點包含在內，終點排除。Fire & Ice 開場末段有兩句台詞重疊 200 毫秒，查詢時採用最近開始的一句。非對白時段回傳空值。

| 開場 | 字幕數 | 第一句開始 | 最後一句結束 | 角色 |
| --- | ---: | ---: | ---: | --- |
| Shattered Crystal | 19 | 2.700 秒 | 80.100 秒 | Amy、Lyric、Sonic |
| Fire & Ice | 11 | 0.500 秒 | 113.900 秒 | Eggman、Amy、Sonic、Tails |
