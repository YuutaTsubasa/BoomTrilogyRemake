# 掌機 HUD 圖集幾何

每張 HUD 圖集配有兩份 Asset Link。`texture` 匯出 PNG，`atlas-layout` 匯出畫圖所需的頂點、UV 與三角形索引。兩份配方使用同一個關卡封包及貼圖名稱。公開的 JSON 配方只記錄如何取得這些資料。

| PNG 素材 ID | 幾何素材 ID | 場景根物件 | 取出的網格 |
| --- | --- | --- | --- |
| `sc.hud.portraits` | `sc.hud.portraits.layout` | `STATIC_CharSelect` | Sonic、Tails、Sticks、Knuckles 四個角色剪影 |
| `sc.hud.rings` | `sc.hud.rings.layout` | `STATIC_RingCounter` | HUD 金環圖示 |
| `sc.results.icons` | `sc.results.icons.layout` | `STATIC_ResultsAdvBttm` | 結算頁五個項目、三個徽章及兩個代幣 |

`source` 指向 `/Levels/…/All_Combined.asan.cooked`。`parameters.selector` 指定場景根物件，`parameters.entry` 指定原始 TGA 檔名。本機匯入器走訪該物件及其子物件，只取使用指定漫射貼圖的網格部件。所選範圍內每個符合條件的部件需要有唯一的物件名。Shattered Crystal 八個冒險關卡的三份幾何輸出各自逐位元組相同，因此共用 Seaside Beach 的配方。相同方法也能取得 Fire & Ice 的 `Kodiak01/ZoneA` 金環 HUD。

輸出 JSON 有 `root`、`texture` 和 `meshes`。前兩者分別是原始場景物件和 TGA 檔名。`meshes` 依原始物件名索引，每個值包含三個必備陣列。

| 欄位 | 資料 |
| --- | --- |
| `positions` | 每個頂點在模型本地 XY 平面的位置，使用原始場景單位，Y 軸向上 |
| `texCoords` | 對應每個頂點的 `{x, y}` 貼圖座標，即 U、V，PNG 左上角為 `(0, 0)` |
| `indices` | 從 0 起算的頂點索引，每三個依序構成一個三角形 |

使用 `AtlasLayout.Read(stream).Meshes["STATIC_CharSelectSonic"]` 即可取得 Sonic 剪影。頭像要按原索引繪製並在三角形內插 UV，這樣才能保留旋轉過的部位與不規則邊界。金環與結算圖示皆為長方形，將 UV 最小值和最大值乘以 PNG 寬、高，即可取得像素來源區域。
