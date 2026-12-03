# 掌機紋理與 PNG

`CtpkTexture.Decode(data)` 讀取單一影像的 CTPK v1 資料，傳回 `RgbaImage`。兩款掌機的前端關卡與 Shattered Crystal 的冒險 HUD 使用 RGBA8、ETC1 及 ETC1A4。解碼器走訪原始 8×8 影像圖塊，將最高解析度的 mip level 寫成由上而下的 RGBA 像素列，保留未預乘的色彩與透明度。

將該影像傳給 `PngImage.Encode(image)` 即可取得 PNG 位元組。本機匯入器負責依配方從遊戲封包找出對應的 CTPK 資料。
