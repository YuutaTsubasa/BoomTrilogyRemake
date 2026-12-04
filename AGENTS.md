# C# 型別慣例

Prefer record struct。小型資料若適合按值複製，優先用 `readonly record struct`。需要共享身分或管理生命週期的物件用 `class`。公開專案的 YTS0018 會將 `record`、`sealed record` 和顯式 `record class` 都列為建置錯誤。

從 `record class` 改成 `record struct` 時，檢查呼叫端如何表示「沒有值」。可缺少的值用 `T?`；如果零值也是有效資料，查字典時用 `TryGetValue` 區分缺少的鍵。

判斷集合欄位時，檢查複製外層資料後，共用底層集合是否符合呼叫端的預期。例如 `ShareManifest` 交出核准字典供匯入器逐項移除，呼叫端沒有共用外層實例的需求。管理檔案、鎖與釋放時機的 `BundleArchive` 則需要共享同一實例。
