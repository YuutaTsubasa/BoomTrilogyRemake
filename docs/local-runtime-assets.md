# 從轉好的素材建立本機執行包

每個配方在匯入目錄對應一個 `<id>.<format>` 檔案。例如 `fi.title.sonic-logo` 對應 `fi.title.sonic-logo.png`。打包器按配方清單讀檔，也能從 `share.json` 加入以 SHA-256 核准的自製素材。要建立部分遊戲內容的包，可以提供只含該組配方的目錄。

```shell
Boom.AssetLinks pack-local recipes imported boom.boomassets assets/share.json
Boom.AssetLinks verify-local boom.boomassets
Boom.AssetLinks read-local boom.boomassets fi.title.sonic-logo > logo.png
```

已有分享包時，可用它提供配方與自製素材。把 `.boomshare` 和已轉檔目錄複製到建置機即可。打包器在串流複製每份自製素材時核對長度與 SHA-256，成功後才替換輸出包。

```shell
Boom.AssetLinks pack-local boom.boomshare imported boom.boomassets
```

完成匯入後，打包、驗證與執行時讀取都只需現代格式檔或執行包。播放器可透過 `LocalBundleReader.Read(id)` 讀取通過長度與 SHA-256 檢查的內容。單筆素材的讀取上限為 256 MiB。包內可包含多筆素材，總容量可超過分享包的 512 MiB 上限。

執行 `Boom.AssetLinks pack-local recipes imported` 會在目前目錄產生 `boom.boomassets`。舊版的 `.assets.zip` 可直接驗證與讀取，既有腳本也可繼續指定這個輸出副檔名。

本機執行包與 `pack-share` 產生的 `.boomshare` 都採用 ZIP 容器。本機包的 `catalog.json` 標示 `mode: local`，轉好的素材位於 `data/<id>.<format>`。Git 會忽略 `*.boomassets` 和 `*.assets.zip`。
