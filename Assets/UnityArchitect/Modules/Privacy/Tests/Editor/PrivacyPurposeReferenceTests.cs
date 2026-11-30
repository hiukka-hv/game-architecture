using NUnit.Framework;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Privacy;
using UnityArchitect.Platforms.Unity.Privacy.Editor;

namespace UnityArchitect.Platforms.Unity.Privacy.Tests
{
    public sealed class PrivacyPurposeReferenceTests
    {
        private PrivacyConsentCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            _catalog = ScriptableObject.CreateInstance<
                PrivacyConsentCatalog>();
            SetPurposes(_catalog, "analytics");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_catalog);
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

        // GetPropertyHeight reads the inspector width and only runs inside OnGUI, so the snapshot cache is
        // exercised through the lookup the drawer uses, and heights through the width-based helper.
        [Test]
        public void DrawerHeight_ReusesCatalogSnapshotAndStaysResponsive()
        {
            MethodInfo lookup = GetDrawerMethod("IsCachedPurposeAmbiguous");
            MethodInfo runBuilds = GetDrawerMethod("RunPendingBuilds");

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
            for (int index = 0; index < 20; index++)
            {
                lookup.Invoke(null, new object[] { _catalog, "missing" });
            }
            Assert.That((int)buildCount.GetValue(null), Is.EqualTo(before));
            runBuilds.Invoke(null, null);
            lookup.Invoke(null, new object[] { _catalog, "missing" });
            runBuilds.Invoke(null, null);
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

        [Test]
        public void DuplicatePurpose_IsCachedAsAmbiguous()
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
            GetDrawerMethod("RunPendingBuilds").Invoke(null, null);
            Assert.That(
                isAmbiguous.Invoke(
                    null,
                    new object[] { _catalog, "analytics" }),
                Is.EqualTo(true));
        }

        private static MethodInfo GetDrawerMethod(string name)
        {
            MethodInfo method = typeof(PrivacyPurposeReferenceDrawer)
                .GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null, name);
            return method;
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
    }
}
