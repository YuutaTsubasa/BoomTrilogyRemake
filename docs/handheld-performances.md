# 掌機演出素材契約

三種配方都使用版本 1 與 `parameters.selector`。下列欄位名稱區分大小寫。配方檢查器核對路徑、參數與格式。本機匯入時才從所選遊戲的卡匣核對物件、事件和軌道是否存在。

較早的分享包可以繼續使用 `adventure-actor` 及 `teleporter-timeline`。兩個舊名稱保留原有的 Shattered Crystal 角色和傳送台來源限制。

## IGC 角色模型

`igc-actor` 可用於兩款 3DS 遊戲。來源為 `/Levels/IGCCharacters/<資料夾>/All_Combined.asan.cooked`。selector 是英文字母或數字組成的角色名，必須能在場景中找到 `STATIC_<selector>IGC` 及其蒙皮網格。輸出為帶有材質、貼圖與骨架的 GLB。剪輯另存於演出資料。

資料夾名稱可與角色名不同。例如 Fire & Ice 的 `Amy_Map` 封包使用 selector `Amy`。Shattered Crystal 的 `Shadow` 封包使用 `Shadow`。

## Director 粒子時序

`particle-timeline` 從兩款 3DS 遊戲的 `/Scripts/…/Director.xmb` 讀取具名事件。selector 可包含英文字母、數字及底線。輸出涵蓋在事件內建立、掛到事件擁有者 `This`、以固定速率開始並停止發射的粒子。其他物件的可見性、既有特效的控制及音效由各自的播放邏輯處理。

輸出 JSON 必須有非空的 `emitters` 陣列。每個元素均有下列欄位。

| 欄位 | 型別與單位 |
| --- | --- |
| `particle` | 原始粒子定義名稱 |
| `origin` | 相對於擁有者的 `{x, y, z}` 位移，使用遊戲場景單位 |
| `start`、`stop` | 從事件起點算起的秒數，發射區間為 `[start, stop)` |
| `rate` | 區間內每秒發射的粒子數 |

Shattered Crystal 的結算配方選擇 `TeleporterA` 的 `OnEndLevelTeleport`。同一轉換也能讀取 Shattered Crystal 敵人 MorTar 的 `MorTar_Destroy` 與 Fire & Ice 敵人 ChargerA 的 `ChargerA_Attack_Collide`。

## Shattered Crystal 結算演出

`adventure-performance` 整合 Shattered Crystal 冒險關卡的入場、結算循環和離場三階段。selector 為 `Sonic`、`Tails`、`Knuckles` 或 `Sticks`，來源取自同名的 IGC 角色資料夾。本機匯入另讀角色的 Director 顯示事件，以及共用和角色專屬的音效事件。

| 必備欄位 | 內容 |
| --- | --- |
| `hero` | 與模型使用相同的角色名，區分大小寫 |
| `framesPerSecond` | 每秒影格數，原始剪輯為 30 |
| `hideSeconds` | 從離場剪輯開始，到隱藏角色的秒數 |
| `intro`、`results`、`outro` | 各有 `actor` 和 `camera`，兩者的 `frames` 須相等。`results` 段可循環 |
| `sounds` | `enter` 為單一音效，`leave` 為依序列出的離場音效陣列 |

`actor` 有動畫名稱的無號 32 位元雜湊 `id`、剪輯長度 `frames`、骨骼軌道字典 `tracks`，以及可為 null 的 `cameraFov`。`tracks` 使用骨骼名稱雜湊的十進位字串作為鍵。每個值的 `translation`、`rotation` 和 `scale` 描述相對於父骨骼的變換。缺少的通道為 null，播放時沿用綁定姿勢或單位縮放。

`camera` 有剪輯的 `name`、長度 `frames`、與骨骼使用相同通道結構的 `transform` 和可為 null 的 `fieldOfView`。每條非空通道均有等長的 `frames`、`values` 陣列。軌道的 `frames` 是依時間排序、從剪輯起點算起的影格位置。每個值均含 `x, y, z, w`。位移的前三分量是遊戲場景單位，縮放的前三分量是比例，旋轉使用四元數。視野使用 `x`，單位是垂直視角的度數。播放器在位移、縮放與視野關鍵影格間作線性內插，旋轉作球面內插。

每個音效都有 `id`、`bank`、`sample`、`gain`。`id` 是 bundle 中 WAV 的素材 ID，`bank` 和 `sample` 是本機原始來源路徑與取樣名稱，`gain` 是線性振幅倍率。WAV 由對應的 `sample` 配方匯出。播放端可以從 bundle 依 ID 讀取。
