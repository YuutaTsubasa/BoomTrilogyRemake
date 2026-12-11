# 自備平面關卡預覽

## 從自己的卡匣進入 Seaside Beach

在本機選單的配方目錄加入 `sc.level.beach.asset.json` 與 `sc.scene.beach.asset.json`，保留原有選單媒體。以下 PowerShell 範例使用 `$card` 指向已解密的 Shattered Crystal 卡匣、`$links` 指向該組配方、`$imported` 指向已轉檔的本機選單素材目錄。

```powershell
dotnet run -c Release --project src/Boom.AssetLinks -- import-cci $card "$links/sc.level.beach.asset.json" $imported
dotnet run -c Release --project src/Boom.AssetLinks -- import-cci $card "$links/sc.scene.beach.asset.json" $imported
./play.ps1 -AssetRecipes $links -ImportedAssets $imported -SaveDirectory private/beach-test-saves
```

從主選單選 Shattered Crystal 和存檔槽後，播放器會開啟 `sc.level.beach` 與它引用的 `sc.scene.beach`。匯入器從卡匣讀取出生點、碰撞層、金環放置點、傳送器與彈弓的連接、移動參數和結算門檻。X/Y 碰撞邊沿用原始層順序和深度範圍，金環依各自的深度判定拾取。原關的角色能力、機關、寶物和全程通關仍待整合。若包內另放 `play.crystal.start`，會優先使用該自備起始關；命令列明確指定的關卡優先於兩者。

## 自備關卡

播放端可開啟自備的平面關卡定義，並在原視窗顯示碰撞線、角色、可收集區域與終點。準備現有選單素材包和一個測試存檔目錄，執行：

```sh
dotnet run --project src/Boom.Player -c Release -- menu path/to/menu.boomassets path/to/test-saves --planar-stage path/to/stage.json
```

若關卡定義已透過自製素材清單打包進同一份 `.boomassets`，也可以指定素材 ID。關卡及它引用的 GLB 便能隨同一份執行包提供。打包方式見 [本機執行包](local-runtime-assets.md)。

若包內的關卡素材 ID 是 `play.crystal.start`，正常開啟選單並選擇 Shattered Crystal 的存檔時，就會自動讀取這份關卡。以命令列明確指定的關卡優先。

```sh
dotnet run --project src/Boom.Player -c Release -- menu path/to/menu.boomassets path/to/test-saves --planar-stage-asset preview.stage
```

在選單選擇 Shattered Crystal 的存檔。A、D 或手把左搖桿／方向鍵可以移動，空白鍵或手把跳躍按鈕可以跳躍。若關卡提供追蹤目標，使用 `airActions` 的角色在空中再按跳躍可追向最近的目標；其他角色按 X 或手把西側按鈕追蹤。抵達終點後，互動式傳送器需按 E 或手把北側按鈕。通關會把成績寫入選定的欄位，並回到選檔。Esc 或手把 Start 可直接回選檔。

畫面左上角會顯示金環、已拾取的寶物、當前角色與護盾狀態。Vulkan 場景的文字使用執行包內的 `ui.font.metrics` 和 `ui.font.barlow`。

`stage.json` 使用以下欄位。座標的 `y` 軸向上，時間以每秒 60 步計算。

