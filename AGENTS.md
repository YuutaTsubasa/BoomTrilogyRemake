# C# 型別慣例

Prefer record struct。新增或修改小型資料型別時，若兩個實例的意義完全由欄位值決定，優先用 `readonly record struct`。例如，一組金環數與目標秒數就適合用值型別表示。需要共享同一個可變實例或類別繼承時，使用 `class` 或 `record class`。

從 `record class` 改成 `record struct` 時，檢查呼叫端如何表示「沒有值」。可缺少的值用 `T?`；如果零值也是有效資料，查字典時用 `TryGetValue` 區分缺少的鍵。
