# 從轉好的素材建立本機執行包

每個配方在匯入目錄對應一個 `<id>.<format>` 檔案。例如 `fi.title.sonic-logo` 對應 `fi.title.sonic-logo.png`。打包器按配方清單讀檔，也能從 `share.json` 加入以 SHA-256 核准的自製素材。要建立部分遊戲內容的包，可以提供只含該組配方的目錄。

`./play.ps1` 可先依配方與已轉檔素材產生 `boom.local.boomassets`，再以同一個包開啟選單。預設配方在 `assets/links`，已轉檔素材在 `private/imported`。要單獨執行打包與驗證，可從專案根目錄使用以下指令。包內須有選單需要的素材。

```shell
Boom.AssetLinks pack-local recipes imported boom.local.boomassets assets/share.json
Boom.AssetLinks verify-local boom.local.boomassets
Boom.AssetLinks read-local boom.local.boomassets fi.title.sonic-logo > logo.png
```

已有分享包時，可用它提供配方與自製素材。把 `.boomshare` 和已轉檔目錄複製到建置機即可。打包器在串流複製每份自製素材時核對長度與 SHA-256，成功後才替換輸出包。

```shell
Boom.AssetLinks pack-local boom.boomshare imported boom.local.boomassets
```

完成匯入後，打包、驗證與執行時讀取都只需現代格式檔或執行包。播放器可透過 `LocalBundleReader.Read(id)` 讀取通過長度與 SHA-256 檢查的內容。單筆素材的讀取上限為 256 MiB。包內可包含多筆素材，總容量可超過分享包的 512 MiB 上限。

省略輸出路徑時，`Boom.AssetLinks pack-local recipes imported` 會在目前目錄產生 `boom.boomassets`。要使用這份檔案開選單，可執行 `./play.ps1 -Bundle ./boom.boomassets`。舊版的 `.assets.zip` 可直接驗證與讀取，既有腳本也可繼續指定這個輸出副檔名。

本機執行包與 `pack-share` 產生的 `.boomshare` 都採用 ZIP 容器。本機包的 `catalog.json` 標示 `mode: local`，轉好的素材位於 `data/<id>.<format>`。Git 會忽略 `*.boomassets` 和 `*.assets.zip`。

### Wii U 開場追逐與首戰

先將 `assets/links` 中的 `rol.opening.lyrics-tomb.asset.json`、`rol.scene.lyrics-tomb.asset.json`、`rol.model.sonic.asset.json`、`rol.model.tails.asset.json`、`rol.model.knuckles.asset.json`、`rol.model.amy.asset.json` 和 `rol.model.commando-swordsman.asset.json` 放到本機的 `opening-links` 目錄，並建立 `opening-imported` 目錄。以下是 PowerShell 7.4+ 的做法，`$image`、`$discKey` 和 `$commonKey` 各自指向本機來源檔。

```powershell
Boom.AssetLinks cook-lyric-opening opening-links/rol.opening.lyrics-tomb.asset.json assets/cook/rol.opening-arena.json $image $discKey $commonKey > opening-imported/rol.opening.lyrics-tomb.json
Boom.AssetLinks cook-lyric-scene opening-links/rol.scene.lyrics-tomb.asset.json $image $discKey $commonKey > opening-imported/rol.scene.lyrics-tomb.glb
'sonic', 'tails', 'knuckles', 'amy' | ForEach-Object {
    Boom.AssetLinks cook-lyric-hero "opening-links/rol.model.$_.asset.json" $image $discKey $commonKey > "opening-imported/rol.model.$_.glb"
}
Boom.AssetLinks cook-lyric-character opening-links/rol.model.commando-swordsman.asset.json $image $discKey $commonKey > opening-imported/rol.model.commando-swordsman.glb
Boom.AssetLinks pack-local opening-links opening-imported opening.boomassets assets/share.json
Boom.AssetLinks check-lyric-opening-bundle opening.boomassets
```

