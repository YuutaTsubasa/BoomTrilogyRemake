# 觸控選單與虛擬搖桿

`Boom.Engine/Touch` 提供 Android（#258）與 iOS（#259）共用的無平台相依觸控輸入狀態機，座標採用 `[0, 1]` 正規化螢幕比例。

- `TouchMenu<T>`：追蹤單一選單點擊手指；手指在區域內按下且放開時仍位於同一區域才觸發動作，移出區域或被 `Cancel`／`Reset` 中斷即取消。
- `TouchPad`：支援多點觸控；右側按鈕區、右側空白區域拖曳鏡頭轉向（`ArenaInput.Turn`）與左側浮動虛擬搖桿可同時操作。建構與 `SetAspectRatio(width / height)` 傳入螢幕長寬比後，搖桿半徑、死區、鏡頭轉向步距與 `TouchCircle` 按鈕半徑皆以畫面高度為單位（在 16:9、16:10、4:3 上維持正圓與等像素距離）。`Pressed` 與單步轉向累積量會保留到呼叫 `FinishStep()`（與 `LevelGamepad`、`LevelKeyboard` 相同），背景切換時呼叫 `Reset()` 清除所有按住、轉向與待處理按鍵。`TouchPadLayout.Landscape` 提供橫向預設配置，`Chase()` 與 `Arena()` 可直接轉出關卡輸入。
