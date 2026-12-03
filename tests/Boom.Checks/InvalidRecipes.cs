namespace Boom.Checks;

internal static class InvalidRecipes
{
    public static (string Recipe, string Change, string Reason)[] Cases() =>
    [
        ("rol.icon", """{"version":2}""", "version"),
        ("rol.icon", """{"id":"sc.icon"}""", "id must start"),
        ("rol.icon", """{"id":"rol..icon"}""", "id"),
        ("rol.icon", """{"id":"rol.aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"}""", "exceeds"),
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
        ("fi.campaign.map", """{"source":"/Scripts/Levels/Frontend/Map/LevelParams.xmb"}""", "source"),
        ("sc.campaign.map", """{"format":"xml"}""", "format"),
        ("fi.campaign.levels", """{"parameters":{"selector":"intro"}}""", "selector"),
        ("sc.campaign.levels", """{"game":"rol","id":"rol.campaign.levels"}""", "3DS"),
        ("sc.campaign.levels", """{"kind":"levelIndex"}""", "AssetKind"),
        ("rol.title.i1", """{"parameters":{"selector":"../texture.dds"}}""", "selector"),
        ("fi.title.texture-ba51df7b", """{"parameters":{"selector":"dir/image.tga"}}""", "selector"),
        ("rol.fx.riptide-water-cannon", """{"parameters":{"selector":"fx","entry":"../x.xml"}}""", "entry")
    ];
}
