#!/usr/bin/env python3
"""Check the 15 recipes, their sprites under Common/ and both item catalogs."""
import json
from pathlib import Path
import re
import struct
import unittest

ROOT = Path(__file__).resolve().parents[1]
GEAR = ROOT / "Common/Hardmode/ClassAccessories"
LINES = {
    "Watch": ("HearthWatch", "TemperedWatch", "SolarBracer", "CoronaWatch"),
    "Scope": ("BrassScope", "CanopyScope", "PrismLens", "MidnightScope"),
    "Bottle": ("TideBottle", "DewdropBottle", "StarPendant", "MoontideBottle"),
    "Bell": ("ForemanHorn", "GardenBell", "BeaconWick", "MidnightBell"),
}
NAMES = {name for line in LINES.values() for name in line} - {"ForemanHorn"}


def catalog_values(block, key):
    # tML rewrites quoted strings as bare text or triple-quoted multiline text.
    pattern = rf"(?m)^[ \t]*{key}:[ \t]*(?:\s*'''([\s\S]*?)'''[ \t]*$|(.*))"
    for multiline, line in re.findall(pattern, block):
        if line.startswith('"'):
            line = json.loads(line)
        elif line.startswith(("'", "#", "//")):
            line = ""
        yield (multiline or line).strip()


class ClassAccessories(unittest.TestCase):
    def test_upgrade_paths(self):
        source = (GEAR / "ClassAccessories.cs").read_text(encoding="utf-8-sig")
        entries = re.findall(
            r"class (\w+)\(\)\s*:\s*ClassAccessory\(AccessoryLine\.(\w+),\s*(\d+)\)\s*\{([^}]+)\}",
            source,
        )
        self.assertEqual(len(entries), len(NAMES))
        recipes = {}
        for name, family, tier, body in entries:
            self.assertEqual(name, LINES[family][(2, 0, 1, 3)[int(tier)]])
            self.assertIn(".Register()", body)
            ingredients = re.findall(r"\.AddIngredient<(\w+)>\(", body)
            self.assertNotIn("AetherglintBar", ingredients)
            recipes[name] = ingredients
        self.assertEqual(recipes.keys(), NAMES)
        for base, middle, component, final in LINES.values():
            self.assertIn(base, recipes[middle])
            self.assertCountEqual(recipes[final], [middle, component])

    def test_sprites(self):
        sprites = set()
        for name in NAMES:
            data = (GEAR / (name + ".png")).read_bytes()
            self.assertEqual(data[:8], b"\x89PNG\r\n\x1a\n", name)
            self.assertEqual(struct.unpack(">II", data[16:24]), (36, 36), name)
            sprites.add(data)
        self.assertEqual(len(sprites), len(NAMES))

    def test_tooltips(self):
        for lang in ("zh-Hans", "en-US"):
            path = ROOT / "Localization" / lang / "Mods.FracturedRefrain.ClassAccessories.hjson"
            text = path.read_text(encoding="utf-8-sig")
            for name in NAMES:
                blocks = re.findall(rf"\b{name}:\s*\{{([^}}]+)\}}", text)
                self.assertEqual(len(blocks), 1, f"{lang} {name}")
                for key in ("DisplayName", "Tooltip"):
                    values = list(catalog_values(blocks[0], key))
                    self.assertEqual(len(values), 1, f"{lang} {name}.{key}")
                    self.assertTrue(values[0], f"{lang} {name}.{key}")
                if name.endswith("Watch"):
                    reduction = {"HearthWatch": 7, "TemperedWatch": 11, "CoronaWatch": 15}[name]
                    self.assertIn(f"降低 {reduction}%" if lang == "zh-Hans"
                                  else f"{reduction}% damage reduction", blocks[0])


if __name__ == "__main__":
    unittest.main()
