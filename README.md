# Boom Trilogy Remake

本專案使用 C# 與 .NET 11 逐步重製 Sonic Boom 三部曲。第一個可以執行的工具是素材配方檢查器。

## 檢查 Asset Link

在專案根目錄執行以下指令，只需要 .NET 11 SDK。

```sh
dotnet run --project src/Boom.AssetLinks -- assets/links
```

工具會遞迴讀取指定目錄中的 `*.asset.json`，檢查 ID 唯一性、遊戲代號、映像內路徑與轉換參數。驗證失敗會印出檔名與原因，並回傳結束碼 1。

範例 `assets/links/rol.icon.asset.json` 指向 Rise of Lyric 映像內的圖示。配方指定轉成 PNG，使用 Lanczos 放大兩倍。這一步驗證配方格式；實際來源檔案與轉換結果要在本機匯入時核對。

`assets/links` 收錄全部七種轉換的範例。sample、camera、hero 與 particle 的 selector 是封包內的曲目、鏡頭、角色或效果名稱。Wii U texture 的 selector 和 particle 的 entry 是封包內的相對路徑，3DS texture 的 selector 則是單一檔名。副檔名比對忽略大小寫，識別字以及配方中的列舉值區分大小寫。

使用 .NET 11 SDK 執行 `dotnet test -c Release`，即可用 MSTest 建置並逐案測試命令列工具。第一次執行會從 NuGet 還原測試框架。測試讀取公開配方，並在暫存目錄產生錯誤案例。一次檢查多份配方時，工具會依檔案路徑順序列出每份失敗的原因。
