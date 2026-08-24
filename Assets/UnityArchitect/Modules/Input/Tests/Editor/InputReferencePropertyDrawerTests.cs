using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace UnityArchitect.Platforms.Unity.Input.Tests
{
    public sealed class InputReferencePropertyDrawerTests
    {
        private const string UtilityTypeName =
            "UnityArchitect.Platforms.Unity.Input.Editor." +
            "InputReferenceEditorUtility, " +
            "UnityArchitect.Platforms.Unity.Input.Editor";

        private static readonly Type UtilityType =
            Type.GetType(UtilityTypeName, true);

        [Test]
        public void InputActionAttribute_WhenMapNameMissing_RejectsConstruction()
        {
            Assert.That(
                () => new InputActionIdAttribute(" "),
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
        public void Actions_WhenMapSelected_ReturnOnlyThatMapsActions()
        {
            Array menu = (Array)GetMethod("GetActionOptions").Invoke(
                null,
                new object[] { "Menu" });
            Array gameplay = (Array)GetMethod("GetActionOptions").Invoke(
                null,
                new object[] { "Gameplay" });

            Assert.That(GetValues(menu), Does.Contain("Start"));
            Assert.That(GetValues(menu), Does.Not.Contain("ReturnToMenu"));
            Assert.That(GetValues(gameplay), Does.Contain("ReturnToMenu"));
            Assert.That(GetValues(gameplay), Does.Not.Contain("Start"));
        }

        private static MethodInfo GetMethod(string name) =>
            UtilityType.GetMethod(
                name,
                BindingFlags.Static | BindingFlags.NonPublic);

        private static string[] GetValues(Array options) =>
            options.Cast<object>()
                .Select(option => (string)option.GetType()
                    .GetProperty("Value")
                    .GetValue(option))
                .ToArray();
    }
}
