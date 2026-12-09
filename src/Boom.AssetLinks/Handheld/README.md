# 依配方匯入 3DS 素材

`import-cci` 接受一份卡匣、一份 Asset Link 及輸出目錄，會以配方 ID 命名輸出檔。匯入器與配方檢查指令共用同一套 JSON 驗證。工具可從兩款掌機的 ASAN 關卡封包找出具名 TGA 紋理，或從 FSB、FEV 選出音效和音樂。

```sh
dotnet run --no-build -c Release --project src/Boom.AssetLinks -- import-cci "Fire and Ice.cci" assets/links/fi.title.sonic-logo.asset.json artifacts/imported
dotnet run --no-build -c Release --project src/Boom.AssetLinks -- import-cci "Shattered Crystal.cci" assets/links/sc.music.title.asset.json artifacts/imported
```

第一條指令產生 `fi.title.sonic-logo.png`。匯入器會沿 `ASAN → ASDB → TEXR` 比對 `TXRH` 中的原始名稱，再讀該紋理的 `T3DS` 資料。位移都限制於包含它的區段，選取紋理時不必將整個場景、其他紋理或較小的 mip levels 載入記憶體。第二條指令產生 `sc.music.title.wav`。原有的 `import-cci-wav` 指令仍可處理 WAV 配方。

工具在暫存檔完成後才取代舊輸出。錯誤訊息會指出配方、卡匣或輸出目錄，匯入失敗時原有檔案可繼續使用。

## 匯出一般關卡的靜態預覽

3DS 場景配方可用 `parameters.hiddenTranslucentVolumes` 指定要從靜態預覽略過的材質名稱。匯入器只略過名稱相符且標為半透明體積的材質，名稱比對忽略大小寫。Beach01 用這個參數隱藏覆在沙地上的紅色體積。

匯出的 GLB 在節點的 `extras.lightMask` 保留放置項目的有效光照遮罩。放置項目的遮罩為零時，匯入器會查找對應模板的遮罩。場景的 `extras.handheldLights` 收錄帶遮罩的環境光和方向光，方向欄位保存來源前向，環境光使用零向量。

靜態截圖依放置項目的遮罩套用相符的環境光與方向光，每個群組最多支援四盞方向光。預覽會將來源朝光方向轉成著色器使用的光線行進方向，並在線性色彩空間計算照明。沒有相符燈光時沿用預覽的固定照明。未帶光照資料的舊 GLB 也使用這個照明。type 2 光源仍未接入。

在 repo 根目錄執行以下 PowerShell 7.4 以上版本的指令。先把最後兩行的卡匣檔路徑換成自己的檔案。Shattered Crystal 使用 Beach01，Fire & Ice 使用 Kodiak01 Zone A。兩份配方各產生一個 GLB、一個本機 bundle，以及一張 1280×720 的 Vulkan 離屏截圖。

```powershell
if ($PSVersionTable.PSVersion -lt [version]'7.4') {
    throw 'Run the preview workflow in PowerShell 7.4 or later.'
}

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$env:SDL_AUDIO_DRIVER = 'dummy'
$env:SDL_VIDEO_DRIVER = 'offscreen'

dotnet build -c Release src/Boom.AssetLinks
dotnet build -c Release src/Boom.Player

function Export-ScenePreview($card, $id) {
    $root = "artifacts/scene-previews/$id"
    $links = "$root/links"
    New-Item -ItemType Directory -Force -Path $links | Out-Null
    Copy-Item "assets/links/$id.asset.json" "$links/$id.asset.json"

    dotnet run --no-build -c Release --project src/Boom.AssetLinks -- import-cci $card "$links/$id.asset.json" "$root/imported"
    dotnet run --no-build -c Release --project src/Boom.AssetLinks -- pack-local $links "$root/imported" "$root/scene.boomassets"
    dotnet run --no-build -c Release --project src/Boom.AssetLinks -- verify-local "$root/scene.boomassets"
    dotnet run --no-build -c Release --project src/Boom.Player -- capture-static-scene "$root/scene.boomassets" $id "$root/preview.png"
}

Export-ScenePreview 'Shattered Crystal.cci' 'sc.scene.beach'
Export-ScenePreview 'Fire and Ice.cci' 'fi.scene.kodiak01-zone-a'
```

檢查 `verify-local` 是否成功、`preview.png` 是否有場景內容，以及匯入期間是否有未解析放置項目的警告。這條路徑驗證靜態幾何、貼圖和遮擋，完整關卡的遊玩和視覺驗收另行追蹤。卡匣和所有輸出檔留在本機。
