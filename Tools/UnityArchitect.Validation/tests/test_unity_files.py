from __future__ import annotations

import importlib.util
import tempfile
import unittest
from pathlib import Path

TOOL = Path(__file__).resolve().parents[1] / 'unity_files.py'
spec = importlib.util.spec_from_file_location('unity_files', TOOL)
unity_files = importlib.util.module_from_spec(spec)
spec.loader.exec_module(unity_files)

FOLDER_META = 'fileFormatVersion: 2\nguid: {guid}\nfolderAsset: yes\n'
FILE_META = 'fileFormatVersion: 2\nguid: {guid}\n'


class UnityFilesTests(unittest.TestCase):
    def setUp(self) -> None:
        temporary = tempfile.TemporaryDirectory()
        self.addCleanup(temporary.cleanup)
        self.root = Path(temporary.name)
        (self.root / 'Assets').mkdir()

    def write(self, path: str, text: str = '') -> None:
        target = self.root / path
        target.parent.mkdir(parents=True, exist_ok=True)
        target.write_text(text, encoding='utf-8')

    def test_a_paired_project_passes(self) -> None:
        self.write('Assets/Game.meta', FOLDER_META.format(guid='1' * 32))
        self.write('Assets/Game/Hud.prefab')
        self.write('Assets/Game/Hud.prefab.meta', FILE_META.format(guid='2' * 32))
        self.assertEqual(unity_files.check(self.root), {'missingMeta': [], 'orphanedMeta': [], 'duplicateGuid': []})

    def test_reports_a_missing_meta_for_a_file_and_a_folder(self) -> None:
        self.write('Assets/Game/Hud.prefab')
        self.assertEqual(unity_files.check(self.root)['missingMeta'], ['Assets/Game', 'Assets/Game/Hud.prefab'])

    def test_reports_a_meta_without_its_asset(self) -> None:
        self.write('Assets/Gone.prefab.meta', FILE_META.format(guid='3' * 32))
        self.assertEqual(unity_files.check(self.root)['orphanedMeta'], ['Assets/Gone.prefab.meta'])

    def test_reports_a_guid_used_twice(self) -> None:
        for name in ('A.asset', 'B.asset'):
            self.write(f'Assets/{name}')
            self.write(f'Assets/{name}.meta', FILE_META.format(guid='4' * 32))
        self.assertEqual(unity_files.check(self.root)['duplicateGuid'],
                         [{'guid': '4' * 32, 'metas': ['Assets/A.asset.meta', 'Assets/B.asset.meta']}])

    def test_skips_hidden_names_and_folders_imported_as_one_asset(self) -> None:
        self.write('Assets/.DS_Store')
        self.write('Assets/Backup~/Old.prefab')
        self.write('Assets/Plugin.androidlib.meta', FILE_META.format(guid='5' * 32))
        self.write('Assets/Plugin.androidlib/AndroidManifest.xml')
        self.assertEqual(unity_files.check(self.root), {'missingMeta': [], 'orphanedMeta': [], 'duplicateGuid': []})


if __name__ == '__main__':
    unittest.main()
