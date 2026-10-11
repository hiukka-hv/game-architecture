using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEditor;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Resource.Editor;

namespace UnityArchitect.Platforms.Unity.Resource.Tests
{
    public sealed class ResourceAddressPropertyDrawerTests
    {
        private const string UtilityTypeName =
            "UnityArchitect.Platforms.Unity.Resource.Editor." +
            "ResourceAddressEditorUtility, " +
            "UnityArchitect.Platforms.Unity.Resource.Editor";
        private const string DrawerTypeName =
            "UnityArchitect.Platforms.Unity.Resource.Editor." +
            "ResourceAddressPropertyDrawer, " +
            "UnityArchitect.Platforms.Unity.Resource.Editor";
        private const string PickerTypeName =
            "UnityArchitect.Platforms.Unity.Resource.Editor." +
            "ResourceAddressPicker, " +
            "UnityArchitect.Platforms.Unity.Resource.Editor";

        private static readonly Type UtilityType =
            Type.GetType(UtilityTypeName, true);

        [Test]
        public void ResourceAttribute_WhenNonUnityType_RejectsConstruction()
        {
            Assert.That(
                () => new ResourceAddressAttribute(typeof(string)),
                Throws.ArgumentException);
        }

        [Test]
        public void Catalog_WhenReadRepeatedly_ReusesSnapshotUntilInvalidated()
        {
            MethodInfo invalidate = GetMethod("InvalidateCache");
            MethodInfo getSnapshot = GetMethod("GetSnapshotForTests");
            invalidate.Invoke(null, null);

            object first = getSnapshot.Invoke(null, null);
            object repeated = getSnapshot.Invoke(null, null);
            Assert.That(repeated, Is.SameAs(first));

            invalidate.Invoke(null, null);
            object refreshed = getSnapshot.Invoke(null, null);
            Assert.That(refreshed, Is.Not.SameAs(first));
        }

        [Test]
        public void Options_WhenTypeAndPrefixProvided_ReturnCompatibleEntries()
        {
            MethodInfo getOptions = GetMethod("GetOptions");
            object[] arguments =
                { typeof(GameObject), "gameplay/levels/" };
            Array options = (Array)getOptions.Invoke(
                null,
                arguments);
            Array repeated = (Array)getOptions.Invoke(null, arguments);
            string[] addresses = options.Cast<object>()
                .Select(option => (string)option.GetType()
                    .GetProperty("Address")
                    .GetValue(option))
                .ToArray();

            Assert.That(repeated, Is.SameAs(options));
            Assert.That(addresses, Does.Contain("gameplay/levels/sample"));
            Assert.That(
                addresses.All(value => value.StartsWith(
                    "gameplay/levels/",
                    StringComparison.Ordinal)),
                Is.True);
        }

        [TestCase(false, false, "gameplay/levels/sample", false, false,
            "Loading")]
        [TestCase(false, true, "gameplay/levels/sample", false, true,
            "Ambiguous")]
        public void SelectorState_RepresentsCacheAndDuplicateStatus(
            bool isMixed,
            bool cacheReady,
            string value,
            bool isMissing,
            bool isAmbiguous,
            string expected)
        {
            MethodInfo getState = Type.GetType(DrawerTypeName, true)
                .GetMethod(
                    "GetState",
                    BindingFlags.Static | BindingFlags.NonPublic);

            object state = getState.Invoke(
                null,
                new object[]
                {
                    isMixed,
                    cacheReady,
                    value,
                    isMissing,
                    isAmbiguous
                });

            Assert.That(state.ToString(), Is.EqualTo(expected));
        }

        [TestCase(1, true)]
        [TestCase(2, false)]
        public void PickerOption_WhenMatchCountIsNotUnique_IsDisabled(
            int matchCount,
            bool expected)
        {
            MethodInfo isSelectable = Type.GetType(PickerTypeName, true)
                .GetMethod(
                    "IsOptionSelectable",
                    BindingFlags.Static | BindingFlags.NonPublic);

            Assert.That(
                isSelectable.Invoke(null, new object[] { matchCount }),
                Is.EqualTo(expected));
        }

