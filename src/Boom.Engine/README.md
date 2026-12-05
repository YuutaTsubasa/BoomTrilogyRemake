# 遊戲引擎的狀態更新

`Boom.Engine` 提供三款遊戲共用的 `Simulation<TState,TInput>`。用不可變狀態和集合保存每一格，讓 `Advance(state, input)` 能從任一存檔算出下一格並保留傳入的狀態。遊戲迴圈在自己的執行緒呼叫 `Step(input)`。基底類別先更新 `State`，再同步通知 `Changed` 的訂閱者，靜止的 tick 也會送出一次通知。訂閱端應在回呼中完成觀察，將新的輸入留到下一個 tick。

場景可用 `using var scene = simulation.Observe(screen + audio + checkpoint);` 同時訂閱多個回呼。一次通知會依登錄順序呼叫各回呼，即使畫面或音效回呼失敗，後面的檢查點仍有機會儲存已提交的狀態。通知結束後，單一例外會保留原本的堆疊，多個例外會依發生順序放進 `AggregateException`。若在通知途中釋放 `scene`，該訂閱尚未執行的回呼會略過，其他訂閱照常收到通知。

## Rise of Lyric 跑道

遊戲視窗收到非重複的 SDL 跳躍鍵按下事件後，將 `ChaseInput.Jump` 設為 true，交給下一個模擬 tick 一次，隨即清除。一直按住跳躍鍵會維持 false，直到放開後再次按下。製作輸入回放時，每次按下也只送出一格 true。

開場追逐以跑道上的行進距離定位角色。將各節點的位置、前後 Bézier 控制點與傾斜角（度）交給 `RoadPath`，即可用 `At(distance)` 取出位置及前、上、右三個方向，並沿右方位移來換線。控制點採用與節點相同的座標系。距離在跑道範圍外時取最近的端點。

用 `Boom.AssetLinks read-lyric-road <mission.xml> "<road name>" > road.json` 從本機解出的任務 XML 匯出一條開場跑道。指令選取名稱相符的唯一 `Road` 物件，保留原始點位、控制把手與傾斜角，並將全寬換成角色換線用的半寬。執行時呼叫 `RoadDefinition.Read(stream)` 讀取 JSON，即可取得跑道的 `Path` 與 `HalfWidth`。匯出的關卡資料留在本機。

`new RoadChase(road)` 從跑道起點開始，也可以傳入 `ChaseRide` 接續途中存檔。每秒呼叫 60 次 `Step(new ChaseInput(side, jump))`，其中 `side` 從 −1 到 1，`jump` 表示這一格的跳躍輸入。用 `Feet` 取得角色在傾斜路面上的世界座標，`Frame` 提供相機與角色方向。抵達跑道末端時 `Finished` 變成 true，保留最後狀態供關卡接手。

新存檔的開場可用 `Boom.AssetLinks read-lyric-opening <mission.xml> > opening.json` 匯出。工具從出生點所在區域沿著 GameReady、開場影片結束和傳送節點找出目的地，再選出該處觸發的跑道。遊戲讀取 `ChaseOpening.Read(stream)`，播放 `Movie` 指定的影片。影片結束後播放 `Music` 指定的音樂（若有），以 `Road` 識別載入跑道，呼叫 `BeginChase(road)` 後就能從原版指定的位置接受第一格玩家輸入。

兩個匯入指令也可以直接讀取光碟裡含有 `pbxml` 簽名的二進位任務。以下範例在支援二進位重新導向的 shell 中，以提供 `read-wux` 與 `read-cry` 的素材工具匯出原始項目，再產生開場與跑道 JSON。

在 Windows 的 Git Bash 上，執行第一行時於指令前加上 `MSYS_NO_PATHCONV=1`，讓 `/content/...` 以映像內的原始路徑傳給工具。

```powershell
Boom.AssetLinks read-wux <image> <disc-key-file> <common-key-file> /content/Sonic_Crytek/Levels/level01_lyricstomb.wiiu.stream > tomb.stream
Boom.AssetLinks read-cry tomb.stream levels/level01_lyricstomb/mission_mission0.xml > mission.pbxml
Boom.AssetLinks read-lyric-opening mission.pbxml > opening.json
Boom.AssetLinks read-lyric-road mission.pbxml S01_Road_01 > chase-road.json
```

