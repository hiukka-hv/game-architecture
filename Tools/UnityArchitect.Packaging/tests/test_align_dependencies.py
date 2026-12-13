from __future__ import annotations

import json
import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from align_dependencies import apply, plan


def package(name: str, version: str, **dependencies: str) -> dict:
    return {"name": name, "version": version, "dependencies": dependencies}


class AlignDependenciesTests(unittest.TestCase):
    def test_current_pins_need_nothing(self):
        definitions = {"a": package("a", "0.1.0-beta.2", b="0.1.0-beta.1"), "b": package("b", "0.1.0-beta.1")}
        self.assertEqual({}, plan(definitions))

    def test_stale_pin_bumps_the_package_and_everything_that_depends_on_it(self):
        definitions = {
            "core": package("core", "0.1.0-beta.3"),
            "mid": package("mid", "0.1.0-beta.1", core="0.1.0-beta.2"),
            "top": package("top", "0.1.0-beta.5", mid="0.1.0-beta.1"),
            "other": package("other", "0.1.0-beta.1", core="0.1.0-beta.3", unity="1.0.0"),
        }
        self.assertEqual({"mid": ("0.1.0-beta.1", "0.1.0-beta.2"), "top": ("0.1.0-beta.5", "0.1.0-beta.6")},
                         plan(definitions))

    def test_apply_writes_new_versions_and_pins_only_for_changed_packages(self):
        definitions = {
            "core": package("core", "0.1.0-beta.3"),
            "mid": package("mid", "0.1.0-beta.1", core="0.1.0-beta.2", unity="1.0.0"),
            "top": package("top", "0.1.0-beta.5", mid="0.1.0-beta.1"),
        }
        with tempfile.TemporaryDirectory() as directory:
            paths = {key: Path(directory) / f"{key}.json" for key in definitions}
            apply(paths, definitions, plan(definitions))
            mid = json.loads(paths["mid"].read_text(encoding="utf-8"))
            top = json.loads(paths["top"].read_text(encoding="utf-8"))
            self.assertFalse(paths["core"].exists())
        self.assertEqual("0.1.0-beta.2", mid["version"])
        self.assertEqual({"core": "0.1.0-beta.3", "unity": "1.0.0"}, mid["dependencies"])
        self.assertEqual({"mid": "0.1.0-beta.2"}, top["dependencies"])


if __name__ == "__main__":
    unittest.main()
