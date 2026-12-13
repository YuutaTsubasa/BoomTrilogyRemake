# Boom Trilogy Remake

本專案使用 C# 與 .NET 11 逐步重製 Sonic Boom 三部曲。第一個可以執行的工具是素材配方檢查器。

## 從原始碼開啟選單

將依 `assets/links` 轉好的素材放進 `private/imported`。在 PowerShell 執行 `./play.ps1`，會先產生專案根目錄的 `boom.local.boomassets`，再用 .NET 11 SDK 建置 Release 並開啟三款遊戲的選檔畫面。打包失敗時會在開啟遊戲前結束。

可用 `-ImportedAssets` 指定轉好的素材目錄，並用 `-AssetRecipes` 指定其中涵蓋的配方目錄。沒有 `private/imported` 時，`./play.ps1` 會讀取專案根目錄現有的 `boom.local.boomassets`，也可以用 `-Bundle` 明確指定現成包。要使用獨立的測試存檔，可加上 `-SaveDirectory '路徑/測試存檔'`。

## 發佈 Windows 與 Linux 版

`./tools/publish.ps1 -RuntimeIdentifier win-x64` 和 `./tools/publish.ps1 -RuntimeIdentifier linux-x64` 沿用上面的素材目錄與配方設定，也接受 `-ImportedAssets`、`-AssetRecipes` 或現成的 `-Bundle`。發佈時會在獨立暫存目錄建包或複製現成包，驗證後將這份 `boom.local.boomassets` 放在播放器旁。可用 `-BundleSha256` 核對預期雜湊。成功後腳本會印出發佈目錄。

## 檢查 Asset Link

匯入 Rise of Lyric 前，可用 `dotnet run --project src/Boom.AssetLinks -- inspect-wux <映像路徑>` 讀取自己 Wii U 映像開頭的產品代碼、邏輯容量與扇區大小。讀取器依 WUX 索引還原扇區順序，可直接跳讀，磁碟上無須產生整份 WUD。此命令只讀標頭與產品代碼，完整遊戲素材的匯入會在後續步驟使用此讀取器。

在專案根目錄執行以下指令，只需要 .NET 11 SDK。

`inspect-wux <映像路徑> <本機 disc key 檔案>` 另外讀取 WUD 分割表，顯示 SI、GM 等分割區的名稱與邏輯位元組位置。金鑰參數為本機的 16 位元組檔案路徑。

每個 WUX 讀取器各自維護讀取位置和索引快取。若要平行匯入多個檔案，每個工作開啟自己的讀取器。

```sh
dotnet run --project src/Boom.AssetLinks -- assets/links
```

工具會遞迴讀取指定目錄中的 `*.asset.json`，檢查 ID 唯一性、遊戲代號、映像內路徑與轉換參數。驗證失敗會印出檔名與原因，並回傳結束碼 1。

範例 `assets/links/rol.icon.asset.json` 指向 Rise of Lyric 映像內的圖示。配方指定轉成 PNG，使用 Lanczos 放大兩倍。這一步驗證配方格式；實際來源檔案與轉換結果要在本機匯入時核對。

標題與選檔貼圖使用具名 ID。Shattered Crystal 的七張貼圖包含 `sc.title.sonic-logo` 與 `sc.title.sonic-logo-taglines`。Fire & Ice 的五張貼圖包含 `fi.title.char-select-blizzard` 與 `fi.title.char-select-fire`。每份配方的 `source` 指定前端封包，`parameters.selector` 指定該封包內的原始貼圖名稱。

Rise of Lyric 使用兩張圖集組合標誌。`rol.title.save-slot-atlas` 也提供存檔卡片，`rol.title.logo-atlas` 提供其餘標誌圖塊。兩款掌機遊戲的 `sc.title.camera`、`fi.title.camera` 則描述各自的標題鏡頭循環。建置分享包時，這些配方都會收錄在 `catalog.json`。

Shattered Crystal 的八個冒險關卡各自收錄下列三張圖集。同一張圖集從八個封包匯出的 PNG 逐位元組相同，因此配方統一從 Seaside Beach 取材。

