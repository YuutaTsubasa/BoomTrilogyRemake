# SDL3 工作視窗

`PlayWindow` 在遊戲主執行緒建立可調整大小的 SDL3 視窗。標題、影片和關卡切換時沿用同一個實例，因此會保留玩家設定的視窗大小與 SDL window ID。

在主執行緒用 `Render(title, draw)` 為目前畫面取得 SDL renderer。傳入的 renderer 僅在回呼期間有效，離開回呼（包含丟出例外）便會釋放。需要不同繪圖後端的畫面，可在兩次回呼之間借用 `Handle`，並在交回控制前釋放後端資源。遊戲結束時由建立視窗的一方呼叫 `Dispose`。

可執行 `dotnet test --project tests/Boom.Display.Checks -c Release`，以 SDL 的 dummy 驅動重播調整大小與更換畫面的流程。

需要 Vulkan 的畫面可在主執行緒用 `new VulkanDevice(window.Handle)` 接手同一個視窗，再透過 `Present` 把繪圖命令錄到當幀的交換鏈材質。回呼收到的寬高以像素計。視窗最小化時，SDL 可能略過該幀。回呼應在返回前結束已開啟的 render pass。切回 SDL renderer 前先釋放 GPU 資源及 `VulkanDevice`，原來的 `PlayWindow` 可接著使用。離屏繪圖可傳入空視窗指標，透過 `Handle` 建立自己的目標材質。

`SceneGeometry` 收集多個 `CryPart` 網格的頂點與索引，共用同一個頂點陣列的部件只上傳一次，同名貼圖也只建一份。`SceneRenderer` 把它們上傳到 GPU，並以 `VulkanDevice.RenderDepth` 繪製：先畫不透明與裁切部件，再畫不寫入深度的透明部件。視錐外的實例會跳過。`Pose(model, vertices)` 在下一次 `Render` 前換掉一個模型的頂點，供角色動畫使用。DDS 貼圖以 BC1、BC2、BC3 格式直接上傳。`SceneCapture.Rgba` 可在離屏目標上繪製並讀回像素。

著色器原始碼在 `Scene/Shaders`。修改後用 Vulkan SDK 的 `glslc -O mesh.vert -o mesh.vert.spv`（`mesh.frag` 相同）重新編譯，再提交兩個 `.spv` 檔；它們以嵌入資源隨組件發佈。

Linux CI 另外在 Xvfb 虛擬顯示器用 Mesa 軟體 Vulkan 跑視窗交接測試。本機可指定 Mesa 的 `VK_DRIVER_FILES` 和 `BOOM_VULKAN_TEST_VIDEO=x11`，以 `xvfb-run -a dotnet test --project tests/Boom.Display.Checks -c Release` 重跑。設定 `BOOM_VULKAN_TEST_VIDEO` 時也會跑場景繪製檢查：近的面在兩種繪製順序下都蓋住遠的面，換掉頂點後畫面跟著移動。Windows 上可設 `BOOM_VULKAN_TEST_VIDEO=windows` 用本機的 Vulkan 驅動跑，不會開視窗。

關卡進入時以視窗的 `Handle` 建立 `using var pad = new LevelGamepad(window.Handle)`。逐一將 SDL 事件交給 `Handle`。每個模擬步可用 `Pressed` 讀取新按鍵、`Held` 讀取長按、`Axis` 讀取排除死區後的搖桿值。完成該步後呼叫 `FinishStep()`，因此即使兩幀之間按下又放開也能觸發一次。用完先釋放手把，再關閉視窗。

鍵盤用 `new LevelKeyboard(window.Handle)`，同樣把事件交給 `Handle`，以 `Held`、`Pressed` 讀取掃描碼，每步結束呼叫 `FinishStep()`。按住時的自動重複不算新按鍵。視窗失焦會清除按住與尚未消費的按鍵，失焦期間的按鍵不會補算。

同時連接多支手把時，第一支按鍵或推動搖桿超過死區的手把取得控制權，拔除後其他手把可接手。視窗失焦會清除尚未消費的按鍵，失焦期間回傳中立輸入。

`Hud/HudRenderer` 在場景之後於同一張目標貼圖上疊畫 2D 四邊形（alpha 混色、不用深度），座標以像素計、左上為原點。`HudFont` 讀 `ui.font.metrics` 與 `ui.font.barlow` 字圖，依字元間距排出一行字的四邊形。`Hud/Shaders` 的著色器修改後同樣用 `glslc -O` 重新編譯並提交 `.spv`。
