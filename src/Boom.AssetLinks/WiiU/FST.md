# Wii U 檔案表

用 `dotnet run --project src/Boom.AssetLinks -- list-fst partition.fst` 列出已解密的 Wii U 檔案表。每列依序為 section 編號、檔案在該 section 內的位元組位移、長度及完整路徑，以 tab 分隔。目錄的結束索引決定後續檔案所屬的目錄。

`WudFileTable.Parse` 接受記憶體中的表格。其 `Sections` 提供相對分割區的位元組位移、配置長度、owner 及 hash type，`Files` 保留來源順序及旗標。
