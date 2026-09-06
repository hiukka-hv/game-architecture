using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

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

        private static MethodInfo GetMethod(string name) =>
            UtilityType.GetMethod(
                name,
                BindingFlags.Static | BindingFlags.NonPublic);
    }
}
