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
        private const string MapDrawerTypeName =
            "UnityArchitect.Platforms.Unity.Input.Editor." +
            "InputMapIdPropertyDrawer, " +
            "UnityArchitect.Platforms.Unity.Input.Editor";
        private const string ActionDrawerTypeName =
            "UnityArchitect.Platforms.Unity.Input.Editor." +
            "InputActionIdPropertyDrawer, " +
            "UnityArchitect.Platforms.Unity.Input.Editor";
        private const string PickerTypeName =
            "UnityArchitect.Platforms.Unity.Input.Editor." +
            "InputReferencePicker, " +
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
            MethodInfo getActions = GetMethod("GetActionOptions");
            Array menu = (Array)getActions.Invoke(
                null,
                new object[] { "Menu" });
            Array repeatedMenu = (Array)getActions.Invoke(
                null,
                new object[] { "Menu" });
            Array gameplay = (Array)getActions.Invoke(
                null,
                new object[] { "Gameplay" });

            Assert.That(repeatedMenu, Is.SameAs(menu));
            Assert.That(GetValues(menu), Does.Contain("Start"));
            Assert.That(GetValues(menu), Does.Not.Contain("ReturnToMenu"));
            Assert.That(GetValues(gameplay), Does.Contain("ReturnToMenu"));
            Assert.That(GetValues(gameplay), Does.Not.Contain("Start"));
        }

        [TestCase(false, false, "Gameplay", false, false, "Loading")]
        [TestCase(false, true, "Gameplay", false, true, "Ambiguous")]
        public void MapSelectorState_RepresentsCacheAndDuplicateStatus(
            bool isMixed,
            bool cacheReady,
            string value,
            bool isMissing,
            bool isAmbiguous,
            string expected)
        {
            MethodInfo getState = GetDrawerMethod(
                MapDrawerTypeName,
                "GetState");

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

        [TestCase(false, false, true, "Jump", false, false, "Loading")]
        [TestCase(false, true, true, "Jump", false, true, "Ambiguous")]
        public void ActionSelectorState_RepresentsCacheAndDuplicateStatus(
            bool isMixed,
            bool cacheReady,
            bool canSelect,
            string value,
            bool isMissing,
            bool isAmbiguous,
            string expected)
        {
            MethodInfo getState = GetDrawerMethod(
                ActionDrawerTypeName,
                "GetState");

            object state = getState.Invoke(
                null,
                new object[]
                {
                    isMixed,
                    cacheReady,
                    canSelect,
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
            MethodInfo isSelectable = GetDrawerMethod(
                PickerTypeName,
                "IsOptionSelectable");

            Assert.That(
                isSelectable.Invoke(null, new object[] { matchCount }),
                Is.EqualTo(expected));
        }

        private static MethodInfo GetMethod(string name) =>
            UtilityType.GetMethod(
                name,
                BindingFlags.Static | BindingFlags.NonPublic);

        private static MethodInfo GetDrawerMethod(
            string typeName,
            string methodName) =>
            Type.GetType(typeName, true).GetMethod(
                methodName,
                BindingFlags.Static | BindingFlags.NonPublic);

        private static string[] GetValues(Array options) =>
            options.Cast<object>()
                .Select(option => (string)option.GetType()
                    .GetProperty("Value")
                    .GetValue(option))
                .ToArray();
    }
}
