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
            Array options = (Array)GetMethod("GetOptions").Invoke(
                null,
                new object[] { typeof(GameObject), "gameplay/levels/" });
            string[] addresses = options.Cast<object>()
                .Select(option => (string)option.GetType()
                    .GetProperty("Address")
                    .GetValue(option))
                .ToArray();

            Assert.That(addresses, Does.Contain("gameplay/levels/sample"));
            Assert.That(
                addresses.All(value => value.StartsWith(
                    "gameplay/levels/",
                    StringComparison.Ordinal)),
                Is.True);
        }

        private static MethodInfo GetMethod(string name) =>
            UtilityType.GetMethod(
                name,
                BindingFlags.Static | BindingFlags.NonPublic);
    }
}