同一份任務中的 `brbJumpPadRoad` 可以把玩家從跑道彈向連結的目標。以 `read-lyric-launch-pad <mission.xml> <pad name>` 匯出開場使用的強制弧線跳台。每格移動前將跑道上的角色位置交給 `ChaseLaunchPad.Launch(feet)`，碰到觸發範圍時會得到 `ChaseFlight`。用 `At(frame)` 取得從起點（第 0 格）到目標（第 `Frames` 格）的世界座標，抵達後可依目標在下一條跑道上的最近距離接回。

有 `Area` 的跳台採用任務內的 `BoxMin` 和 `BoxMax`。開場彈射圈缺少這兩項時，沿用已驗證實驗版的碰撞盒，平面半徑 2.25 公尺、半深 1 公尺，沿深度再加上角色碰撞半徑 0.34 公尺。這三個數值來自重製版的互動與地面碰撞實作。

## 開場操作回放

彈射圈將角色送到它連結的固定目標。落地時對齊第二條跑道離目標最近的取樣點並將橫移歸零，玩家從跑道中央重新換線。

`OpeningChase` 使用開場、第一條跑道、彈射圈與落地跑道四份素材。呼叫 `Step(input)` 會依角色當前位置處理走跑、起跳與落地，用 `Feet` 與 `Changed` 可取得角色位置與狀態更新。`ChaseSegment.Write(stream)` 能在跑道上或飛行中存檔；將 `ChaseSegment.Read(stream)` 的結果傳入建構子即可接續。

命令列工具 `Boom.Replay` 使用同一個引擎，從 JSON 載入每段輸入持續的格數、左右軸與跳躍。以下回放前 12 格向右，接著放開方向，第 31 格跳躍，最後維持中立輸入 3,604 格。只需匯出的 JSON 即可重跑。

```json
[
  {"ticks":12,"side":1,"jump":false},
  {"ticks":18,"side":0,"jump":false},
  {"ticks":1,"side":0,"jump":true},
  {"ticks":3604,"side":0,"jump":false}
]
```

```powershell
Boom.AssetLinks read-lyric-launch-pad mission.pbxml brbJumpPadRoad_01 > launch.json
Boom.AssetLinks read-lyric-road mission.pbxml S01_Road_02 > landing-road.json
Boom.Replay run-chase opening.json chase-road.json launch.json landing-road.json inputs.json > save.json
Boom.Replay run-chase opening.json chase-road.json launch.json landing-road.json next-inputs.json save.json > next-save.json
```

開場最後一段影片的 `Time:FrameDelay` 節點沒有指定 `delay`，實際於進入觸發區的下一格播放。若節點有明示 `delay`，匯入器沿用實驗版的秒數規則，在 60 Hz 下向上取整且至少等一格。開場的原版資料可驗證前者，明示秒數目前以合成測試覆蓋。

追逐過程中的影片由關卡的空間觸發區啟動。`read-lyric-chase-film <mission.pbxml> <movie name>` 將對應的區域、延遲與完播後的音樂匯出。執行時以 `ChaseFilmCue.Read(stream)` 載入，將每格移動前後的世界座標交給 `Enter(before, after, tick)`。玩家進入區域時會取得應播放的 tick；一直留在區域內時不會重複觸發。

`ChaseStory` 由第一段影片開始。玩家觀看影片時暫停角色模擬，播放器完播後呼叫 `FinishMovie(movieName)`。第二段途中影片會回到原位置，最後一段影片則依關卡的淡出訊號把當前角色移到戰鬥場地。抵達後從 `Arrival` 取得角色、位置與朝向，從 `State.Music` 取得音樂。存讀 `ChaseStoryState` 會保留待播放影片與事件排程。

```powershell
Boom.AssetLinks read-lyric-chase-film mission.pbxml L01-01b > middle.json
Boom.AssetLinks read-lyric-chase-film mission.pbxml L01-01c > ending.json
Boom.Replay run-chase-story opening.json chase-road.json launch.json landing-road.json middle.json ending.json inputs.json > story-save.json
```

命令列回放會在下一個輸入 tick 前對待播影片送出完播事件。上述 3,635 格的操作停在最後一段影片，接著以一格中立輸入及 `story-save.json` 再執行一次即可抵達戰鬥場地。

