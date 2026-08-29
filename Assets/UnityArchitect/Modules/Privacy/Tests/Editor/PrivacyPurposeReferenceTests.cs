using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Privacy;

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