| 素材 ID | 封包內的貼圖 | 遊戲用途 |
| --- | --- | --- |
| `sc.hud.rings` | `RingSilhouette_C.tga` | HUD 的金環計數圖示 |
| `sc.hud.portraits` | `CharSelect_C.tga` | Sonic、Tails、Knuckles 與 Sticks 的頭像，繪製時依角色網格的 UV 取圖 |
| `sc.results.icons` | `CounterIcons_C.tga` | 結算畫面的 Sonic Badge 與 Token 圖示 |

這三份配方提供圖集的像素。頭像網格的 UV、旋轉與分片方式，以及結算圖示的切圖區域，目前仍由本機遊戲端提供。後續的版面配方會與圖集使用相同的素材 ID 來定位像素。

三款標題音樂都使用 `sample` 配方輸出 WAV。`rol.music.title` 的 selector 是 Wii U 音源庫 `music.acb` 的曲目名 `G00_01_GP_TitleTheme`。`sc.music.title` 和 `fi.music.title` 的 selector 是各自 `/Audio/Music.fev` 的事件名 `Music_Title`，由該事件選出音源庫裡的取樣。分享包只收錄這三份配方，音訊由本機匯入產生。

《Rise of Lyric》Lyric's Tomb 的三首關卡配樂 `rol.music.lyrics-tomb.opening-chase`、`combat-intro`、`discovered-path` 同樣是 `sample` 配方，selector 是 `music_level_01.acb` 的曲目名 `L01_01_GP_OpeningChase`、`L01_03_GP_CombatIntro`、`L01_05_GP_DiscoveredPath`，對應開場關卡資料裡的三個 FMOD 音樂事件。

匯入 `sample` 為 WAV 時，若來源含有循環點，就在 RIFF 的 `smpl` 區塊寫入一段向前無限循環（`type`、`fraction`、`playCount` 均為 0）。起點與終點都是從 0 起算的取樣格，每格包含同一時刻的所有聲道。WAV 的終點**包含**最後一格，因此來源區間 `[start, end)` 要寫成 `start` 與 `end - 1`。Rise of Lyric 標題曲寫入的起訖格為 0 與 3,972,413。

來源沒有循環點時省略 `smpl`。兩款 3DS 的原版標題曲都是單聲道，Shattered Crystal 為 44.1 kHz，Fire & Ice 為 24 kHz。兩首都沒有取樣循環點，標題畫面播放至曲末時從頭重播。

由觸發聲音的事件決定播放一次或重複。兩款 3DS 的拾環音效都帶有 `smpl`，匯入時保留這段資料。每次拾環應從頭播放整份 PCM 一次，包含循環終點之後的尾音。當事件要求重複播放時，播放端才使用 `PcmWave.Loop` 指定的區間；區間為空時重播整段。

C# 匯入器可用 `Boom.Remake.Assets.PcmWaveWriter.Write(destination, sampleRate, channels, samples, loop)` 寫出這種 WAV。`samples` 是依聲道交錯排列的 `short[]`，`loop` 是可省略的 `SampleLoop(start, end)`，其中 `end` 為最後一格的下一格。寫入從串流目前的位置開始，呼叫端負責關閉串流。

掌機 FSB5 音源的 DSP ADPCM 資料可用 `DspAdpcmDecoder.Decode(data, frames, coefficients)` 解成上述 PCM。每個聲道提供 16 個有號預測係數，聲道之間以兩個位元組交錯。呼叫時從該取樣的第一個 DSP 區塊開始，傳入取樣格總數，末尾編碼區塊的填充不計入輸出。

遊戲端可用 `PcmWaveReader.Read(bytes)` 讀回 16 位元 PCM WAV，取得取樣率、聲道數、交錯排列的 PCM 樣本和選用的循環區間。讀取器依 RIFF 區塊長度尋找 `fmt `、`data` 和 `smpl`，可直接讀取 FFmpeg 帶有 `LIST` 中繼資料的檔案。它會檢查檔案長度、每格位元組數和循環範圍。播放端只需要打包後的 WAV，循環終點和寫入器一樣採用半開區間。