開場金環位於 `S01_Design` 和 `S01_Collectibles` 兩個圖層。用 `Boom.AssetLinks read-lyric-rings mission.pbxml S01_Design S01_Collectibles > rings.json` 匯出可見且可收集的靜態金環。在 `run-chase-story` 指令末尾加上 `--rings rings.json` 即可記錄每次拾取。金環以任務內的名稱保存；舊的劇情存檔從空集合開始。

## 第一個戰鬥場地

`Boom.AssetLinks read-lyric-arena mission.pbxml L01-01c > arena.json` 從淡出後的計時與啟動事件找出第一批敵人。每個敵人保有生成控制器、生成點、同點序號、類型、位置、朝向、波次與個別出場延遲。抵達場地後，將經過的模擬格數傳給 `ArenaSpawnPlan.Activate(elapsedTicks)`，可以取得當格啟動的控制器所屬敵人。

`Boom.AssetLinks read-lyric-battle mission.pbxml L01-01c > battle.json` 另外讀取增援、清場後的延遲、影片及後續配樂。從角色抵達場地後的第一個模擬格開始，將該格實際擊敗的敵人 ID 傳給 `ArenaBattle.Step`。第一批全滅時，回傳的 `Spawned` 會包含增援。擊敗增援後，等原版計時器到期才會收到 `Movie`。影片播完後呼叫 `FinishMovie` 即可取得 `Music`。

要遊玩這場戰鬥，用進場時的金環數和上述計畫建立 `ArenaFight`。每格先移動角色，再將腳底世界座標、普通攻擊輸入、重擊落地狀態與 `IArenaTerrain` 傳入 `Step`。場地提供滑動碰撞、地面高度，以及每個生成點允許追擊的範圍。引擎會處理劍士的追擊、擊退、受擊與金環損失，並將清場事件交給任務。繪圖使用 `Visible` 取得當前波次已完成個別生成延遲的敵人。零環受傷時，回傳的 `Respawn` 交由遊戲還原檢查點。

從開場追逐接續遊玩時，用 `ArenaSession.FromChase(story, plan, checkpoints)` 帶入 Sonic 的位置、朝向與金環。每格傳入 `ArenaInput` 的前進、橫移、轉向、跳躍、重擊和攻擊，以及該場地的 `IArenaPlayerTerrain`。引擎會在任務解除輸入鎖後接受操作，支援二段跳、重擊落地與貼牆滑動。`checkpoints` 是關卡的 `LevelCheckpoint` 清單。角色走進某個檢查點的球形或方形範圍，而且它的編號比目前的大時，`session.Checkpoint` 與 `CheckpointHeading` 就改成那個檢查點的重生位置與朝向。掉坑或零環受傷都回到這裡。`crowns` 是關卡的 `LevelCrown` 清單。原版把皇冠登記成 0.6 m 的磁吸球，角色以骨盆關節為中心有 0.9 m 的目標球，兩球重疊（骨盆距皇冠不到 1.5 m）就拿到；拿到的 `s_stat` 會放進 `session.Crowns`。`tubes` 是關卡的 `TubeRide` 清單。角色走進管道的入口範圍就上管（`JumpToEnter` 的管道要上升速度至少 0.1 m/s 才進得去），先以管道速度移向路徑上最近的點，再沿路徑前進；到終點放開，交回重力。乘坐中 `session.Riding` 記著是哪條管道和走了多遠，操作輸入不生效。戰鬥影片與接續音樂由 `session.Fight` 提供。

播放器要從頭玩完開場時，用 `new OpeningRun(stage, saved)` 把兩段接在一起。每格呼叫 `Step(chaseInput, arenaInput)`：追逐階段只讀第一個，抵達後自動換成戰鬥場，只讀第二個。`Movie` 不是空值時模擬暫停，播完呼叫 `FinishMovie()`。`Phase` 依序是 `Chase`、`Arena`、`Cleared`；看完戰鬥結束的影片後進入 `Cleared`：戰鬥不再前進，但角色照樣讀第二個輸入在整個墓穴自由移動，掉進坑裡會回到檢查點。`Music` 和 `Feet` 會依目前階段取自追逐或戰鬥場。從已抵達戰鬥場的 `ChaseStoryState` 讀回時，一開始就在 `Arena` 階段，第一格就讀戰鬥輸入。`check-lyric-opening-bundle` 也透過它跑完整段開場。

