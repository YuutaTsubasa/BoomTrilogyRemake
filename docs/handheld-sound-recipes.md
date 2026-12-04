# 掌機拾環與傳送器音效

`sc.sfx.ring` 與 `fi.sfx.ring` 分別從兩款遊戲的 `Global.fsb` 選出 `ring_collect_01`，供拾環時播放。結算專用的音效按畫面與用途命名。進入傳送器播放 `sc.results.sound.shared.enter`，離場播放 `sc.results.sound.shared.exit` 與角色的 `exit` 音效。Tails 的 `exit-voice` 與 `exit-effort` 同時觸發，Knuckles 的 `exit` 使用他自己音源庫中的 `shared_teleporter`。這九份配方的輸出都是 PCM WAV。