每次拾環用 `PcmPlayback.PlayOnce(wave)` 建立獨立播放位置。標題曲用 `PcmPlayback.Repeat(wave)`，第一次從曲首開始，到達循環終點後回到循環起點。播放端呼叫 `Next(maximumFrames)` 取得一段可直接送入音訊佇列的交錯樣本。參數以完整取樣格計算，每次最多讀到當前區段的末端。需要更多格時繼續讀取，直到填滿佇列或收到空區段。空音檔在兩種模式下都會立即結束。

音訊回呼若要一次填滿緩衝區，可呼叫 `Fill(Span<short> destination)`。提供能容納整數格交錯聲道的獨立緩衝區。回傳值是寫入的格數，單次音效播完時會保留緩衝區剩餘內容，循環播放則會自行跨過循環邊界。`Fill` 與 `Next` 使用同一個播放位置。

`assets/links` 收錄各項轉換的範例。sample 的 selector 依音源庫使用事件名或取樣、曲目名稱。camera、hero 與 particle 的 selector 分別是鏡頭、角色或效果名稱。Wii U texture 的 selector 和 particle 的 entry 是封包內的相對路徑，3DS texture 的 selector 則是單一檔名。副檔名比對忽略大小寫，識別字以及配方中的列舉值區分大小寫。

JSON 欄位名稱採用 camelCase，列舉值採用小寫 kebab-case。兩款 3DS 遊戲的 `level-index` 配方指向關卡清單，`campaign-map` 指向各遊戲自己的地圖定義。兩者均指定 JSON 輸出與空的轉換參數。檢查器會核對來源路徑與所選遊戲是否相符。

掌機的可玩角色各有一份 GLB 配方。`sc.model.*` 從 Seaside Beach 取出 Sonic、Tails、Knuckles 與 Sticks，`fi.model.*` 從 Kodiak 第一區取出這四位角色及 Amy。selector 對應封包裡的角色名，例如 `fi.model.amy` 指定 `Amy`。

使用 .NET 11 SDK 執行 `dotnet test -c Release`，即可用 MSTest 建置並逐案測試命令列工具。第一次執行會從 NuGet 還原測試框架。測試讀取公開配方，並在暫存目錄產生錯誤案例。一次檢查多份配方時，工具會依檔案路徑順序列出每份失敗的原因。

## 建置配方分享包

在專案根目錄用同一套 .NET 11 工具執行：

```sh
dotnet run --project src/Boom.AssetLinks -- pack-share assets/links artifacts/boom.boomshare
```

分享包使用 `.boomshare` 副檔名，目前內部採用 ZIP。工具會先驗證所有配方，再把它們依 ID 排序寫入 `catalog.json`。目錄版本為 1，`mode` 為 `share`，`recipes` 保存完整配方。上面的指令只打包配方，`items` 為空陣列。

在相同作業系統與 .NET 版本下，輸入檔改名或移到子目錄後，相同配方仍會建出相同位元組。不同系統的 ZIP 項目可能帶有不同的作業系統與檔案權限資訊。

若要把專案另製的選單文字一起打包，將分享清單加在輸出路徑後面。兩種建置方式都只需要 .NET 11 SDK。

```sh
dotnet run --project src/Boom.AssetLinks -- pack-share assets/links artifacts/boom.boomshare assets/share.json
```

工具讀取清單旁的 `original/` 目錄。用資料夾區分 ID 的每一段，例如 `ui/library.json` 的 ID 是 `ui.library`。每段只能使用小寫英文字母、數字與連字號。每個 ID 只能出現一次，遊戲代號 `rol`、`sc`、`fi` 保留給 ROM 配方。工具會略過隱藏項目、系統檔、`Thumbs.db` 與 `desktop.ini`。

分享清單的 `version` 為 1。`items` 將預計分享的 ID 對應到檔案的 SHA-256。可用 PowerShell 的 `Get-FileHash` 或 Linux 的 `sha256sum` 計算雜湊。Git 會保留 `assets/original/` 中檔案的原始位元組。

分享包與本機包都可原封收錄清單中的自製文字（`.txt`）、字型（`.ttf`）、音訊（`.ogg`）及圖片（`.webp`）。

分享包將核對過的內容寫入 `data/<id>.<format>`，並在 `items` 依 ID 列出格式、位元組數與 SHA-256。檔案內容變動、漏列、缺檔或 ID 衝突都會使建置失敗，保留上一次成功的輸出。從 ROM 匯入素材的步驟留待後續 PR。