        [Test]
        public void Selection_WhenSourceChanges_RejectsReplacementMissingAndDuplicateAssets()
        {
            GameObject first = new GameObject("First");
            GameObject second = new GameObject("Second");
            try
            {
                ResourceAddressEditorUtility.ResourceOption original = CreateOption(first);
                ResourceAddressEditorUtility.ResourceOption replacement = CreateOption(second);
                Assert.That(ResourceAddressEditorUtility.IsSelectionCurrent(
                    new[] { original }, new[] { original }, "test/resource"), Is.True);
                Assert.That(ResourceAddressEditorUtility.IsSelectionCurrent(
                    new[] { original }, new[] { replacement }, "test/resource"), Is.False);
                Assert.That(ResourceAddressEditorUtility.IsSelectionCurrent(
                    new[] { original }, Array.Empty<ResourceAddressEditorUtility.ResourceOption>(),
                    "test/resource"), Is.False);
                Assert.That(ResourceAddressEditorUtility.IsSelectionCurrent(
                    new[] { original }, new[] { original, replacement }, "test/resource"), Is.False);
                UnityEngine.Object.DestroyImmediate(first);
                Assert.That(ResourceAddressEditorUtility.IsSelectionCurrent(
                    new[] { original }, new[] { original }, "test/resource"), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(first);
                UnityEngine.Object.DestroyImmediate(second);
            }
        }

        [Test]
        public void Selection_WhenOwnerChanges_RejectsWriteAndSupportsCurrentMultiObjectUndo()
        {
            AddressOwner first = ScriptableObject.CreateInstance<AddressOwner>();
            AddressOwner second = ScriptableObject.CreateInstance<AddressOwner>();
            UnityEngine.Object[] targets = { first, second };
            const string address = "gameplay/levels/sample";
            try
            {
                ResourceAddressEditorUtility.ResourceOption[] options =
                    ResourceAddressEditorUtility.GetOptions(typeof(GameObject), "gameplay/levels/");
                EditorUiSelectionSnapshot snapshot = new EditorUiSelectionSnapshot(targets);
                Assert.That(ResourceAddressEditorUtility.TryApplySelection(
                    targets, "address", address, snapshot, options, typeof(GameObject),
                    "gameplay/levels/"), Is.True);
                Assert.That(first.Address, Is.EqualTo(address));
                Assert.That(second.Address, Is.EqualTo(address));
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Assert.That(first.Address, Is.Empty);
                Assert.That(second.Address, Is.Empty);
                snapshot = new EditorUiSelectionSnapshot(targets);
                using (SerializedObject serialized = new SerializedObject(second))
                {
                    serialized.FindProperty("address").stringValue = "other";
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                Assert.That(ResourceAddressEditorUtility.TryApplySelection(
                    targets, "address", address, snapshot, options, typeof(GameObject),
                    "gameplay/levels/"), Is.False);
                Assert.That(first.Address, Is.Empty);
                Assert.That(second.Address, Is.EqualTo("other"));
            }
            finally
            {
                Undo.ClearUndo(first);
                Undo.ClearUndo(second);
                UnityEngine.Object.DestroyImmediate(first);
                UnityEngine.Object.DestroyImmediate(second);
            }
        }

        private sealed class AddressOwner : ScriptableObject
        {
            [SerializeField] private string address = string.Empty;

            public string Address => address;
        }

        private static ResourceAddressEditorUtility.ResourceOption CreateOption(GameObject asset)
        {
            return new ResourceAddressEditorUtility.ResourceOption(
                "test/resource", "Resource", string.Empty, typeof(GameObject), asset);
        }

        private static MethodInfo GetMethod(string name) =>
            UtilityType.GetMethod(
                name,
                BindingFlags.Static | BindingFlags.NonPublic);
    }
}
