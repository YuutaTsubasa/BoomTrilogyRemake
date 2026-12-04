# Wii U 檔案表

用 `read-wux IMAGE DISC_KEY ASSET_PATH` 將 SI 檔案寫到標準輸出。指定其他分割區時，使用 `read-wux IMAGE DISC_KEY PARTITION_NAME PARTITION_KEY ASSET_PATH`。此版本支援連續加密的 section 模式 0 與 1。每次最多處理 128 KiB 的密文，輸出只包含所選檔案。讀取器以 section 宣告的邏輯長度及下一段的實體位置檢查讀取範圍。同一個執行緒依序讀取同一份來源，來源串流由建立者關閉。

以 `list-wux IMAGE DISC_KEY` 直接列出本機映像的 SI 檔案表。已有對應分割區金鑰時可執行 `list-wux IMAGE DISC_KEY PARTITION_NAME PARTITION_KEY`。金鑰參數是本機 16 位元組檔案的路徑。

讀取器使用 volume header 的 FST sector 與位元組數定位，將所需密文取整至 AES 區塊後讀取。解析時僅使用標頭宣告的明文長度。每張表的載入上限為 64 MiB。欄位位置也可與 [Cemu 的 volume header 定義](https://github.com/cemu-project/Cemu/blob/main/src/Cafe/Filesystem/FST/FST.cpp) 對照。

用 `dotnet run --project src/Boom.AssetLinks -- list-fst partition.fst` 列出已解密的 Wii U 檔案表。每列依序為 section 編號、檔案在該 section 內的位元組位移、長度及完整路徑，以 tab 分隔。目錄的結束索引決定後續檔案所屬的目錄。

`WudFileTable.Parse` 接受記憶體中的表格。其 `Sections` 提供相對分割區的位元組位移、配置長度、owner 及 hash type，`Files` 保留來源順序及旗標。
