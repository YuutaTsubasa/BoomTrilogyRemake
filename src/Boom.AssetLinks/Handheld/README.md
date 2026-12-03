# 依配方匯入 3DS 素材

`import-cci` 接受一份卡匣、一份 Asset Link 及輸出目錄，會以配方 ID 命名輸出檔。匯入器與配方檢查指令共用同一套 JSON 驗證。工具可從兩款掌機的 ASAN 關卡封包找出具名 TGA 紋理，或從 FSB、FEV 選出音效和音樂。

```sh
dotnet run --no-build -c Release --project src/Boom.AssetLinks -- import-cci "Fire and Ice.cci" assets/links/fi.title.sonic-logo.asset.json artifacts/imported
dotnet run --no-build -c Release --project src/Boom.AssetLinks -- import-cci "Shattered Crystal.cci" assets/links/sc.music.title.asset.json artifacts/imported
```

第一條指令產生 `fi.title.sonic-logo.png`。匯入器會沿 `ASAN → ASDB → TEXR` 比對 `TXRH` 中的原始名稱，再讀該紋理的 `T3DS` 資料。位移都限制於包含它的區段，選取紋理時不必將整個場景、其他紋理或較小的 mip levels 載入記憶體。第二條指令產生 `sc.music.title.wav`。原有的 `import-cci-wav` 指令仍可處理 WAV 配方。

工具在暫存檔完成後才取代舊輸出。錯誤訊息會指出配方、卡匣或輸出目錄，匯入失敗時原有檔案可繼續使用。
