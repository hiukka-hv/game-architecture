from __future__ import annotations

import sys
import json
import tempfile
import unittest
from pathlib import Path
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from audit_package_boundaries import audit, dependency_closure


class PackageBoundaryTests(unittest.TestCase):
    def test_closure_includes_transitive_dependency_and_self(self):
        packages = {"a": {"dependencies": {"b": "1"}},
                    "b": {"dependencies": {"c": "1"}}, "c": {}}
        self.assertEqual({"a", "b", "c"}, dependency_closure("a", packages))

    def test_cycle_terminates_without_hiding_other_dependencies(self):
        packages = {"a": {"dependencies": {"b": "1"}},
                    "b": {"dependencies": {"a": "1", "sdk": "1"}}}
        self.assertEqual({"a", "b", "sdk"}, dependency_closure("a", packages))

    def test_unrelated_package_is_not_available(self):
        self.assertEqual({"a"}, dependency_closure("a", {"a": {}, "b": {}}))

    def run_audit_fixture(self, reference, include_target, dependencies=None, asset_reference=False,
                          consumer_assets=False):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            catalog = root / "Tools/UnityArchitect.Packaging/packages"
            catalog.mkdir(parents=True)
            for name, refs in (("A", [reference]), ("B", [])):
                folder = root / "Assets/UnityArchitect" / name
                folder.mkdir(parents=True)
                assembly = folder / (name + ".asmdef")
                assembly.write_text(json.dumps({"name": name, "references": refs}))
                Path(str(assembly) + ".meta").write_text("guid: " + ("a" if name == "A" else "b") * 32)
                if name == "A" and asset_reference:
                    (folder / "Example.prefab").write_text("%YAML 1.1\nguid: " + "b" * 32)
                    (folder / "Example.prefab.meta").write_text("guid: " + "c" * 32)
                if name == "A" or include_target:
                    definition = {"name": name, "dependencies": dependencies or {} if name == "A" else {},
                                  "contentMappings": [{"sourceDirectory": str(folder)}]}
                    if name == "A" and consumer_assets:
                        definition["consumerAssets"] = [str(root / "Assets/UnityArchitect/B")]
                    (catalog / (name + ".json")).write_text(json.dumps(definition))

            def validated(_root, _config, definition):
                for mapping in definition["contentMappings"]:
                    mapping["sourceDirectory"] = Path(mapping["sourceDirectory"])
                definition["consumerAssets"] = [Path(folder).resolve() for folder in definition.get("consumerAssets", [])]
                return definition

            with patch("audit_package_boundaries.exporter.validate_definition", side_effect=validated):
                return audit(root)

    def test_exported_reference_to_unmapped_source_blocks(self):
        report = self.run_audit_fixture("B", False)
        self.assertEqual("unmapped-assembly", report["errors"][0]["kind"])

    def test_missing_dependency_edge_blocks_even_when_target_exported(self):
        report = self.run_audit_fixture("B", True)
        self.assertEqual("missing-package-edge", report["errors"][0]["kind"])

    def test_declared_dependency_resolves_guid_reference(self):
        report = self.run_audit_fixture("GUID:" + "b" * 32, True, {"B": "1"})
        self.assertEqual([], report["errors"])
        self.assertEqual([], report["externalReferences"])

    def test_external_sdk_is_reported_not_claimed_verified(self):
        report = self.run_audit_fixture("ExternalSdk", False)
        self.assertEqual([], report["errors"])
        self.assertEqual("ExternalSdk", report["externalReferences"][0]["reference"])

    def test_yaml_reference_to_unmapped_project_asset_blocks(self):
        report = self.run_audit_fixture("ExternalSdk", False, asset_reference=True)
        self.assertEqual("blocked", report["status"])
        self.assertEqual("Assets/UnityArchitect/B/B.asmdef", report["assetReferenceGaps"][0]["target"])

    def test_yaml_reference_to_declared_consumer_asset_passes(self):
        report = self.run_audit_fixture("ExternalSdk", False, asset_reference=True, consumer_assets=True)
        self.assertEqual([], report["assetReferenceGaps"])
        self.assertEqual("source-edges-valid", report["status"])
