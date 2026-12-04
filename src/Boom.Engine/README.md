# 遊戲引擎的狀態更新

`Boom.Engine` 提供三款遊戲共用的 `Simulation<TState,TInput>`。用不可變狀態和集合保存每一格，讓 `Advance(state, input)` 能從任一存檔算出下一格並保留傳入的狀態。遊戲迴圈在自己的執行緒呼叫 `Step(input)`。基底類別先更新 `State`，再同步通知 `Changed` 的訂閱者，靜止的 tick 也會送出一次通知。訂閱端應在回呼中完成觀察，將新的輸入留到下一個 tick。回呼丟出例外時，狀態已經提交，後續訂閱端會錯過該次通知。

## Rise of Lyric 跑道

遊戲視窗收到非重複的 SDL 跳躍鍵按下事件後，將 `ChaseInput.Jump` 設為 true，交給下一個模擬 tick 一次，隨即清除。一直按住跳躍鍵會維持 false，直到放開後再次按下。製作輸入回放時，每次按下也只送出一格 true。

開場追逐以跑道上的行進距離定位角色。將各節點的位置、前後 Bézier 控制點與傾斜角（度）交給 `RoadPath`，即可用 `At(distance)` 取出位置及前、上、右三個方向，並沿右方位移來換線。控制點採用與節點相同的座標系。距離在跑道範圍外時取最近的端點。

用 `Boom.AssetLinks read-lyric-road <mission.xml> "<road name>" > road.json` 從本機解出的任務 XML 匯出一條開場跑道。指令選取名稱相符的唯一 `Road` 物件，保留原始點位、控制把手與傾斜角，並將全寬換成角色換線用的半寬。執行時呼叫 `RoadDefinition.Read(stream)` 讀取 JSON，即可取得跑道的 `Path` 與 `HalfWidth`。匯出的關卡資料留在本機。

`new RoadChase(road)` 從跑道起點開始，也可以傳入 `ChaseRide` 接續途中存檔。每秒呼叫 60 次 `Step(new ChaseInput(side, jump))`，其中 `side` 從 −1 到 1，`jump` 表示這一格的跳躍輸入。用 `Feet` 取得角色在傾斜路面上的世界座標，`Frame` 提供相機與角色方向。抵達跑道末端時 `Finished` 變成 true，保留最後狀態供關卡接手。
