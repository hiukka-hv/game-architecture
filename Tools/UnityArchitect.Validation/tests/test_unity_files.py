from __future__ import annotations

import hashlib
import importlib.util
import struct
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
PASSED = {'missingMeta': [], 'orphanedMeta': [], 'duplicateGuid': [], 'unpackedSprite': [],
          'effectOutsideEffects': [], 'misplacedAsset': [], 'misnamedAsset': [], 'misplacedFolder': [],
          'stretchedArt': []}


ART_META = ('fileFormatVersion: 2\nguid: {guid}\nTextureImporter:\n  spriteMode: 1\n'
            '  spriteBorder: {{x: {border}, y: 0, z: 0, w: 0}}\n')
PICTURE = '''--- !u!1 &1
GameObject:
  m_Name: Picture
--- !u!224 &2
RectTransform:
  m_GameObject: {{fileID: 1}}
  m_LocalScale: {{x: {scale}, y: 1, z: 1}}
  m_Father: {{fileID: {father}}}
  m_AnchorMin: {{x: 0.5, y: 0.5}}
  m_AnchorMax: {{x: {anchor}, y: 0.5}}
  m_SizeDelta: {{x: 200, y: {height}}}
--- !u!114 &3
MonoBehaviour:
  m_GameObject: {{fileID: 1}}
  m_Sprite: {{fileID: 21300000, guid: {guid}, type: 3}}
  m_Type: {type}
  m_PreserveAspect: {keep}
'''
HOLDER = '''--- !u!1 &8
GameObject:
  m_Name: Holder
--- !u!4 &9
Transform:
  m_GameObject: {{fileID: 8}}
  m_LocalScale: {{x: {scale}, y: 1, z: 1}}
  m_Father: {{fileID: 0}}
'''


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
        self.write_folders('Assets/Game/Demo/Gameplay/Boosters/Hammer/Art')
        self.write_folders('Assets/Game/Demo/Gameplay/Art')
        self.write('Assets/Game/Demo/Gameplay/Boosters.meta', FOLDER_META.format(guid='a' * 32))
        self.write_asset('Assets/Game/Demo/Gameplay/Boosters/Hammer/Art/IconHammer.png', SPRITE_META, 'b' * 32)
        self.write_asset('Assets/Game/Demo/Gameplay/Art/Hud.spriteatlasv2', FILE_META, 'c' * 32, ATLAS.format(guid='a' * 32))
        self.assertEqual(unity_files.check(self.root), PASSED)

    def test_reports_a_sprite_no_atlas_packs(self) -> None:
        self.write_folders('Assets/Game/Demo/Gameplay/Boosters/Hammer/Art')
        self.write_asset('Assets/Game/Demo/Gameplay/Boosters/Hammer/Art/IconHammer.png', SPRITE_META, 'b' * 32)
        self.assertEqual(unity_files.check(self.root)['unpackedSprite'],
                         ['Assets/Game/Demo/Gameplay/Boosters/Hammer/Art/IconHammer.png'])

    def test_skips_backgrounds_spine_pages_and_sprites_outside_game_art(self) -> None:
        self.write_folders('Assets/Game/Demo/Gameplay/Art/Background')
        self.write_folders('Assets/Game/Demo/Gameplay/Hero/Art/Hero')
        self.write_folders('Assets/Plugins/Vendor')
        self.write_asset('Assets/Game/Demo/Gameplay/Art/Background/BackgroundLevel.png', SPRITE_META, 'd' * 32)
        self.write_asset('Assets/Game/Demo/Gameplay/Hero/Art/Hero/hero.png', SPRITE_META, 'e' * 32)
        self.write_asset('Assets/Game/Demo/Gameplay/Hero/Art/Hero/Hero.atlas.txt', FILE_META, 'f' * 32)
        self.write_asset('Assets/Plugins/Vendor/Logo.png', SPRITE_META, '9' * 32)
        self.assertEqual(unity_files.check(self.root), PASSED)


    def write_game(self, path: str, guid: str, *uses: str, text: str = '') -> None:
        name = f'Assets/Game/Demo/Gameplay/{path}'
        self.write(name, text + ''.join(f'  - {{fileID: 1, guid: {used}, type: 3}}\n' for used in uses))
        self.write(name + '.meta', FILE_META.format(guid=guid))

    def places(self) -> dict:
        found = unity_files.check(self.root)
        return {kind: [item.replace('Assets/Game/Demo/Gameplay/', '') for item in found[kind]]
                for kind in ('effectOutsideEffects', 'misplacedAsset')}

    def test_reports_an_asset_only_another_function_uses(self) -> None:
        self.write_game('Board/Art/Lock.png', 'a' * 32)
        self.write_game('Board/Art/Mask.png', 'b' * 32)
        self.write_game('Art/Hud/Coin.png', 'c' * 32)
        self.write_game('Obstacles/Prefabs/Lock.prefab', 'd' * 32, 'a' * 32, 'c' * 32)
        self.write_game('Levels/Prefabs/Level1.prefab', 'e' * 32, 'b' * 32)
        self.write_game('Hud/Prefabs/Hud.prefab', 'f' * 32, 'c' * 32)
        self.assertEqual(self.places(), {'effectOutsideEffects': [],
                                         'misplacedAsset': ['Board/Art/Lock.png -> Demo/Gameplay/Obstacles']})

    def test_reports_effects_among_art_and_prefabs(self) -> None:
        particles = '--- !u!4 &10\nTransform:\n  m_GameObject: {fileID: 1}\n  m_Father: {fileID: 0}\n' \
                    '--- !u!198 &11\nParticleSystem:\n  m_GameObject: {fileID: 1}\n'
        held = particles.replace('ParticleSystem:\n  m_GameObject: {fileID: 1}', 'ParticleSystem:\n  m_GameObject: {fileID: 2}')
        self.write_game('Pots/Prefabs/Smoke.prefab', 'a' * 32, text=particles)
        self.write_game('Pots/Prefabs/Pot.prefab', 'b' * 32, text=held)
        self.write_game('Pots/Effects/Steam.prefab', 'c' * 32, 'd' * 32, text=particles)
        self.write_game('Pots/Art/Steam.mat', 'd' * 32)
        self.write_game('Pots/Art/FxWater.png', 'e' * 32)
        self.assertEqual(self.places()['effectOutsideEffects'],
                         ['Pots/Art/FxWater.png', 'Pots/Art/Steam.mat', 'Pots/Prefabs/Smoke.prefab'])

    def test_reports_sounds_and_hud_art_without_the_prefix_of_their_kind(self) -> None:
        for name in ('Audio/SfxTap.wav', 'Audio/MusicMenu.ogg', 'Audio/Tap.wav', 'Audio/Sfxdrop.wav', 'Art/Hud/IconCoin.png',
                     'Art/Hud/UiFrame.png', 'Art/Hud/Coin.png', 'Art/Board/Slot.png', 'Art/Background/Tree.png'):
            self.write(f'Assets/Game/Demo/Gameplay/{name}')
        self.assertEqual([path.rpartition('/')[2] for path in unity_files.check(self.root)['misnamedAsset']],
                         ['Coin.png', 'Sfxdrop.wav', 'Tap.wav'])

    def misplaced_folders(self, *files: str) -> list[str]:
        for name in files:
            self.write(f'Assets/Game/Demo/{name}')
        return [path.replace('Assets/Game/Demo/', '') for path in unity_files.check(self.root)['misplacedFolder']]

    def test_reports_kind_folders_at_the_wrong_level(self) -> None:
        self.assertEqual(self.misplaced_folders(
            'Prefabs/A.prefab', 'Gameplay/Art/Prefabs/B.prefab', 'Menu/Popups/C.prefab',
            'Gameplay/Board/Runtime/D.cs', 'Gameplay/Prefabs/Board/E.prefab', 'Gameplay/Runtime/Board/F.cs'),
            ['Gameplay/Art/Prefabs', 'Gameplay/Prefabs/Board', 'Gameplay/Runtime/Board', 'Menu/Popups', 'Prefabs'])

    def test_accepts_the_layout_of_naming(self) -> None:
        self.assertEqual(self.misplaced_folders(
            'GameFeatures/A.asset', 'Editor/Board/B.cs', 'Tests/Editor/Board/C.cs', 'Documentation/D.md',
            'Gameplay/Board/Runtime/E.cs', 'Gameplay/Board/Prefabs/F.prefab', 'Gameplay/Configs/Board/G.asset',
            'Gameplay/Hud/Runtime/H.cs', 'Gameplay/Art/Hud/IconI.png', 'Gameplay/Prefabs/Controls/J.prefab',
            'Shared/Runtime/Audio/K.cs', 'Persistent/Runtime/Shop/L.cs', 'Persistent/Shop/Runtime/M.cs'), [])

    def test_reports_a_reference_to_a_guid_nothing_holds(self) -> None:
        self.write('Library/PackageCache/com.demo/Lit.shader.meta', FILE_META.format(guid='b' * 32))
        self.write('Library/PackageCache/com.demo/Hidden~/Old.mat.meta', FILE_META.format(guid='c' * 32))
        self.write_game('Art/Slot.png', 'a' * 32)
        self.write_game('Prefabs/Slot.prefab', 'd' * 32, 'a' * 32, 'b' * 32, 'c' * 32, '0' * 16 + 'f' + '0' * 15)
        self.assertEqual(unity_files.check(self.root)['brokenReference'],
                         [f"Assets/Game/Demo/Gameplay/Prefabs/Slot.prefab -> {'c' * 32}"])

    def test_references_are_not_checked_without_the_packages(self) -> None:
        self.write_game('Prefabs/Slot.prefab', 'd' * 32, 'a' * 32)
        self.assertNotIn('brokenReference', unity_files.check(self.root))

    def stretched(self, border: int = 0, holder: float = 1, **changes: object) -> list[str]:
        guid = 'e' * 32
        art = self.root / 'Assets/Game/Demo/Menu/Art/Slot.png'
        art.parent.mkdir(parents=True, exist_ok=True)
        art.write_bytes(b'\x89PNG\r\n\x1a\n' + b'\0' * 8 + struct.pack('>II', 100, 50))
        self.write('Assets/Game/Demo/Menu/Art/Slot.png.meta', ART_META.format(guid=guid, border=border))
        values = {'scale': 1, 'father': 9, 'anchor': 0.5, 'height': 100, 'type': 0, 'keep': 0, **changes}
        self.write('Assets/Game/Demo/Menu/Prefabs/Slot.prefab',
                   HOLDER.format(scale=holder) + PICTURE.format(guid=guid, **values))
        return unity_files.check(self.root)['stretchedArt']

    def test_accepts_art_in_its_proportions_and_art_made_to_stretch(self) -> None:
        self.assertEqual(self.stretched(), [])
        self.assertEqual(self.stretched(height=80, keep=1), [])
        self.assertEqual(self.stretched(height=80, type=1, border=10), [])
        self.assertEqual(self.stretched(height=80, type=2), [])
        self.assertEqual(self.stretched(height=80, anchor=1), [])

    def test_reports_art_stretched_by_its_size_its_scale_or_a_parent(self) -> None:
        found = 'Assets/Game/Demo/Menu/Prefabs/Slot.prefab: Picture {}'
        self.assertEqual(self.stretched(height=80), [found.format('+25%')])
        self.assertEqual(self.stretched(height=80, type=1), [found.format('+25%')])
        self.assertEqual(self.stretched(scale=1.5), [found.format('+50%')])
        self.assertEqual(self.stretched(holder=0.5), [found.format('-50%')])

    def test_a_known_defect_passes_and_a_new_one_does_not(self) -> None:
        found = {'missingMeta': ['A'], 'misplacedAsset': ['B', 'C']}
        self.assertEqual(unity_files.new_findings(found, {'missingMeta': ['A'], 'misplacedAsset': ['B']}),
                         {'missingMeta': ['A'], 'misplacedAsset': ['C']})


if __name__ == '__main__':
    unittest.main()