收到分享包後，可直接驗證封包：

```sh
dotnet run --project src/Boom.AssetLinks -- verify-share artifacts/boom.boomshare
```

指令只讀取指定的分享包，核對內附配方、ZIP 項目名稱、素材長度與 SHA-256。配方與素材都通過時會印出兩者的數量。雜湊以包內目錄為準；發行者身分與來源檔案另行核對。

打包與驗包使用相同的分享包上限。ZIP 檔案最多 1 GiB，解壓後的目錄與素材合計最多 512 MiB，其中 `catalog.json` 最多 16 MiB，單一素材最多 256 MiB。驗包會先核對長度，再分塊讀取素材。

### 依 ID 讀取素材

取得分享包後，可以依 ID 讀出其中的另製素材。例如下列指令會將選單文字的原始位元組寫到標準輸出，保留編碼與換行：

```sh
dotnet run --no-build -c Release --project src/Boom.AssetLinks -- read-share artifacts/boom.boomshare ui.library > library.json
```

C# 程式也可以用 `using var reader = new ShareBundleReader(path);` 開一次包，再用 `reader.ReadOriginal("ui.library")` 取得 `byte[]`。開包時檢查目錄與所有項目的長度，每次讀取時核對該素材的 SHA-256。ID 只有配方、找不到素材或內容損毀時，命令會以結束碼 1 回報原因到標準錯誤。要核對整包所有素材，請用 `verify-share`。

遊戲端可直接參照 `src/Boom.Assets/Boom.Assets.csproj`。同一個讀取器可供多個執行緒共用，會依序讀取與驗證各項內容。需要預設素材時，可用 `reader.TryReadOriginal(id, out var bytes)`。有效 ID 缺少內容時回傳 `false`，內容損毀或 ID 格式錯誤時會拋出例外。

### 讀取掌機版語系表

`HandheldStringTable.Read(bytes)` 可從記憶體讀取 Shattered Crystal 與 Fire & Ice 的 SSTR 字串表。遊戲的場景資料會以 `$名稱` 指向翻譯文字。呼叫 `table.Resolve(token, fallback)` 可取得對應字串。整個翻譯值若為另一個 `$名稱`，會繼續解析，最多追蹤 32 層。缺少鍵、遇到循環或超過上限時會傳回備用文字。句子中內嵌的按鍵提示會保留給顯示層排版。執行單元測試只需要專案內建的合成資料。

## 關卡操作

關卡可以用鍵盤或 SDL3 手把操作，兩者可同時使用。手把按鈕以在手把上的位置表示，例如「下方」在 Xbox 手把是 A、在 PlayStation 手把是 ×。視窗失去焦點時不接受任何輸入，回到視窗後要重新按下才算數。

| 《Rise of Lyric》 | 鍵盤 | 手把 |
|---|---|---|
| 開場追逐：往畫面左右移動 | A／D | 左搖桿左右、十字鍵左右 |
| 首戰：前後左右移動 | W／A／S／D | 左搖桿、十字鍵 |
| 首戰：轉向 | ←／→ | 右搖桿左右 |
| 跳躍（空中再按一次二段跳，Amy 可三段跳） | 空白鍵 | 下方 |
| Tails 滑翔（下落時按住跳躍，以原版的每秒 2.85 公尺緩降） | 按住空白鍵 | 按住下方 |
| 首戰：換下一名角色（Sonic → Tails → Knuckles → Amy） | Tab | 右肩鍵 |
| 攻擊 | X | 左方 |
| 空中踩踏 | C | 右方 |
| 離開關卡 | Esc | Start／Options |

開場追逐的鏡頭跟原版一樣在 Sonic 前方往回拍，所以左右以畫面為準。Enerbeam、Knuckles 攀牆等首戰之後才用到的操作，等對應的關卡加入時再補上。

## C# 風格診斷編號

素材工具和測試專案都在建置時載入同一套 Analyzer。測試另外編譯一組 C# 範例，逐案核對每個檔案回報的診斷編號。

