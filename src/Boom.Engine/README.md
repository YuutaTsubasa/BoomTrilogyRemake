# 遊戲引擎的狀態更新

`Boom.Engine` 提供三款遊戲共用的 `Simulation<TState,TInput>`。用不可變狀態和集合保存每一格，讓 `Advance(state, input)` 能從任一存檔算出下一格並保留傳入的狀態。遊戲迴圈在自己的執行緒呼叫 `Step(input)`。基底類別先更新 `State`，再同步通知 `Changed` 的訂閱者，靜止的 tick 也會送出一次通知。訂閱端應在回呼中完成觀察，將新的輸入留到下一個 tick。回呼丟出例外時，狀態已經提交，後續訂閱端會錯過該次通知。
