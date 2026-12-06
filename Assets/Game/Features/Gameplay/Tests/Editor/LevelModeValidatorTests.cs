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
        private const string ShippedLevel = "gameplay/levels/level-01";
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
            Assert.That(issues, Has.Some.Contains("'missing/level' is not an Addressable address"));
            Assert.That(issues.Count(issue => issue.Contains("has no " + nameof(Probe))), Is.EqualTo(2));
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
