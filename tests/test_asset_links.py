"""Exercise the Release CLI against public recipes and invalid variations."""
import json
from pathlib import Path
import subprocess
import tempfile
import unittest

ROOT = Path(__file__).resolve().parents[1]
APP = ROOT / "src/Boom.AssetLinks/bin/Release/net11.0/Boom.AssetLinks.dll"
RECIPES = ROOT / "assets/links"


def check(directory):
    return subprocess.run(["dotnet", str(APP), str(directory)], capture_output=True, text=True)


class AssetLinkTests(unittest.TestCase):
    def test_public_recipes(self):
        result = check(RECIPES)
        self.assertEqual(result.returncode, 0, result.stderr)

    def test_invalid_recipes(self):
        cases = [
            ("rol.icon", {"version": 2}, "version"),
            ("rol.icon", {"id": "sc.icon"}, "id must start"),
            ("rol.icon", {"id": "rol..icon"}, "id"),
            ("rol.icon", {"id": "rol." + "a" * 97}, "exceeds"),
            ("rol.icon", {"game": "unknown"}, "Game"),
            ("rol.icon", {"kind": 1}, "AssetKind"),
            ("rol.icon", {"source": "/a/../b.tga"}, "source"),
            ("rol.icon", {"format": "xml"}, "format"),
            ("rol.icon", {"parameters": {"scale": 5}}, "scale"),
            ("rol.icon", {"parameters": {"filter": "lanczos"}}, "scale"),
            ("rol.icon", {"parameters": {"scale": 2, "filter": "wrong"}}, "ImageFilter"),
            ("rol.icon", {"parameters": {"unknown": True}}, "unknown"),
            ("rol.icon", {"parameters": None}, "parameters"),
            ("sc.sfx.ring.preview", {"parameters": {"selector": "ring", "kbps": 321}}, "kbps"),
            ("sc.sfx.ring.preview", {"format": "wav"}, "kbps"),
            ("fi.title.camera", {"parameters": {}}, "selector"),
            ("sc.scene.beach", {"source": "/bad.wiiu.stream"}, "source"),
            ("fi.campaign.map", {"source": "/Scripts/Levels/Frontend/Map/LevelParams.xmb"}, "source"),
            ("sc.campaign.map", {"format": "xml"}, "format"),
            ("fi.campaign.levels", {"parameters": {"selector": "intro"}}, "selector"),
            ("sc.campaign.levels", {"game": "rol", "id": "rol.campaign.levels"}, "3DS"),
            ("sc.campaign.levels", {"kind": "levelIndex"}, "AssetKind"),
            ("rol.title.i1", {"parameters": {"selector": "../texture.dds"}}, "selector"),
            ("fi.title.texture-ba51df7b", {"parameters": {"selector": "dir/image.tga"}}, "selector"),
            ("rol.fx.riptide-water-cannon", {"parameters": {"selector": "fx", "entry": "../x.xml"}}, "entry"),
        ]
        for recipe, change, reason in cases:
            with self.subTest(recipe=recipe, change=change), tempfile.TemporaryDirectory() as tmp:
                link = json.loads((RECIPES / (recipe + ".asset.json")).read_text())
                path = Path(tmp, "invalid.asset.json")
                path.write_text(json.dumps(link | change))
                result = check(tmp)
                self.assertEqual(result.returncode, 1)
                self.assertIn(path.name, result.stderr)
                self.assertIn(reason.lower(), result.stderr.lower())

    def test_directory_and_schema(self):
        with tempfile.TemporaryDirectory() as tmp:
            self.assertEqual(check(tmp).returncode, 1)
            path = Path(tmp, "a.asset.json")
            original = (RECIPES / "rol.icon.asset.json").read_text()
            for invalid in ("null", "{}", original.replace('"version":', '"version": 1, "version":')):
                path.write_text(invalid)
                self.assertEqual(check(tmp).returncode, 1, invalid)
            path.write_text(original)
            nested = Path(tmp, "sub")
            nested.mkdir()
            (nested / "b.asset.json").write_text(original)
            result = check(tmp)
            self.assertEqual(result.returncode, 1)
            self.assertIn("b.asset.json", result.stderr)
            self.assertIn("Duplicate asset ID", result.stderr)

    def test_uppercase_extensions(self):
        with tempfile.TemporaryDirectory() as tmp:
            for name in ("rol.title.i1", "fi.title.texture-ba51df7b"):
                link = json.loads((RECIPES / (name + ".asset.json")).read_text())
                link["source"] = link["source"].upper()
                link["parameters"]["selector"] = link["parameters"]["selector"].upper()
                Path(tmp, name + ".asset.json").write_text(json.dumps(link))
            result = check(tmp)
            self.assertEqual(result.returncode, 0, result.stderr)

    def test_reports_all_errors_in_path_order(self):
        with tempfile.TemporaryDirectory() as tmp:
            original = (RECIPES / "rol.icon.asset.json").read_text()
            for name, content in [("c", original), ("b", original), ("a", "{}")]:
                Path(tmp, name + ".asset.json").write_text(content)
            result = check(tmp)
            self.assertEqual(result.returncode, 1)
            lines = result.stderr.splitlines()
            self.assertEqual(len(lines), 2, result.stderr)
            self.assertIn("a.asset.json", lines[0])
            self.assertIn("c.asset.json: Duplicate asset ID", lines[1])


if __name__ == "__main__":
    unittest.main()
