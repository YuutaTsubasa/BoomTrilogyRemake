# Rise of Lyric 開場影片

墓穴的開場事件播放 `L01-01_merge`。追逐途中會播放兩段過場，第一場戰鬥結束後接到 `L01-10`。四張 Asset Link 直接指向光碟上的 Bink 2 檔案。

| 配方 | 原版影片 | 1280 × 720、30 fps 畫格數 |
| --- | --- | ---: |
| `rol.movie.intro` | `L01-01_merge` | 1,949 |
| `rol.movie.chase-bridge` | `L01-01b` | 783 |
| `rol.movie.chase-arrival` | `L01-01c` | 1,741 |
| `rol.movie.arena-exit` | `L01-10` | 385 |

## 準備匯入工具

使用具備 Bink 音訊解碼、H.264（libx264）與 AAC 編碼的 FFmpeg。影片畫格由獨立的 `boom-bink-video` 解碼，工具透過標準輸出傳遞原解析度、原速率和完整亮度範圍的 YUV420 畫格。其 Bink 2 解碼器來自 [mobipeg 的固定版本](https://github.com/quatric/mobipeg/tree/9be301440827cbb297bc99a5cebdfa1011df648a)，解碼器採 AGPL-3.0-or-later。

以下命令在 Bash 裡執行，需有 Git、C 編譯器、GNU Make 和上游 configure 需要的工具。Windows 請使用 MSYS2 MINGW64 shell。在專案目錄執行，將建置檔留在本機暫存目錄。

```sh
work="$(mktemp -d)"
git clone https://github.com/quatric/mobipeg.git "$work/mobipeg"
git -C "$work/mobipeg" checkout --detach 9be301440827cbb297bc99a5cebdfa1011df648a
bash tools/bink-video/build.sh "$work/mobipeg" "$work/build" "$work/bin"
export PATH="$work/bin:$PATH"
```

## 烘焙

```sh
dotnet run --project src/Boom.AssetLinks -- import-wux <image.wux> <disc-key-file> <common-key-file> assets/links/rol.movie.intro.asset.json <media-directory>
```

輸出的 MP4 使用 H.264 CRF 18、BT.601 視訊範圍和 AAC。四支原片各有十軌 48 kHz 單聲道。Bink ID 0–4 各有一種語音，ID 6–10 則是五條背景聲。烘焙會依 ID 將背景聲與各種語音混為五條 48 kHz、256 kb/s AAC 立體聲軌，MP4 後面接著保存原十條單聲道。播放器直接選以下音軌即可。

| MP4 音軌（從 0 起算） | Bink 語音 ID | 配音 | MP4 語言碼 |
| ---: | ---: | --- | --- |
| 0 | 0 | 英文 | `eng` |
| 1 | 1 | 法文 | `fra` |
| 2 | 2 | 德文 | `deu` |
| 3 | 3 | 義文 | `ita` |
| 4 | 4 | 西班牙文 | `spa` |

打包時將 MP4 和對應的 Asset Link 交給 `pack-local`。

## 原版字幕

四張 `rol.movie.*.captions.en` 配方會從英文在地化封存檔讀取原版 BCSV 字串與逐格時間表，再以同一支 Bink 影片標頭的幀率換算成毫秒。使用與影片相同的 `import-wux` 命令，將配方改成 `assets/links/rol.movie.intro.captions.en.asset.json`，即可輸出讓離線播放器讀取的字幕 JSON。英文四段依序有 7、2、5、2 條非空字幕。其他語言可複用配方，改用個別的 ID 和 `French`、`German`、`Italian`、`Japanese` 或 `Spanish` selector。

## 在遊戲視窗播放

將 `rol.movie.intro`、`rol.movie.intro.captions.en` 與 `assets/share.json` 的字型打入本機包。從選單選擇《Rise of Lyric》的空存檔，開場會在同一視窗依 16:9 播放，英文字幕疊在畫面下方。預設配音為英文。Enter、Space 或 Esc 可略過。

```sh
Boom.Player opening <bundle.assets.zip> rol fr
Boom.Player opening-preview <bundle.assets.zip> rol 250 <frame.png>
```

`opening` 的配音參數接受 `en`、`fr`、`de`、`it`、`es`，音訊讀取 MP4 的對應語言標籤。這個播放入口使用打包的英文字幕。
