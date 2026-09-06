using System.Collections;
using NUnit.Framework;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityArchitect.Platforms.Unity.Privacy;
using UnityArchitect.Platforms.Unity.Privacy.Editor;

namespace UnityArchitect.Platforms.Unity.Privacy.Tests
{
    public sealed class PrivacyPurposeReferenceTests
    {
        private PrivacyConsentCatalog _catalog;
        private ReferenceHolder _holder;

        [SetUp]
        public void SetUp()
        {
            _catalog = ScriptableObject.CreateInstance<
                PrivacyConsentCatalog>();
            _holder = ScriptableObject.CreateInstance<ReferenceHolder>();
            SetPurposes(_catalog, "analytics");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_catalog);
            Object.DestroyImmediate(_holder);
        }

        [Test]
        public void Constructor_WhenPurposeExists_StoresValidatedReference()
        {
            var reference = new PrivacyPurposeReference(
                _catalog,
                "analytics");

            Assert.That(reference.IsEmpty, Is.False);
            Assert.That(reference.Catalog, Is.SameAs(_catalog));
            Assert.That(reference.PurposeId, Is.EqualTo("analytics"));
            Assert.That(reference.RequirePurposeId(), Is.EqualTo("analytics"));
        }

        [Test]
        public void Constructor_WhenPurposeIsMissing_Throws()
        {
            Assert.Throws<System.InvalidOperationException>(
                () => new PrivacyPurposeReference(_catalog, "advertising"));
        }

        [Test]
        public void Empty_WhenUnassigned_RemainsOptional()
        {
            var reference = new PrivacyPurposeReference();

            Assert.That(reference.IsEmpty, Is.True);
            Assert.Throws<System.InvalidOperationException>(
                () => reference.RequirePurposeId());
        }

        [UnityTest]
        public IEnumerator DrawerHeight_ReusesCatalogSnapshotAndStaysResponsive()
        {
            var serialized = new SerializedObject(_holder);
            SerializedProperty reference =
                serialized.FindProperty("Reference");
            reference.FindPropertyRelative("catalog").objectReferenceValue =
                _catalog;
            reference.FindPropertyRelative("purposeId").stringValue =
                "missing";
            serialized.ApplyModifiedPropertiesWithoutUndo();

            MethodInfo invalidate = typeof(PrivacyPurposeReferenceDrawer)
                .GetMethod(
                    "InvalidateAll",
                    BindingFlags.Static | BindingFlags.NonPublic);
            PropertyInfo buildCount = typeof(PrivacyPurposeReferenceDrawer)
                .GetProperty(
                    "SnapshotBuildCount",
                    BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo heightForWidth = typeof(PrivacyPurposeReferenceDrawer)
                .GetMethod(
                    "GetHeightForWidth",
                    BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(invalidate, Is.Not.Null);
            Assert.That(buildCount, Is.Not.Null);
            Assert.That(heightForWidth, Is.Not.Null);

            invalidate.Invoke(null, null);
            int before = (int)buildCount.GetValue(null);
            var drawer = new PrivacyPurposeReferenceDrawer();
            for (int index = 0; index < 20; index++)
            {
                Assert.That(
                    drawer.GetPropertyHeight(
                        reference,
                        new GUIContent("Privacy")),
                    Is.GreaterThan(0f));
            }
            Assert.That((int)buildCount.GetValue(null), Is.EqualTo(before));
            yield return null;
            drawer.GetPropertyHeight(
                reference,
                new GUIContent("Privacy"));
            Assert.That((int)buildCount.GetValue(null), Is.EqualTo(before + 1));

            float[] widths = { 240f, 280f, 320f, 480f, 680f, 780f };
            for (int index = 0; index < widths.Length; index++)
            {
                float height = (float)heightForWidth.Invoke(
                    null,
                    new object[]
                    {
                        widths[index],
                        EditorGUIUtility.singleLineHeight * 2f
                    });
                Assert.That(float.IsNaN(height), Is.False);
                Assert.That(float.IsInfinity(height), Is.False);
                Assert.That(height, Is.GreaterThan(0f));
            }
        }

        [UnityTest]
        public IEnumerator DuplicatePurpose_IsCachedAsAmbiguous()
        {
            SetPurposes(_catalog, "analytics", "analytics");
            MethodInfo invalidate = typeof(PrivacyPurposeReferenceDrawer)
                .GetMethod(
                    "InvalidateAll",
                    BindingFlags.Static | BindingFlags.NonPublic);
            MethodInfo isAmbiguous = typeof(PrivacyPurposeReferenceDrawer)
                .GetMethod(
                    "IsCachedPurposeAmbiguous",
                    BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(invalidate, Is.Not.Null);
            Assert.That(isAmbiguous, Is.Not.Null);

            invalidate.Invoke(null, null);
            Assert.That(
                isAmbiguous.Invoke(
                    null,
                    new object[] { _catalog, "analytics" }),
                Is.EqualTo(false));
            yield return null;
            Assert.That(
                isAmbiguous.Invoke(
                    null,
                    new object[] { _catalog, "analytics" }),
                Is.EqualTo(true));
        }

        private static void SetPurposes(
            PrivacyConsentCatalog catalog,
            params string[] purposeIds)
        {
            var serialized = new SerializedObject(catalog);
            SerializedProperty purposes =
                serialized.FindProperty("purposes");
            purposes.arraySize = purposeIds.Length;

            for (int index = 0; index < purposeIds.Length; index++)
            {
                purposes.GetArrayElementAtIndex(index)
                    .FindPropertyRelative("id")
                    .stringValue = purposeIds[index];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private sealed class ReferenceHolder : ScriptableObject
        {
            public PrivacyPurposeReference Reference;
        }
    }
}
