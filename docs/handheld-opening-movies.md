# 掌機開場影片

`sc.movie.intro` 與 `fi.movie.intro` 兩個 Asset Link 分別指向各自卡匣的開場 MOFLEX。使用以下命令在本機匯入 Fire & Ice。Shattered Crystal 請換成其配方及卡匣。

```powershell
dotnet run --project src/Boom.AssetLinks -- import-cci <card> assets/links/fi.movie.intro.asset.json <media-directory>
```

影片匯入需要可在命令列執行的 FFmpeg，並具備 Mobiclip 與 MOFLEX ADPCM 解碼、libx264 及 AAC 編碼。轉檔會保留原始尺寸、30 fps 和六條音軌的順序，輸出為 H.264（CRF 18）與 AAC 的 MP4。字幕由獨立的 `movie-captions` 配方供應。打包已轉檔的本機素材時只需要素材目錄與配方。

| 開場 | 原始尺寸 | 影片總幀數 | MP4 時長 |
| --- | --- | ---: | ---: |
| Shattered Crystal | 400 × 240 | 2,467 | 82.233 秒 |
| Fire & Ice | 368 × 224 | 3,529 | 117.633 秒 |

## 從本機包播放

將 MP4 配方、對應的 `*.movie.intro.captions.en` 配方與產物一起 `pack-local`，並帶入 `assets/share.json` 以加入重新製作的 Barlow 字型。兩款掌機遊戲在三部曲選單選擇空存檔時，會在原視窗播放該遊戲的開場。既有存檔直接進入所選欄位。Space、Enter 或 Esc 可略過影片。

```powershell
Boom.Player opening <bundle> sc
Boom.Player opening-preview <bundle> fi 150 <output.png>
```

播放與截圖從本機包讀取影片、英語字幕和字型，優先使用播放器同目錄的 FFmpeg。該檔案不存在時，會從系統尋找 FFmpeg。影片保留原始長寬比，在下方留黑邊顯示角色字幕。現在播放音軌索引 0，與實驗版英語開場一致。MP4 其餘五條 AAC 仍保持原始順序，語系標籤為 `und`。

在 Windows 上製作本機離線播放器時，可將獨立執行的 FFmpeg 和該版本的授權檔一併放入發布目錄。以下範例使用已解壓縮的 Windows 靜態版。

```powershell
$decoder = (Get-Command ffmpeg.exe).Source
$licenseFile = Join-Path (Split-Path (Split-Path $decoder)) LICENSE
dotnet publish src/Boom.Player -c Release -r win-x64 --self-contained true "-p:BoomFfmpeg=$decoder" "-p:BoomFfmpegLicense=$licenseFile" -o artifacts/player
```


### Linux 離線播放器

在目標 Linux 架構上準備 C 編譯工具、GNU Make、GNU coreutils、tar、xz。x86-64 另需要 NASM。從 [FFmpeg 官方發布頁](https://ffmpeg.org/download.html) 取得 9.1 的原始碼壓縮檔。先發布播放器，再用一個空的工作目錄建置解碼器。

```sh
dotnet publish src/Boom.Player -c Release -r linux-x64 --self-contained true -o artifacts/player
bash tools/build-linux-movie-decoder.sh ffmpeg-9.1.tar.xz artifacts/ffmpeg-build artifacts/player
```

腳本核對原始碼 SHA-256，建置供本機 MP4 播放的 FFmpeg 程式。它讀取 H.264 和 AAC，輸出播放器需要的 YUV 影格與 PCM 音訊。完成後，播放器會找到旁邊的 `ffmpeg`。`licenses/ffmpeg/` 收錄該執行檔對應的完整 FFmpeg 原始碼、授權和建置腳本；製作發布封包時請一併保留。Linux 可攜性取決於用來編譯的架構與系統函式庫，請在支援的最舊發行版建置並實測。