最後一條指令只讀本機 bundle。它依開場劇情與生成點裡的角色名稱載入 Sonic 和劍士，再用地面與空中兩套操作跑完首戰，並確認兩次都抵達場地中央的 20 號檢查點。關卡 JSON 包含電影和音樂的觸發時機與識別字；影音檔由各自的媒體素材配方供應。它也收錄任務檔裡有觸發範圍的 `brbCheckpoint`：範圍取自檢查點自己的 `Area` 球體，或 `Area/Entities` 指向它的 AreaSphere、AreaBox。重生位置是檢查點位置加上 `vector_CheckpointOffset`；`b__offset_localspace` 為 1 時，偏移量會先套用檢查點的旋轉。`read-lyric-checkpoints <mission.xml>` 會列出匯入結果。關卡也收錄 `b_collectible` 不是 0 且有 `s_stat` 的 `BRBCrown`，位置取自任務檔的世界座標；`read-lyric-crowns <mission.xml>` 會列出它們。`BrbTubeRide` 也一起收錄：入口範圍是 `Area/Entities` 指向它的 AreaBox，路徑是 `spline_Path` 指定的 `SmoothPath` 控制點，速度是 `fSpeed`（沒寫時 30）；`read-lyric-tubes <mission.xml>` 會列出它們。追逐鏡頭的資料也一起收錄（`Camera`）：開場電影播完後接的 `BRBCamera:RoadCamAdjust` 與 `BRBCamera:SetTether` 是起始鏡頭，同一張 flow graph 裡每個 `ProximityTrigger` 的 `Enter` 接到的 `RoadCamAdjust`（Angle、Pitch、Center、WorldAngle、HoldRoadCam、Straight、TransitionTime）、`SetTether`、`SetScreenCenter`、`FixedCamera`（Enable 收錄 `CameraSource` 的位置、朝向、`FOV` 與 LimitYaw／LimitPitch，Disable 記下要放開的鏡頭名稱）各成一筆。舊的 bundle 沒有這個欄位，要重新 cook 才有。

`cook-lyric-scene` 把關卡的地形筆刷、室內筆刷與任務檔裡帶 `.cgf` 模型的實體寫成一個 GLB。每個節點保留原版的世界矩陣、邊界與圖層；網格附 DDS 漫反射貼圖與原版材質的裁切、透明設定。根節點另外記錄任務檔 `Environment/Lighting` 的太陽方向，以及 TimeOfDay 的太陽、天空與地面顏色乘上各自倍率後的值。找不到的模型或材質會列在標準錯誤輸出。

有了執行包後，可用 Vulkan 離屏繪出某一幀確認畫面，不會開視窗：

```powershell
Boom.Player capture-lyric opening.boomassets 1500 chase.png
```

數字是從追逐開頭起算的 60 Hz 模擬步數。抵達首戰後改用首戰的鏡頭。首戰中可在最後加上 `tails`、`knuckles` 或 `amy`，換成那名角色再拍；追逐只有 Sonic。

要即時遊玩，開一個 Vulkan 視窗：

```powershell
Boom.Player play-lyric opening.boomassets
```

模擬固定 60 Hz，按鍵見 README 的「關卡操作」。追逐路上畫出還沒撿的金環，首戰畫出出場的劍士，各自依移動與否播跑步或待機動畫。首戰中可依序換成 Sonic、Tails、Knuckles、Amy，畫面換成那名角色自己的 Wii U 模型；空中播跳躍、二段跳或 Amy 的三段跳動畫。Esc 或手把 Start 離開，關掉視窗也會結束。畫面左上角顯示目前的金環數，字型是選單用的 Barlow，由上面打包指令最後的 `assets/share.json` 帶進執行包。沒帶字型的執行包仍可遊玩與截圖，只是不畫金環數。執行包裡有 `rol.music.lyrics-tomb.*` 的 WAV 時，會依追逐與首戰的音樂事件切換配樂並依原版循環點重複；沒有就保持安靜。目前影片直接跳過，也還沒有音效。