| 欄位 | 格式 |
| --- | --- |
| `version` | 固定為 `1` |
| `spawn` | 腳底座標 `{x, y}` |
| `view` | 鏡頭可用的關卡範圍 `{min, max}`，兩點採用 `{x, y}` |
| `cameraHeight` | 選填。跟隨鏡頭的可視高度，以關卡座標為單位。鏡頭會跟隨角色並受 `view` 限制。省略時維持原本的全景 |
| `sceneAsset` | 選填。素材包內的自備靜態 GLB 資產 ID，使用與關卡相同的座標。指定時以 Vulkan 顯示場景和遊玩標記。省略時顯示原本的碰撞線預覽 |
| `body` | `radius`、`height`、`groundSnap`、`walkableNormal`。選填 `airborneFloorTolerance` 是落下時容許地板高於前一步腳底的距離，預設為 0。Beach01 的出生標記略低於地面，使用原關碰撞容差接地。 |
| `tuning` | `speed`、`acceleration`、`gravity`、`terminalSpeed`、`jumpSpeed` |
| `tuning.airActions` | 選填。原卡 Beach01 的 Sonic 可在空中再跳一次，或按 X／手把西側按鈕向面朝的方向衝刺。搭配 W、S 或手把上下方向可垂直衝刺。水平與垂直次數分別由卡匣參數決定，落地補回。 |
| `goal` | `stageId`、`exit`、`targetRings`、`targetTicks`，其中 `exit` 是角色腳底的 `{min, max}` 範圍。選填 `teleporterDepth` 可指定互動式傳送器的 Z 座標。角色須在該步開始時位於範圍內，深度差小於 9，並按 E 或手把北側按鈕才會通關。省略時維持碰觸出口即通關。 |
| `terrain` | 碰撞線陣列，每項為 `{start, end, normal}`，使用 `{x, y}` |
| `collisionLayers` | 選填。每層提供 `min`、`max`（平面範圍），`minDepth`、`maxDepth`（深度範圍），以及與 `terrain` 同格式的 `edges`。依實際接觸的位置選層，水平牆、地板與天花板都可跨越層的邊界 |
| `collisionDepth` | 使用 `collisionLayers` 時必填。指定角色出生時的碰撞深度。無多層設定時，使用原本的 `terrain` |
| `pickups` | 可收集範圍陣列，每項為 `{min, max}` |
| `pickupDepths` | 卡匣關卡中各金環的 Z 座標，依 `pickups` 的順序排列。角色在該步實際抵達的位置須位於金環範圍內，深度差須小於 9。省略時沿用自備關卡的掃掠拾取規則。 |
| `pickupNodes` | 選填。每個拾取範圍對應的 GLB 節點名稱，依序排列且名稱唯一。場景有對應節點時會使用模型顯示金環，拾取後隱藏它。其餘拾取點沿用平面標記。 |
| `treasures` | 選填。每項提供關卡內唯一的素材識別字串 `id` 和 `bounds`（`{min, max}`）。碰到後會從畫面消失，檢查點可保留本次拾取狀態，完成關卡時寫入該存檔的寶物紀錄。拾取寶物不增加金環數 |
| `shields` | 選填。可拾取的一次性護盾，使用 `{min, max}` 範圍陣列。護盾可擋下一次危險區接觸並保留金環，墜落仍會重生 |
| `damage` | 選填。`hazards` 是 `{min, max}` 陣列，`fallBelow` 是重生高度，`graceTicks` 是受傷後的保護步數 |
| `checkpoints` | 選填。自備關卡的 `{trigger, spawn}` 按陣列順序啟用。原卡旗桿另有 `post`，包含模型名稱 `name`、感應深度 `depth` 及重生深度 `spawnDepth`。角色在同層結束一步且落在 `trigger` 內，即在所選存檔槽記錄該旗桿。每支可依走訪順序啟用一次，重開後從 `spawn` 續玩。 |
| `homing` | 選填。`range` 是鎖定距離，`speed` 是追蹤速度，`rebound` 是命中後的向上速度，`limitTicks` 是追蹤步數上限。`targets` 是 `{min, max}` 陣列 |
| `launchPads` | 選填。每項以 `trigger` 設定接觸範圍（`{min, max}`），並以 `velocity` 設定彈射速度（`{x, y}`，`y` 須大於 0）。角色在該步停於接觸點，下一步沿彈射速度移動，仍受重力和地形影響 |
| `passages` | 選填。通道陣列，每項提供 `entrance` 範圍與 `destination` 座標。站在入口內按 E 或手把北側按鈕可前往指定位置，目的地上的觸發區會照常生效。選填 `requiredActor` 可限制使用角色，未符合時入口為灰色。多層關卡可用 `entranceDepth` 限制入口深度，並用 `destinationDepth` 指定抵達後的深度。省略前者時任何深度可使用，省略後者時保留原深度。檢查點會記住觸發時的深度，重生與續玩會回到該層。設 `useAbility: true` 時，改用 X 或手把西側按鈕啟動 |
| `actors` | 選填。依切換順序排列的角色陣列，每個角色有唯一的 `name`、自己的 `tuning`、選填的 `canHome`（預設為 `true`）和選填的 `glide`。按 Tab 或手把右肩鍵切換 |

`damage.ringDrops` 可選填。`maximum` 限制每次受傷可散落的金環數，`speedRange` 和 `angleDegrees` 的 `x`、`y` 分別為最小和最大值。`delayTicks` 和 `lifetimeTicks` 指定何時可拾回及何時消失。`collectOffset` 相對角色腳底，`reach` 為拾取距離，`radius` 為金環碰撞半徑。散落的金環只可在同一深度拾回。

支援 `glide` 的角色在下降時可按住 X 或手把西側按鈕減緩下落。使用 `gravityScale` 指定大於 0 且最多為 1 的重力倍率，並以 `fallSpeed` 指定大於 0 且不超過該角色 `terminalSpeed` 的下落速度上限。追蹤期間優先執行追蹤，放開按鈕後恢復一般重力。

啟用新檢查點後，選定欄位會記住檢查點、當時的步數、金環進度、已拾取的護盾與當時是否仍持有護盾。重新載入同一份 `stage.json` 時，會從該點續玩。關卡定義變動後會從出生點開始。成功通關會清除本次的續玩檢查點。

將自備的靜態 GLB 與關卡定義對齊時，可以用出生點的鏡頭透過 Vulkan 離屏輸出 PNG。素材包內的場景與 JSON 使用相同的關卡座標。

```sh
dotnet run --project src/Boom.Player -c Release -- capture-static-scene path/to/local.boomassets scene.asset.id output.png --planar-stage path/to/stage.json
```

素材包內若已有關卡定義，可直接用關卡素材 ID 截圖。指令從該定義讀取 `sceneAsset` 和出生點鏡頭，讓截圖與選單遊玩使用同一組資料。

```sh
dotnet run --project src/Boom.Player -c Release -- capture-static-scene path/to/local.boomassets output.png --planar-stage-asset preview.stage
```

### 無畫面通關驗證

用同一份已打包的關卡和逐步輸入執行回放。命令會從出生點開始，使用暫存存檔，在首次通關或用完輸入時停止。

```sh
dotnet run --project src/Boom.Player -c Release -- verify-planar-run path/to/menu.boomassets preview.stage path/to/inputs.json
```

輸入是 JSON 陣列。每段需提供正整數 `ticks`。`horizontal`、`vertical`（-1 到 1，向上為正）和 `abilityHeld` 會維持整段，其餘選填動作 `jump`、`attack`、`switchActor`、`interact` 只在該段第一步觸發。

```json
[
  {"ticks": 20, "horizontal": 1},
  {"ticks": 12, "horizontal": 1, "jump": true},
  {"ticks": 30}
]
```

標準輸出會回報是否通關、步數、金環、寶物、角色、檢查點和最後一步的座標（`x`、`y`）。成功時另附首次接觸終點的 `exitX`、`exitY`，可用來核對高速越過終點或同一步碰到彈射板的情況。成功通關回傳結束碼 0，輸入用完仍未通關回傳 1。
