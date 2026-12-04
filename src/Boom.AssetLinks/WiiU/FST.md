# Wii U 檔案表

Rise of Lyric 可直接使用本機已有的 disc key 與 common key。執行 `list-wux IMAGE DISC_KEY COMMON_KEY` 即可列出主要遊戲分割區；`read-wux IMAGE DISC_KEY COMMON_KEY ASSET_PATH` 讀出該分割區的指定檔案。工具在 SI 分割區中以 title ID 比對出該遊戲的 ticket，於記憶體解開遊戲金鑰。匯入工具可透過 `WudGame.Open` 取得同一個唯讀檔案來源。

用 `read-wux IMAGE DISC_KEY ASSET_PATH` 將 SI 檔案寫到標準輸出。指定其他分割區時，使用 `read-wux IMAGE DISC_KEY PARTITION_NAME PARTITION_KEY ASSET_PATH`。線性 section（模式 0、1）每次最多處理 128 KiB 密文。交錯 section（模式 2）每個 64 KiB 區塊含 1 KiB 雜湊表與 63 KiB 檔案資料。讀取器核對該資料區塊的 H0，僅輸出檔案涵蓋的位元組。傳入的串流可接收已驗證的前段資料；若後段損毀，呼叫端應捨棄這次輸出。讀取器以 section 宣告的邏輯長度及下一段的實體位置檢查讀取範圍。同一個執行緒依序讀取同一份來源，來源串流由建立者關閉。

以 `list-wux IMAGE DISC_KEY` 直接列出本機映像的 SI 檔案表。已有對應分割區金鑰時可執行 `list-wux IMAGE DISC_KEY PARTITION_NAME PARTITION_KEY`。金鑰參數是本機 16 位元組檔案的路徑。

讀取器使用 volume header 的 FST sector 與位元組數定位，將所需密文取整至 AES 區塊後讀取。解析時僅使用標頭宣告的明文長度。每張表的載入上限為 64 MiB。欄位位置也可與 [Cemu 的 volume header 定義](https://github.com/cemu-project/Cemu/blob/main/src/Cafe/Filesystem/FST/FST.cpp) 對照。

用 `dotnet run --project src/Boom.AssetLinks -- list-fst partition.fst` 列出已解密的 Wii U 檔案表。每列依序為 section 編號、檔案在該 section 內的位元組位移、長度及完整路徑，以 tab 分隔。目錄的結束索引決定後續檔案所屬的目錄。

`WudFileTable.Parse` 接受記憶體中的表格。其 `Sections` 提供相對分割區的位元組位移、配置長度、owner 及 hash type，`Files` 保留來源順序及旗標。
