from __future__ import annotations

import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import bundle_packages


class BundlePackagesTests(unittest.TestCase):
    def test_every_part_ships_in_exactly_one_bundle(self):
        owners = bundle_packages.part_owners()
        parts = {path.stem for path in bundle_packages.PARTS.glob("*.json")}
        self.assertEqual(len(parts), len(owners))

    def test_provider_needs_only_the_core_and_keeps_each_part_in_its_folder(self):
        definition = bundle_packages.compose("firebase")
        self.assertEqual({"com.unityarchitect.core": "1.0.0-beta.1"}, definition["dependencies"])
        targets = {mapping["targetDirectory"].split("/")[0] for mapping in definition["contentMappings"]}
        self.assertEqual({"FirebaseIntegration", "AnalyticsFirebase", "RemoteConfigFirebase"}, targets)

    def test_manifest_line_points_at_the_release_tag(self):
        line = bundle_packages.manifest_line("core")
        self.assertIn("?path=/com.unityarchitect.core#upm/core/", line)


if __name__ == "__main__":
    unittest.main()
