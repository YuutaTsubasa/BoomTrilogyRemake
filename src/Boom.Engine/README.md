# 遊戲引擎的狀態更新

`Boom.Engine` 提供三款遊戲共用的 `Simulation<TState,TInput>`。用不可變狀態和集合保存每一格，讓 `Advance(state, input)` 能從任一存檔算出下一格並保留傳入的狀態。遊戲迴圈在自己的執行緒呼叫 `Step(input)`。基底類別先更新 `State`，再同步通知 `Changed` 的訂閱者，靜止的 tick 也會送出一次通知。訂閱端應在回呼中完成觀察，將新的輸入留到下一個 tick。

場景可用 `using var scene = simulation.Observe(screen + audio + checkpoint);` 同時訂閱多個回呼。一次通知會依登錄順序呼叫各回呼，即使畫面或音效回呼失敗，後面的檢查點仍有機會儲存已提交的狀態。通知結束後，單一例外會保留原本的堆疊，多個例外會依發生順序放進 `AggregateException`。若在通知途中釋放 `scene`，該訂閱尚未執行的回呼會略過，其他訂閱照常收到通知。
