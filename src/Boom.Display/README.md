# SDL3 工作視窗

`PlayWindow` 在遊戲主執行緒建立可調整大小的 SDL3 視窗。標題、影片和關卡切換時沿用同一個實例，因此會保留玩家設定的視窗大小與 SDL window ID。

在主執行緒用 `Render(title, draw)` 為目前畫面取得 SDL renderer。傳入的 renderer 僅在回呼期間有效，離開回呼（包含丟出例外）便會釋放。需要不同繪圖後端的畫面，可在兩次回呼之間借用 `Handle`，並在交回控制前釋放後端資源。遊戲結束時由建立視窗的一方呼叫 `Dispose`。

可執行 `dotnet test --project tests/Boom.Display.Checks -c Release`，以 SDL 的 dummy 驅動重播調整大小與更換畫面的流程。
