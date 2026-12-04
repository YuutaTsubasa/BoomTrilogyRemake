# C# 型別慣例

Prefer record struct。小型資料若適合按值複製，優先用 `readonly record struct`。需要共享身分或管理生命週期的物件用 `class`。公開專案的 YTS0018 會將 `record`、`sealed record` 和顯式 `record class` 都列為建置錯誤。

從 `record class` 改成 `record struct` 時，檢查呼叫端如何表示「沒有值」。可缺少的值用 `T?`；如果零值也是有效資料，查字典時用 `TryGetValue` 區分缺少的鍵。
