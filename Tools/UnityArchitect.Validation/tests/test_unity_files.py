from __future__ import annotations

import hashlib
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
SPRITE_META = 'fileFormatVersion: 2\nguid: {guid}\nTextureImporter:\n  textureType: 8\n'
ATLAS = 'SpriteAtlasAsset:\n  m_MasterAtlas: {{fileID: 0}}\n  m_ImporterData:\n    packables:\n    - {{fileID: 102900000, guid: {guid}, type: 3}}\n'
PASSED = {'missingMeta': [], 'orphanedMeta': [], 'duplicateGuid': [], 'unpackedSprite': []}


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
        self.assertEqual(unity_files.check(self.root), PASSED)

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
        self.assertEqual(unity_files.check(self.root), PASSED)

    def write_asset(self, path: str, meta: str, guid: str, text: str = '') -> None:
        self.write(path, text)
        self.write(path + '.meta', meta.format(guid=guid))

    def write_folders(self, path: str) -> None:
        parts = path.split('/')
        for count in range(2, len(parts) + 1):
            folder = '/'.join(parts[:count])
            self.write(folder + '.meta', FOLDER_META.format(guid=hashlib.md5(folder.encode()).hexdigest()))

    def test_a_sprite_below_a_packed_folder_passes(self) -> None:
        self.write_folders('Assets/Game/Gameplay/Boosters/Hammer/Art')
        self.write_folders('Assets/Game/Gameplay/Art')
        self.write('Assets/Game/Gameplay/Boosters.meta', FOLDER_META.format(guid='a' * 32))
        self.write_asset('Assets/Game/Gameplay/Boosters/Hammer/Art/IconHammer.png', SPRITE_META, 'b' * 32)
        self.write_asset('Assets/Game/Gameplay/Art/Hud.spriteatlasv2', FILE_META, 'c' * 32, ATLAS.format(guid='a' * 32))
        self.assertEqual(unity_files.check(self.root), PASSED)

    def test_reports_a_sprite_no_atlas_packs(self) -> None:
        self.write_folders('Assets/Game/Gameplay/Boosters/Hammer/Art')
        self.write_asset('Assets/Game/Gameplay/Boosters/Hammer/Art/IconHammer.png', SPRITE_META, 'b' * 32)
        self.assertEqual(unity_files.check(self.root)['unpackedSprite'],
                         ['Assets/Game/Gameplay/Boosters/Hammer/Art/IconHammer.png'])

    def test_skips_backgrounds_spine_pages_and_sprites_outside_game_art(self) -> None:
        self.write_folders('Assets/Game/Gameplay/Art/Background')
        self.write_folders('Assets/Game/Gameplay/Hero/Art/Hero')
        self.write_folders('Assets/Plugins/Vendor')
        self.write_asset('Assets/Game/Gameplay/Art/Background/BackgroundLevel.png', SPRITE_META, 'd' * 32)
        self.write_asset('Assets/Game/Gameplay/Hero/Art/Hero/hero.png', SPRITE_META, 'e' * 32)
        self.write_asset('Assets/Game/Gameplay/Hero/Art/Hero/Hero.atlas.txt', FILE_META, 'f' * 32)
        self.write_asset('Assets/Plugins/Vendor/Logo.png', SPRITE_META, '9' * 32)
        self.assertEqual(unity_files.check(self.root), PASSED)


if __name__ == '__main__':
    unittest.main()
