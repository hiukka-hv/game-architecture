using System.Collections.Generic;
using System.Linq;
using Game.Gameplay;
using Game.Gameplay.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests.Gameplay
{
    /// <summary>The level authoring commands that read or edit catalogs without changing project settings.</summary>
    public sealed class LevelEditorActionsTests
    {
        private const string ShippedLevel = "MissionLevel1";
        private readonly List<Object> _assets = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            _assets.ForEach(Object.DestroyImmediate);
            _assets.Clear();
        }

        [Test]
        public void AddressAndPrefab_RoundTripForTheShippedLevel()
        {
            GameObject prefab = LevelEditorActions.PrefabAt(ShippedLevel);

            Assert.That(prefab, Is.Not.Null);
            Assert.That(LevelEditorActions.AddressOf(prefab), Is.EqualTo(ShippedLevel));
            Assert.That(LevelEditorActions.PrefabAt("missing/level"), Is.Null);
        }

        [Test]
        public void SetLevel_ReplacesAndAppendsAddressablePrefabs()
        {
            var catalog = ScriptableObject.CreateInstance<LevelCatalog>();
            _assets.Add(catalog);
            GameObject prefab = LevelEditorActions.PrefabAt(ShippedLevel);

            LevelEditorActions.SetLevel(catalog, 0, prefab);
            LevelEditorActions.SetLevel(catalog, 5, prefab);

            Assert.That(catalog.Count, Is.EqualTo(2), "An index past the end appends.");
            Assert.That(catalog.AddressOf(1), Is.EqualTo(ShippedLevel));
            Assert.That(catalog.AddressOf(2), Is.EqualTo(ShippedLevel));
        }

        [Test]
        public void SetLevel_OnAFormattedCatalog_OnlyGrowsTheLevelCount()
        {
            var catalog = ScriptableObject.CreateInstance<LevelCatalog>();
            _assets.Add(catalog);
            var serialized = new SerializedObject(catalog);
            serialized.FindProperty("addressFormat").stringValue = "Level{0}";
            serialized.FindProperty("levelCount").intValue = 2;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            GameObject prefab = LevelEditorActions.PrefabAt(ShippedLevel);

            LevelEditorActions.SetLevel(catalog, 0, prefab);
            Assert.That(catalog.Count, Is.EqualTo(2), "A level inside the count changes nothing.");
            LevelEditorActions.SetLevel(catalog, 4, prefab);
            Assert.That(catalog.Count, Is.EqualTo(5));
        }

        [Test]
        public void Placements_ListEveryModeThatPlaysTheLevel()
        {
            foreach (LevelModeDefinition mode in LevelEditorActions.Modes().Where(mode => mode.Levels != null))
            {
                string address = mode.Levels.AddressOf(1);
                Assert.That(LevelEditorActions.Placements(address).Any(item => item.Mode == mode && item.Number == 1),
                    Is.True, mode.ModeId);
            }

            Assert.That(LevelEditorActions.Placements("missing/level"), Is.Empty);
        }
    }
}
