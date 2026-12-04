# 從轉好的素材建立本機執行包

每個配方在匯入目錄對應一個 `<id>.<format>` 檔案。例如 `fi.title.sonic-logo` 對應 `fi.title.sonic-logo.png`。打包器按配方清單讀檔，也能從 `share.json` 加入以 SHA-256 核准的自製素材。要建立部分遊戲內容的包，可以提供只含該組配方的目錄。

```shell
Boom.AssetLinks pack-local recipes imported boom.assets.zip assets/share.json
Boom.AssetLinks verify-local boom.assets.zip
Boom.AssetLinks read-local boom.assets.zip fi.title.sonic-logo > logo.png
```

完成匯入後，打包、驗證與執行時讀取都只需現代格式檔或執行包。播放器可透過 `LocalBundleReader.Read(id)` 讀取通過長度與 SHA-256 檢查的內容。單筆素材的讀取上限為 256 MiB。包內可包含多筆素材，總容量可超過分享包的 512 MiB 上限。

本機包沿用實驗版的 `mode: local`、`catalog.json` 與 `data/<id>.<format>`。分享版來源仍使用 `pack-share` 建立 `.boomshare`。`*.assets.zip` 已列入 Git 忽略清單。