YTS0001 與 YTS0015 共用具名常值的判斷，允許常數、靜態唯讀欄位、列舉值和 attribute 引數。插值字串中的固定文字也受 YTS0015 檢查。組合已命名值的純插值、例外訊息及主控台診斷文字可以直接使用。

YTS0011 將位元運算子集中在 `Boom.Remake.IO.BitHelper` 的具名方法中，也檢查布林運算式中的 `|`、`&`、`^` 及其複合指定形式。累計布林結果可寫成 `hit = hit || contact`。素材掃描器決定哪些檔案屬性需要略過，再以 `CombineFlags` 組合這些旗標。

YTS0017 檢查巢狀條件運算式。每一層的 `?` 和 `:` 各自放在行首並對齊，內層增加四個空格或一個 tab。單層條件運算式可寫在同一行。

YTS0019 要求區塊陳述式（`if`／`else`、`switch`、`try`、`using`、`lock`、`checked`、獨立的 `{ }`）的右大括號和同一層的下一個陳述式之間空一行。後面接 `else`、`catch`、`finally`、do-while 的 `while`、`)`、`,`、`;` 或另一個 `}` 時不必空行，所以區塊主體的 lambda 寫成 `};` 或 `});` 就好。

YTS0020 限制控制流程最多巢狀三層，對應 Sonar 的 S134。計入 `if`、`switch`、`try`、`using` 區塊、`lock`、`checked`／`unchecked` 和迴圈；`else if` 與緊接的第二個 `using` 不另加一層，lambda 和區域函式從零重算。第四層的陳述式報錯，改法是把內層移到自己的方法。

YTS0022 限制每個方法、建構式與屬性存取子的認知複雜度最多 15，計分照 Sonar 的〈Cognitive Complexity〉白皮書（S3776）：`if`、`switch` 陳述式與運算式、迴圈、`catch`、條件運算式各加 1，再加上目前的巢狀深度；`else`、`else if`、`goto`、對自己的遞迴呼叫，以及每一段由 `&&`、`||` 或模式 `and`、`or` 組成、換了運算子的序列各加 1；括號不影響計分，`a && (b && c)` 和 `a && b && c` 一樣只算 1。`else if` 不加深巢狀；lambda 和區域函式的分數算進外層方法，裡面的結構多一層巢狀。`??`、`?.` 是簡寫，不計分。超過時把一段邏輯移到名稱有意義的私有方法。

