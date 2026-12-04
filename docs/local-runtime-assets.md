# 從轉好的素材建立本機執行包

每個配方在匯入目錄對應一個 `<id>.<format>` 檔案。例如 `fi.title.sonic-logo` 對應 `fi.title.sonic-logo.png`。打包器按配方清單讀檔，也能從 `share.json` 加入以 SHA-256 核准的自製素材。要建立部分遊戲內容的包，可以提供只含該組配方的目錄。

```shell
Boom.AssetLinks pack-local recipes imported boom.assets.zip assets/share.json
Boom.AssetLinks verify-local boom.assets.zip
Boom.AssetLinks read-local boom.assets.zip fi.title.sonic-logo > logo.png
```

完成匯入後，打包、驗證與執行時讀取都只需現代格式檔或執行包。播放器可透過 `LocalBundleReader.Read(id)` 讀取通過長度與 SHA-256 檢查的內容。單筆素材的讀取上限為 256 MiB。包內可包含多筆素材，總容量可超過分享包的 512 MiB 上限。

本機包沿用實驗版的 `mode: local`、`catalog.json` 與 `data/<id>.<format>`。分享版來源仍使用 `pack-share` 建立 `.boomshare`。`*.assets.zip` 已列入 Git 忽略清單。

### Wii U 開場追逐與首戰

先將 `assets/links` 中的 `rol.opening.lyrics-tomb.asset.json`、`rol.model.sonic.asset.json` 和 `rol.model.commando-swordsman.asset.json` 放到本機的 `opening-links` 目錄，並建立 `opening-imported` 目錄。以下是 PowerShell 7.4+ 的做法，`$image`、`$discKey` 和 `$commonKey` 各自指向本機來源檔。

```powershell
Boom.AssetLinks cook-lyric-opening opening-links/rol.opening.lyrics-tomb.asset.json assets/cook/rol.opening-arena.json $image $discKey $commonKey > opening-imported/rol.opening.lyrics-tomb.json
Boom.AssetLinks cook-lyric-hero opening-links/rol.model.sonic.asset.json $image $discKey $commonKey > opening-imported/rol.model.sonic.glb
Boom.AssetLinks cook-lyric-character opening-links/rol.model.commando-swordsman.asset.json $image $discKey $commonKey > opening-imported/rol.model.commando-swordsman.glb
Boom.AssetLinks pack-local opening-links opening-imported opening.assets.zip
Boom.AssetLinks check-lyric-opening-bundle opening.assets.zip
```

最後一條指令只讀本機 bundle。它依開場劇情與生成點裡的角色名稱載入 Sonic 和劍士，再用地面與空中兩套操作跑完首戰。關卡 JSON 包含電影和音樂的觸發時機與識別字；影音檔由各自的媒體素材配方供應。
