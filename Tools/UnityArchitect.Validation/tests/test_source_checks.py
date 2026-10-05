from __future__ import annotations

import importlib.util
import contextlib
import io
import json
import sys
import tempfile
import unittest
import uuid
from pathlib import Path
from unittest.mock import patch

TOOL = Path(__file__).resolve().parents[1] / 'check_source.py'
spec = importlib.util.spec_from_file_location('source_checks', TOOL)
checks = importlib.util.module_from_spec(spec)
spec.loader.exec_module(checks)


class SourceChecksTests(unittest.TestCase):
    def setUp(self) -> None:
        self.temporary = tempfile.TemporaryDirectory()
        self.addCleanup(self.temporary.cleanup)
        self.root = Path(self.temporary.name)
        for directory in ('Assets/Game', 'ProjectSettings', 'Packages', '.agents'):
            (self.root / directory).mkdir(parents=True)
        self.meta(self.root / 'Assets/Game')
        self.core = self.assembly('UnityArchitect.Core', [])
        self.game = self.assembly('UnityArchitect.Game', ['UnityArchitect.Core'])
        self.profile = self.root / '.agents/unity-architecture.json'
        self.profile.write_text(json.dumps({'schemaVersion': 1,
            'assemblyLayers': ['UnityArchitect.Core', 'UnityArchitect.Game']}))

    def meta(self, path: Path, guid: str | None = None) -> Path:
        meta = Path(str(path) + '.meta')
        meta.write_text(f'fileFormatVersion: 2\nguid: {guid or uuid.uuid4().hex}\n')
        return meta

    def assembly(self, name: str, references: object) -> Path:
        path = self.root / 'Assets/Game' / (name + '.asmdef')
        path.write_text(json.dumps({'name': name, 'references': references}))
        self.meta(path)
        return path

    def errors(self) -> str:
        return '\n'.join(checks.inspect_source(self.root)['errors'])

    def test_clean_source_does_not_claim_compilation(self) -> None:
        report = checks.inspect_source(self.root)
        self.assertEqual(report['errors'], [])
        self.assertEqual(report['assemblyInventory']['declaredCount'], 2)
        self.assertIsNone(report['assemblyInventory']['compiledCount'])
        self.assertFalse(report['compiledEvidenceVerified'])
        self.assertFalse((self.root / 'Library').exists())

    def test_dangling_owned_reference_is_rejected(self) -> None:
        self.assembly('UnityArchitect.Game', ['UnityArchitect.Missing'])
        self.assertIn('UnityArchitect.Game -> UnityArchitect.Missing', self.errors())

    def test_unresolved_guid_is_rejected(self) -> None:
        self.assembly('UnityArchitect.Game', ['GUID:' + 'f' * 32])
        self.assertIn('unresolved assembly reference', self.errors())

    def test_malformed_reference_list_is_rejected(self) -> None:
        self.assembly('UnityArchitect.Game', 'UnityArchitect.Core')
        self.assertIn('references must be', self.errors())

    def test_dependency_order_is_rejected(self) -> None:
        self.assembly('UnityArchitect.Core', ['UnityArchitect.Game'])
        self.assertIn('UnityArchitect.Core -> UnityArchitect.Game', self.errors())

    def test_missing_asset_and_folder_metadata_are_rejected(self) -> None:
        Path(str(self.game) + '.meta').unlink()
        Path(str(self.game.parent) + '.meta').unlink()
        self.assertIn('missing-meta: Assets/Game:', self.errors())
        self.assertIn('missing-meta: Assets/Game/UnityArchitect.Game.asmdef:', self.errors())

    def test_duplicate_guid_with_vendor_asset_is_rejected(self) -> None:
        vendor = self.root / 'Assets/Vendor.txt'
        vendor.write_text('fixture')
        guid = 'a' * 32
        self.meta(self.game, guid)
        self.meta(vendor, guid)
        self.assertIn('duplicate-observed-guid', self.errors())

    def test_bad_and_missing_profiles_are_rejected(self) -> None:
        for content in ('{', '[]', '{"schemaVersion": 2}',
                        '{"schemaVersion":1,"assemblyLayers":["X","X"]}'):
            with self.subTest(content=content):
                self.profile.write_text(content)
                self.assertIn('Architecture source/profile:', self.errors())
        self.profile.unlink()
        self.assertIn('Architecture profile is missing', self.errors())

    def test_missing_and_unknown_profile_layers_are_rejected(self) -> None:
        self.profile.write_text(json.dumps({'schemaVersion': 1,
            'assemblyLayers': ['UnityArchitect.Core', 'UnityArchitect.Removed']}))
        self.assertIn('missing layers for: UnityArchitect.Game', self.errors())
        self.assertIn('contains unknown assemblies: UnityArchitect.Removed', self.errors())

    def test_child_failure_does_not_skip_following_command(self) -> None:
        marker = self.root / 'ran.txt'
        commands = [('failure', [sys.executable, '-c', 'raise SystemExit(7)']),
                    ('following', [sys.executable, '-c',
                     'from pathlib import Path; Path("ran.txt").write_text("ran")'])]
        self.assertEqual(checks.run_children(self.root, commands), ['failure: exited 7'])
        self.assertEqual(marker.read_text(), 'ran')

    def test_missing_child_executable_fails(self) -> None:
        result = checks.run_children(self.root, [('missing', [str(self.root / 'missing')])])
        self.assertEqual(len(result), 1)
        self.assertTrue(result[0].startswith('missing:'))

    def test_entrypoint_fails_for_source_or_child_failure(self) -> None:
        with contextlib.redirect_stdout(io.StringIO()), \
             patch.object(checks, 'run_children', return_value=[]):
            self.assertEqual(checks.main(['--repository', str(self.root)]), 0)
            self.profile.unlink()
            self.assertEqual(checks.main(['--repository', str(self.root)]), 1)
        with contextlib.redirect_stdout(io.StringIO()), \
             patch.object(checks, 'inspect_source', return_value={'errors': []}), \
             patch.object(checks, 'run_children', return_value=['child: exited 1']):
            self.assertEqual(checks.main(['--repository', str(self.root)]), 1)


if __name__ == '__main__':
    unittest.main()