除了 YTS 規則，所有專案也載入 [IDisposableAnalyzers](https://github.com/DotNetAnalyzers/IDisposableAnalyzers)（MIT，版本固定在 `Directory.Build.props` 的 `IDisposableAnalyzersVersion`），檢查沒有釋放或重複釋放的 `IDisposable`。誤報用 `[SuppressMessage(…, Justification = "…")]` 寫明原因，不整條關掉。`JsonElement.EnumerateArray()` 接 LINQ 時改用 `Items()`，它會釋放列舉器並回傳陣列。

小型資料若適合按值複製，優先用 `readonly record struct`。需要共享身分或管理生命週期的物件用 `class`。公開專案的 YTS0018 會將 `record`、`sealed record` 和顯式 `record class` 都列為建置錯誤。

YTS0023 要求有主要建構式的 record 把資料全部放在參數列。型別本體宣告的屬性若有對外開放的 `init` 或 `set`，就報錯；呼叫端在 `new` 後面用物件初始設定式指定這類屬性也報錯，即使屬性來自另一個組件。已編譯的組件沒有保留參數列，規則靠編譯器產生的 `Deconstruct` 辨認主要建構式，所以另一個組件的 record 若自己寫了相同簽章的 `Deconstruct`，呼叫端的物件初始設定式不會被抓到；宣告它的專案仍會檢查屬性宣告。有預設值的欄位改成參數列尾端的選用參數，沿用原本的預設值；呼叫端在用預設值的地方不動，值不同時才用具名引數指定，不另寫中途的工廠函式。JSON 屬性改寫成 `[property: JsonIgnore(…)]`，System.Text.Json 對缺少的欄位會套用參數的預設值。允許的寫法有：只有 `get` 的計算屬性、與參數同名並由參數初始化的正規化屬性（例如 `Crowns { get; init; } = Crowns.IsDefault ? [] : Crowns`）、`with` 運算式，只有型別自己能設定的 `private init`／`private set`（含沒寫存取修飾詞的屬性），`static` 屬性，以及沒有 `get`、只把舊 JSON 鍵併入參數的屬性（例如 `CrystalCompletion.LegacyToys`）；呼叫端仍不能用物件初始設定式指定後者。沒有主要建構式的 record（例如 `TrilogyMenu`）不在範圍內：它們由自己的建構式或工廠方法維持狀態，沒有參數列可以收資料，而存檔的 JSON DTO 是 `sealed class`，本來就不是 record。

Analyzer 專案刻意排除自身的診斷，讓乾淨的 checkout 能先編譯規則，再用它檢查素材工具與測試專案。它直接參照 .NET 11 SDK 內的 Roslyn，支援的建置入口是 `dotnet build` 和 `dotnet test`。Visual Studio／Rider 的 IDE 內建診斷仍待驗證。

編譯器用同一組 `YTS` 加四位數字識別專案的風格規則。新增規則沿用下一個可用編號，既有編號與規則的對應保持固定。若沿用較早分支的診斷設定，可依下表更新。

| 目前編號 | 原編號 | 規則（依編號順序） |
| --- | --- | --- |
| YTS0001–YTS0003 | FRR001–FRR003 | 數值常數、原始碼註解、UTF-8 常值 |
| YTS0004–YTS0007 | FRR004–FRR007 | 常數命名、巢狀型別順序、私有方法命名、私有欄位命名 |
| YTS0008–YTS0010 | FRR008–FRR010 | for／foreach、while／do、抑制 while 診斷的 pragma |
| YTS0011–YTS0012 | FRR011–FRR012 | 位元運算、提前返回 |
| YTS0013–YTS0016 | BOOM001–BOOM004 | 單檔 400 行、throw 的條件、未命名常值、提前返回後留白 |
| YTS0017 | | 巢狀條件運算式的換行與縮排 |
| YTS0019 | | 區塊結束後空一行 |
| YTS0020 | | 控制流程巢狀最多三層 |
| YTS0022 | | 方法認知複雜度最多 15 |
| YTS0023 | | record 資料只經主要建構式傳入 |

### 烘焙 Wii U 角色

準備本機抽出的遊戲目錄與可在 PATH 找到的 FFmpeg。下列 PowerShell 7.4+ 指令會依 Sonic 的 Asset Link 讀取關卡和共用封存檔，將網格、材質、骨架及完整動畫庫寫入同一個 GLB。

```powershell
Boom.AssetLinks cook-lyric-hero assets/links/rol.model.sonic.asset.json C:/games/rol-extracted > Sonic.glb
```

將配方檔換成 Tails、Knuckles 或 Amy 的 Asset Link 即可烘焙對應角色。來源目錄下的 `content/Sonic_Crytek` 需保留原始目錄結構。FFmpeg 負責將 DDS 另轉為 GLB 的標準 PNG 圖片，烘焙產物同時保留原始 DDS，遊戲載入 GLB 時只需產物本身。

若來源是本機 WUX，可直接提供映像、光碟金鑰檔與共用金鑰檔。這條指令會在記憶體內讀取配方所需的封存檔。

```powershell
Boom.AssetLinks cook-lyric-hero assets/links/rol.model.sonic.asset.json "C:/games/Rise of Lyric.wux" "C:/games/Rise of Lyric.disckey" C:/games/wiiu-common.key > Sonic.glb
```

墳墓首戰的劍士使用 `rol.model.commando-swordsman.asset.json`。以 `cook-lyric-character` 取代 `cook-lyric-hero`，可用同樣的 WUX 或來源目錄將劍士的網格、材質與戰鬥動畫寫成 GLB。

執行時用 `LyricHeroAsset.Read(name, glb)` 讀回角色，再交給 `new LyricSkinnedPose(rig)`。`Pose(clip, seconds)` 依動畫名稱（不含路徑與副檔名，例如 `run_fast`）在 CPU 上算出蒙皮後的頂點位置與法線，預設循環播放，`loop: false` 會停在最後一格。根骨骼的位移固定在原地，角色的移動交給模擬。找不到的動畫回傳綁定姿勢。
