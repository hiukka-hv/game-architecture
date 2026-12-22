using System;
using System.Collections.Generic;
using System.Linq;
using Game.Gameplay;
using Game.Gameplay.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Game.Tests.Gameplay
{
    /// <summary>The editor check of mode definitions and their level catalogs.</summary>
    public sealed class LevelModeValidatorTests
    {
        private const string ShippedLevel = "MissionLevel1";
        private readonly List<UnityEngine.Object> _assets = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            _assets.ForEach(UnityEngine.Object.DestroyImmediate);
            _assets.Clear();
        }

        [Test]
        public void EveryModeDefinitionInTheProject_HasNoIssues()
        {
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(LevelModeDefinition)))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var definition = AssetDatabase.LoadAssetAtPath<LevelModeDefinition>(path);
                Assert.That(LevelModeValidator.Check(definition), Is.Empty, path);
            }
        }

        [Test]
        public void Check_ReportsBlankRepeatedUnknownAndIncompleteLevelsAndALoopPastTheEnd()
        {
            LevelModeDefinition definition = Definition(new ProbeMode(),
                new[] { ShippedLevel, string.Empty, ShippedLevel, "missing/level" }, 5);

            IReadOnlyList<string> issues = LevelModeValidator.Check(definition);

            Assert.That(issues, Has.Some.Contains("Loop From 5"));
            Assert.That(issues, Has.Some.Contains("Level 2 has no address"));
            Assert.That(issues, Has.Some.Contains("Level 3 repeats"));
            Assert.That(issues, Has.Some.Contains("Level 4: no Addressable asset at 'missing/level'"));
            Assert.That(issues, Has.Some.Contains("Levels 1, 3: the prefab has no " + nameof(Probe)));
        }

        [Test]
        public void Check_ReportsAMalformedFormat()
        {
            Assert.That(FormatIssues("level-{0", 2), Has.Some.Contains("is malformed"));
        }

        [Test]
        public void Check_ReportsAFormatWithoutTheLevelNumber()
        {
            Assert.That(FormatIssues("level", 2), Has.Some.Contains("has no {0}"));
        }

        [Test]
        public void Check_ReportsOverridesOutsideTheCountOrRepeated()
        {
            IReadOnlyList<string> issues = FormatIssues("level-{0}", 2, 5, 1, 1);

            Assert.That(issues, Has.Some.Contains("Override 1 names level 5, outside 1..2"));
            Assert.That(issues, Has.Some.Contains("Level 1 is overridden more than once"));
        }

        [Test]
        public void Levels_JoinsConsecutiveNumbersIntoRanges()
        {
            Assert.That(LevelModeValidator.Levels(new[] { 4 }), Is.EqualTo("Level 4"));
            Assert.That(LevelModeValidator.Levels(new[] { 21, 22, 23, 30, 32, 33 }), Is.EqualTo("Levels 21-23, 30, 32-33"));
        }

        [Test]
        public void Check_AcceptsAModeWithoutACatalog()
        {
            Assert.That(LevelModeValidator.Check(Definition(new DefaultLevelMode(), null, 0)), Is.Empty);
        }

        private LevelModeDefinition Definition(LevelMode mode, string[] levels, int loopFrom)
        {
            var definition = Track(ScriptableObject.CreateInstance<LevelModeDefinition>());
            var serialized = new SerializedObject(definition);
            serialized.FindProperty("mode").managedReferenceValue = mode;
            if (levels != null)
            {
                var catalog = Track(ScriptableObject.CreateInstance<LevelCatalog>());
                var catalogObject = new SerializedObject(catalog);
                SerializedProperty list = catalogObject.FindProperty("levels");
                list.arraySize = levels.Length;
                for (int index = 0; index < levels.Length; index++)
                {
                    list.GetArrayElementAtIndex(index).stringValue = levels[index];
                }

                catalogObject.FindProperty("loopFrom").intValue = loopFrom;
                catalogObject.ApplyModifiedPropertiesWithoutUndo();
                serialized.FindProperty("levels").objectReferenceValue = catalog;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return definition;
        }

        private IReadOnlyList<string> FormatIssues(string format, int count, params int[] overriddenLevels)
        {
            LevelModeDefinition definition = Definition(new DefaultLevelMode(), Array.Empty<string>(), 0);
            var catalog = (LevelCatalog)new SerializedObject(definition).FindProperty("levels").objectReferenceValue;
            var serialized = new SerializedObject(catalog);
            serialized.FindProperty("addressFormat").stringValue = format;
            serialized.FindProperty("levelCount").intValue = count;
            SerializedProperty list = serialized.FindProperty("overrides");
            list.arraySize = overriddenLevels.Length;
            for (int index = 0; index < overriddenLevels.Length; index++)
            {
                SerializedProperty entry = list.GetArrayElementAtIndex(index);
                entry.FindPropertyRelative("level").intValue = overriddenLevels[index];
                entry.FindPropertyRelative("address").stringValue = ShippedLevel;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            return LevelModeValidator.Check(definition);
        }

        private T Track<T>(T asset) where T : UnityEngine.Object
        {
            _assets.Add(asset);
            return asset;
        }

        [Serializable]
        private sealed class ProbeMode : LevelMode
        {
            public override IReadOnlyList<Type> RequiredLevelComponents => new[] { typeof(Probe) };
        }

        private sealed class Probe : MonoBehaviour
        {
        }
    }
}