換關：原版在任務的流程圖裡用 `BRB:Save:LaunchLevel` 換關，參數是目標關卡名與 `SavepointNumber`。`read-lyric-exits <mission.xml>` 列出由區域觸發的換關（`entity:AreaTrigger` 的 Enter 直接接到 LaunchLevel，或中間先播一段 `PlayBinkFMV`），連同觸發它的 AreaBox。由對話或任務流程觸發的換關不在其中。`read-lyric-arrival <mission.xml> <save point>` 印出抵達位置：目標關卡裡 `i__checkpoint_num` 等於該號碼的 `brbCheckpoint`，加上它的 `vector_CheckpointOffset`。

關卡舞台：`cook-lyric-level <level archive> <recipe.json>` 把一整個關卡做成 `LevelStage`（整關的 `terrain.dat`／`indoor.dat` 筆刷碰撞、配方列出的任務幾何、換關出口、所有存檔點的抵達位置；存檔點 0 沒有對應檢查點時用關卡的 `SpawnPoint`）。配方只有 `level` 與 `staticEntities`。`check-lyric-level <stage.json> <save point> <frames>` 從該存檔點站上去、不操作跑指定格數，印出落地位置。關卡舞台格式改成第 2 版（加上金環）後，舊的第 1 版檔案讀取時會被拒收，請用同一個配方重新執行 `cook-lyric-level`。

要把關卡舞台放進執行包，用 `assets/links` 裡的 `rol.level.*.asset.json`（`kind` 是 `level-stage`，來源是該關的 `.wiiu.stream`）。識別字由關卡名轉成小寫、底線換成連字號，例如 `Hub01_ExcavationSite` 是 `rol.level.hub01-excavationsite`；換關出口寫的關卡名用 `LevelStage.AssetId` 就能找到對應的素材。

```powershell
Boom.AssetLinks cook-lyric-level-link opening-links/rol.level.hub01-excavationsite.asset.json $image $discKey $commonKey > opening-imported/rol.level.hub01-excavationsite.json
```

連結版不另外指定任務幾何，跟 `cook-lyric-level` 用空的 `staticEntities` 結果相同。

要在視窗裡走整個關卡，執行包要有起點關卡和要去的關卡各自的 `rol.level.*`（關卡舞台）與 `rol.scene.*`（場景，用 `cook-lyric-scene` 烹製；墓穴沿用 `rol.scene.lyrics-tomb`，其他關卡是 `rol.scene.` 加上同一個關卡識別字，例如 `rol.scene.hub01-excavationsite`），以及四名角色的模型：

```powershell
Boom.Player play-lyric-level level.boomassets Hub01_ExcavationSite 20
Boom.Player capture-lyric-level level.boomassets Hub01_ExcavationSite 20 60 hub.png
```

`play-lyric-level` 從指定的存檔點（省略時是 0）出發，操作與首戰相同。走進出口就載入下一關同號碼的存檔點並換掉場景；換關影片先跳過。金環數會帶進下一關。執行包缺下一關的素材時會報錯結束。`capture-lyric-level` 跑指定的 60 Hz 步數後離屏拍一張，最後加 `run` 會一路按住前進。

換關的觸發鏈：從 LaunchLevel 往回追最多 8 個節點，只經過延遲、單次、任一、淡出、播放影片與播放 sequence 這些傳遞節點，追到 `entity:AreaTrigger` 或 `entity:ProximityTrigger` 的 Enter 為止；路上最靠近換關的影片就是換關前播的影片。由頭目、收集品或故事條件觸發的換關不在其中。`check-lyric-world <stage directory>` 讀一個資料夾裡做好的關卡舞台，逐一檢查每個出口：目標關卡在不在、目標存檔點有沒有抵達位置、出口範圍裡有沒有地面。
