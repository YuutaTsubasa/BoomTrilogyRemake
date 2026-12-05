# 從原版標題場景匯出選單圖層

三個標題各有背景與組合好的 Logo。兩款 3DS 另有 `STATIC_Start` 選檔美術。存檔、游標與操作文字由遊戲在執行時繪製。配方的 `milliseconds` 是原版鏡頭、材質與動畫的取樣時間，以毫秒指定；此批畫面採用 2 秒。

| 遊戲 | 背景 | Logo | 選檔 |
| --- | --- | --- | --- |
| Rise of Lyric | `rol.menu.background` 讀取標題用 Bink 影格 | `rol.menu.logo` 由 frontend 的兩張 DDS 圖集按字母位置組合，保留透明度 | 使用既有 `rol.title.save-slot-atlas` |
| Shattered Crystal | `sc.menu.background` 依原版標題相機繪製島嶼 | `sc.menu.logo` 繪製英文標題物件 | `sc.menu.files` |
| Fire & Ice | `fi.menu.background` 依原版標題相機繪製島嶼 | `fi.menu.logo` 繪製英文標題物件 | `fi.menu.files` |

每個圖層都是可獨立取用的 PNG。產生這八個檔案目前需本機實驗版的場景繪製器與電影解碼器。公開工具可驗證配方、將已匯入的 PNG 打包，並在發行目錄中由 ID 讀取。

三個 `*.menu.motion` 配方各自產生一段可循環的無聲 H.264 MP4。Rise of Lyric 使用完整標題影片，兩款 3DS 使用導演指定的全部相機鏡頭，按原始順序逐格繪製。音樂使用獨立的 `*.music.title`，讓焦點切換時可以換曲。匯入影片目前使用本機實驗版，發行打包時只需已匯入的檔案。
