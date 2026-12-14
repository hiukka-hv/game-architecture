using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Inspector.Editor;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Inspector.Tests
{
    public sealed class InspectorToolsTests
    {
        [TestCase("--- Systems ---", "Systems")]
        [TestCase("-- UI", "UI")]
        [TestCase("-----", null)]
        [TestCase("Player", null)]
        [TestCase("-Player-", null)]
        public void ParseHeader_WhenNameVaries_ReturnsTitleOnlyForHeaders(string name, string expected)
        {
            Assert.That(HierarchyEntry.ParseHeader(name), Is.EqualTo(expected));
        }

        [Test]
        public void Matches_ComparesBooleansReferencesAndEnums()
        {
            Assert.That(ConditionalDrawer.Matches(true, true), Is.True);
            Assert.That(ConditionalDrawer.Matches(false, true), Is.False);
            Assert.That(ConditionalDrawer.Matches(null, true), Is.False);
            Assert.That(ConditionalDrawer.Matches("assigned", true), Is.True);
            Assert.That(ConditionalDrawer.Matches(DayOfWeek.Friday, DayOfWeek.Friday), Is.True);
            Assert.That(ConditionalDrawer.Matches(DayOfWeek.Monday, DayOfWeek.Friday), Is.False);
        }

        [Test]
        public void Clamp_KeepsMinimumBelowMaximumInsideLimits()
        {
            MinMaxRangeAttribute range = new MinMaxRangeAttribute(0f, 10f);

            Assert.That(MinMaxRangeDrawer.Clamp(new Vector2(-5f, 20f), range), Is.EqualTo(new Vector2(0f, 10f)));
            Assert.That(MinMaxRangeDrawer.Clamp(new Vector2(8f, 2f), range), Is.EqualTo(new Vector2(8f, 8f)));
        }

        [Test]
        public void TryGetOwner_WhenFieldIsNestedInList_ReturnsTheDeclaringElement()
        {
            Holder holder = ScriptableObject.CreateInstance<Holder>();
            try
            {
                holder.items = new List<Item> { new Item(), new Item { enabled = true } };
                using (SerializedObject serialized = new SerializedObject(holder))
                {
                    SerializedProperty property = serialized.FindProperty("items.Array.data[1].value");

                    Assert.That(InspectorMembers.TryGetOwner(property, out object owner), Is.True);
                    Assert.That(owner, Is.SameAs(holder.items[1]));
                    Assert.That(InspectorMembers.TryRead(owner, "enabled", out object value), Is.True);
                    Assert.That(value, Is.EqualTo(true));
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(holder);
            }
        }

        [Test]
        public void Candidates_ListsOnlyCreatableImplementations()
        {
            Type[] candidates = SubclassSelectorDrawer.Candidates(typeof(IShape));

            Assert.That(candidates, Is.EquivalentTo(new[] { typeof(Circle) }));
        }

        [Test]
        public void Find_ReturnsOnlyParameterlessButtonMethodsIncludingInherited()
        {
            string[] names = InspectorButtons.Find(typeof(DerivedButtons)).Select(method => method.Name).ToArray();

            Assert.That(names, Is.EqualTo(new[] { "FromBase", "FromDerived" }));
        }

        [Test]
        public void UsedBy_ReversesDependenciesAndIgnoresSelfReference()
        {
            AssetReferenceIndex index = new AssetReferenceIndex(new Dictionary<string, string[]>
            {
                ["Assets/B.prefab"] = new[] { "Assets/T.png", "Assets/B.prefab" },
                ["Assets/A.prefab"] = new[] { "Assets/T.png" },
                ["Assets/T.png"] = new string[0]
            });

            Assert.That(index.UsedBy("Assets/T.png"), Is.EqualTo(new[] { "Assets/A.prefab", "Assets/B.prefab" }));
            Assert.That(index.Uses("Assets/B.prefab"), Is.EqualTo(new[] { "Assets/T.png" }));
            Assert.That(index.UsedBy("Assets/A.prefab"), Is.Empty);
        }

        [Test]
        public void UnusedCandidates_SkipsReferencedAddressedAndPathLoadedAssets()
        {
            AssetReferenceIndex index = new AssetReferenceIndex(new Dictionary<string, string[]>
            {
                ["Assets/Used.png"] = new string[0],
                ["Assets/User.prefab"] = new[] { "Assets/Used.png" },
                ["Assets/Resources/Loaded.png"] = new string[0],
                ["Assets/Folder/Addressed.png"] = new string[0],
                ["Assets/Code.cs"] = new string[0],
                ["Assets/Orphan.png"] = new string[0]
            });

            List<string> unused = AssetCatalogQueries.UnusedCandidates(index, new HashSet<string> { "Assets/Folder" });

            Assert.That(unused, Is.EqualTo(new[] { "Assets/Orphan.png", "Assets/User.prefab" }));
        }

        private interface IShape
        {
        }

        private abstract class Polygon : IShape
        {
        }

        [Serializable]
        private sealed class Circle : IShape
        {
        }

        private class BaseButtons
        {
            [Button]
            private void FromBase()
            {
            }

            [Button]
            private void NeedsArgument(int value)
            {
            }
        }

        private sealed class DerivedButtons : BaseButtons
        {
            [Button]
            public void FromDerived()
            {
            }
        }

        [Serializable]
        private sealed class Item
        {
            public bool enabled;
            public int value;
        }

        private sealed class Holder : ScriptableObject
        {
            public List<Item> items;
        }
    }
}
