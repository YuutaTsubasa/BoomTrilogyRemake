# FEV 單一音效事件的播放方式

`FevEventProject.Read(name)` 從音效實例讀出播放方式，並透過該實例的 sound definition 找出取樣與宣告的 bank。兩個事件可以用同一個取樣，並各自指定播放一次或持續循環。

用事件的 `Bank` 和 `Sample` 找到對應的 `PcmWave` 後，呼叫 `PcmPlayback.FromEvent(wave, sound.Mode)`。單次播放會讀到尾音，循環播放會回到 WAV 指定的循環起點；沒有循環區段時會從頭重播。

兩款遊戲在 `Global.fev` 的 `RingCollect` 都連到 `ring_collect_01`，其實例 loop mode 是 1。在 `Music.fev` 的 `Music_Title`，實例 loop mode 是 0。這四個事件的 loop count 均為 -1。Shattered Crystal 的 `Music_Credits` 則是一次播放。

目前匯出一次播放與無限循環兩種單實例。遇到有限次數或不同的停止行為會指出該事件，複合事件也需要專門的時間軸播放。既有 `FevMusicProject.Sample` 入口仍然只解析音樂取樣。FEV 對應欄位可交叉參考 [LU-Rebuilt 的音效實例結構](https://github.com/LU-Rebuilt/lu-assets/blob/main/src/fmod/fev/fev_types.h)。