`ArenaTerrain` 可直接作為這段場地。將已套用世界變換的碰撞三角形與各生成點的追擊多邊形交給建構子，再用 `Write` 烘焙。遊戲讀回 `ArenaTerrain.Read` 後，就能在本機查詢地面、天花板、牆面和追擊邊界。三角形使用 Z 軸向上的遊戲世界座標，頂點依碰撞面朝向排列。追擊多邊形會自動從最後一點閉合到第一點。

從自己的 Wii U 關卡封裝產生開場戰鬥場地時，執行

```text
Boom.AssetLinks cook-lyric-arena level01_lyricstomb.wiiu.stream assets/cook/rol.opening-arena.json > terrain.json
```

第一個參數也接受已解出的目錄，目錄內保留原版 `levels/` 和 `objects/` 的相對路徑。配方指定進場影片、角色周圍要保留的水平範圍，以及在戰鬥中保持靜止的任務物件。`rol.opening-arena.json` 的範圍是 1280 公尺，涵蓋整個 Lyric's Tomb（約 21 萬個三角形），戰鬥後才能繼續探索；只烘焙戰鬥場時可以把範圍縮小。工具從任務取得角色出生點與敵人追擊區域名稱，從 `areasmission0.bai` 讀取邊界，再依 `terrain.dat`、可選的 `indoor.dat` 與 CGF 碰撞面重建場地。烘焙完即可用 `terrain.json` 回放。

要從新遊戲重現開場追逐與第一場戰鬥，可使用本機的美版關卡封裝執行

```text
Boom.AssetLinks check-lyric-opening level01_lyricstomb.wiiu.stream assets/cook/rol.opening-arena.json
```

檢查會在記憶體中準備場地、自行產生一般操作，並在影片事件出現時模擬完播。追逐應於第 3,636 格帶著 38 環抵達場地。地面路線與二段跳重擊路線各自從這個狀態出發，應在 493 與 469 格後擊敗七名敵人，各以 18 環進入 `L01-10`。這些格數是本機可玩實驗版的比對基準。

已抵達場地的追逐存檔可直接接入戰鬥回放：

```text
Boom.Replay run-arena arrived-story.json ending.json battle.json terrain.json inputs.json
```

操作檔是 JSON 陣列，例如 `[{"ticks":12,"forward":1,"side":0,"turn":0,"attack":true}]`。每段必填持續格數與三個方向軸，`jump`、`slam`、`attack` 預設為假。每一格都會套用該段完整輸入，所以一次按下跳躍鍵要寫成 `ticks: 1` 的單格 `jump: true`，接著在鬆開時使用 `jump: false`。再次按下才能觸發二段跳。命令輸出角色位置、持環、存活敵數與過場狀態。打完時會模擬影片完播，輸出片名與下一首配樂。

Knuckles 會攀牆：地形三角形的 `Climbable` 標記來自原版材質的 SurfaceType `mat_brb_climbable`。Knuckles 朝牆推（偏離牆的法線不超過 60°），從腳上 0.75 m 往前 0.6 m 的射線打到可攀爬牆面就抓住，`player.Climbing` 記著抓的點與牆面法線。攀爬時前後推是上下（2.59 m/s）、左右推是橫移（3.0 m/s），速度取自原版攀爬動畫的根位移；往上爬到牆頂會翻上去，往下爬碰到地面就放開，跳躍則離開牆面。

`LevelRoam(stage, savepoint)` 讓角色在任一關卡的 `LevelStage` 裡自由移動：從該存檔點出發，掉坑回到抵達點，走進出口範圍時 `Step` 回傳那個 `LevelExit`（目標關卡、存檔點號碼、過場影片），之後不再移動，由呼叫端載入下一關。

`WorldTravel(load, level, savepoint)` 串起關卡：目前關卡的 `LevelRoam` 走到出口時，記下出口、要播的影片，並用 `load` 載入目標關卡、站在出口指定的存檔點。影片播完前（`FinishMovie`）不前進。

關卡的 `LevelStage.Rings` 收錄任務檔裡所有可撿、未隱藏的 `brbRing`（同名的金環以 EntityId 區分）。`LevelRoam` 沿用追逐段的撿取距離（腳底 1.8 m）把金環加進手上的數量；數量上限 999,999，照原版 `BRBRingBank::Add_GlobalRings` 的上限。`WorldTravel` 換關時把數量帶進下一關，已撿過的金環在重新載入關卡時重新出現。
