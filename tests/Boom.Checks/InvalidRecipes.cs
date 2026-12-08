namespace Boom.Checks;

public static class InvalidRecipes
{
    private const int MAX_ID_LENGTH = 100, ONE_OVER_LIMIT = 1;
    private const string PREFIX = "rol.";
    private const char SEGMENT_CHARACTER = 'a';
    private static readonly string LONG_ID = PREFIX + new string(SEGMENT_CHARACTER, MAX_ID_LENGTH - PREFIX.Length + ONE_OVER_LIMIT);
    public static IEnumerable<(string Recipe, string Change, string Reason)> Cases => EXAMPLES;

    private static readonly (string Recipe, string Change, string Reason)[] EXAMPLES =
    [
        ("rol.icon", """{"version":2}""", "version"),
        ("sc.movie.intro", """{"parameters":{"selector":"track"}}""", "selector"),
        ("sc.movie.intro", """{"source":"/Movies/MOV01_FireIceIntro.moflex"}""", "opening movie"),
        ("fi.movie.intro", """{"format":"wav"}""", "format"),
        ("sc.movie.intro.captions.en", """{"parameters":{"selector":"../English"}}""", "language"),
        ("sc.movie.intro.captions.en", """{"source":"/Scripts/Movies/MOV01_FireIceIntro.xmb"}""", "opening movie"),
        ("fi.movie.intro.captions.en", """{"format":"wav"}""", "JSON"),
        ("sc.sfx.ring.event", """{"parameters":{"selector":"RingCollect","waveId":"fi.sfx.ring"}}""", "waveId"),
        ("sc.sfx.ring.event", """{"parameters":{"selector":"RingCollect","waveId":"sc.sfx.ring.event"}}""", "waveId"),
        ("fi.music.title.event", """{"source":"/Audio/Global.fsb"}""", "Global.fev"),
        ("sc.music.title", """{"parameters":{"waveId":"sc.sfx.ring"}}""", "waveId"),
        ("rol.icon", """{"parameters":{"milliseconds":1000}}""", "milliseconds"),
        ("rol.menu.logo", """{"parameters":{"selector":"title-logo","milliseconds":10}}""", "milliseconds"),
        ("sc.menu.files", """{"parameters":{"selector":"STATIC_Start","milliseconds":-1}}""", "milliseconds"),
        ("fi.menu.logo", """{"parameters":{"selector":"STATIC_TitleHandleEN"}}""", "milliseconds"),
        ("fi.menu.background", """{"source":"/Levels/Frontend/Map/All_Combined.asan.cooked"}""", "source"),
        ("rol.menu.background", """{"format":"wav"}""", "format"),
        ("rol.menu.motion", """{"parameters":{"selector":"title-background","milliseconds":2000}}""", "milliseconds"),
        ("sc.menu.motion", """{"parameters":{"selector":"STATIC_TitleHandleEN"}}""", "selector"),
        ("fi.menu.motion", """{"source":"/Levels/Frontend/Map/All_Combined.asan.cooked"}""", "source"),
        ("fi.menu.motion", """{"format":"png"}""", "format"),
        ("rol.icon", """{"id":"sc.icon"}""", "id must start"),
        ("rol.icon", """{"id":"rol..icon"}""", "id"),
        ("rol.icon", $$"""{"id":"{{LONG_ID}}"}""", "exceeds"),
        ("rol.icon", """{"game":"unknown"}""", "Game"),
        ("rol.icon", """{"kind":1}""", "AssetKind"),
        ("rol.icon", """{"source":"/a/../b.tga"}""", "source"),
        ("rol.icon", """{"format":"xml"}""", "format"),
        ("rol.icon", """{"parameters":{"scale":5}}""", "scale"),
        ("rol.icon", """{"parameters":{"filter":"lanczos"}}""", "scale"),
        ("rol.icon", """{"parameters":{"scale":2,"filter":"wrong"}}""", "ImageFilter"),
        ("rol.icon", """{"parameters":{"unknown":true}}""", "unknown"),
        ("rol.icon", """{"parameters":null}""", "parameters"),
        ("sc.sfx.ring.preview", """{"parameters":{"selector":"ring","kbps":321}}""", "kbps"),
        ("sc.sfx.ring.preview", """{"format":"wav"}""", "kbps"),
        ("fi.title.camera", """{"parameters":{}}""", "selector"),
        ("sc.scene.beach", """{"source":"/bad.wiiu.stream"}""", "source"),
        ("sc.scene.beach", """{"parameters":{"hiddenTranslucentVolumes":["Volume","volume"]}}""", "unique material names"),
        ("sc.scene.beach", """{"parameters":{"hiddenTranslucentVolumes":[null]}}""", "unique material names"),
        ("sc.scene.beach", """{"parameters":{"hiddenTranslucentVolumes":[" "]}}""", "unique material names"),
        ("rol.icon", """{"parameters":{"hiddenTranslucentVolumes":["Volume"]}}""", "3DS scene recipes"),
        ("sc.results.sonic.model", """{"game":"rol","id":"rol.test"}""", "3DS"),
        ("sc.results.sonic.model", """{"parameters":{"selector":"Amy/Map"}}""", "selector"),
        ("sc.results.sonic.model", """{"source":"/Levels/IGCCharacters/Sonic/Subscene/All_Combined.asan.cooked"}""", "source"),
        ("sc.results.sonic.model", """{"format":"json"}""", "format"),
        ("sc.results.sonic.performance", """{"parameters":{"selector":"Tails"}}""", "source"),
        ("sc.results.sonic.performance", """{"format":"glb"}""", "format"),
        ("sc.results.sonic.performance", """{"parameters":{"selector":"Amy"}}""", "selector"),
        ("sc.results.teleporter.timeline", """{"parameters":{"selector":"Main/Start"}}""", "selector"),
        ("sc.results.teleporter.timeline", """{"source":"/Scripts/Other.xmb"}""", "source"),
        ("fi.campaign.map", """{"source":"/Scripts/Levels/Frontend/Map/LevelParams.xmb"}""", "source"),
        ("sc.campaign.map", """{"format":"xml"}""", "format"),
        ("fi.campaign.levels", """{"parameters":{"selector":"intro"}}""", "selector"),
        ("sc.campaign.levels", """{"game":"rol","id":"rol.campaign.levels"}""", "3DS"),
        ("sc.campaign.levels", """{"kind":"levelIndex"}""", "AssetKind"),
        ("rol.title.save-slot-atlas", """{"parameters":{"selector":"../texture.dds"}}""", "selector"),
        ("fi.title.sonic-logo", """{"parameters":{"selector":"dir/image.tga"}}""", "selector"),
        ("rol.fx.riptide-water-cannon", """{"parameters":{"selector":"fx","entry":"../x.xml"}}""", "entry"),
        ("sc.hud.rings.layout", """{"parameters":{"selector":"STATIC_RingCounter"}}""", "entry"),
        ("sc.hud.rings.layout", """{"parameters":{"selector":"bad/path","entry":"file.tga"}}""", "selector"),
        ("sc.hud.rings.layout", """{"parameters":{"selector":"Root","entry":"../file.tga"}}""", "entry"),
        ("sc.hud.rings.layout", """{"format":"glb"}""", "format"),
        ("sc.hud.rings.layout", """{"game":"rol","id":"rol.test"}""", "3DS")
    ];
}
