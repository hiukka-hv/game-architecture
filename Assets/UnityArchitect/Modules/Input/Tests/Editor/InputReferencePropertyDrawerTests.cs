using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityArchitect.Platforms.Unity.Input.Editor;
using System;
using System.IO;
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
        public void ScopedChoices_IsolateAssetsAndMissingContext()
        {
            InputActionAsset first = ScriptableObject.CreateInstance<InputActionAsset>();
            InputActionAsset second = ScriptableObject.CreateInstance<InputActionAsset>();
            try
            {
                first.AddActionMap("Gameplay").AddAction("Jump");
                second.AddActionMap("Gameplay").AddAction("Other");
                var options = InputReferenceEditorUtility.GetScopedOptions(first, "Gameplay", true);
                Assert.That(InputReferenceEditorUtility.CountMatches(options, "Jump"), Is.EqualTo(1));
                Assert.That(InputReferenceEditorUtility.CountMatches(options, "Other"), Is.Zero);
                Assert.That(InputReferenceEditorUtility.GetScopedOptions(null), Is.Empty);
                var other = InputReferenceEditorUtility.GetScopedOptions(second, "Gameplay", true);
                Assert.That(InputReferenceEditorUtility.CountMatches(other, "Other"), Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(first);
                UnityEngine.Object.DestroyImmediate(second);
                InputReferenceEditorUtility.InvalidateCache();
            }
        }

        [Test]
        public void Selection_RejectsChangedAssetMapAndTargets_AndSupportsUndo()
        {
            InputActionAsset asset = ScriptableObject.CreateInstance<InputActionAsset>();
            InputBindingTarget first = ScriptableObject.CreateInstance<InputBindingTarget>();
            InputBindingTarget second = ScriptableObject.CreateInstance<InputBindingTarget>();
            try
            {
                InputActionMap map = asset.AddActionMap("Gameplay");
                InputAction action = map.AddAction("Jump");
                UnityEngine.Object[] targets = { first, second };
                var snapshot = new EditorUiSelectionSnapshot(targets);
                string json = asset.ToJson();
                Assert.That(InputReferenceEditorUtility.TryApplySelection(targets, "action", "Jump",
                    asset, json, snapshot, "map", "Gameplay"), Is.True);
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                Assert.That(first.action, Is.Empty);
                Assert.That(second.action, Is.Empty);
                snapshot = new EditorUiSelectionSnapshot(targets);
                second.map = "Other";
                Assert.That(InputReferenceEditorUtility.TryApplySelection(targets, "action", "Jump",
                    asset, json, snapshot, "map", "Gameplay"), Is.False);
                Assert.That(first.action, Is.Empty);
                second.map = "Gameplay";
                snapshot = new EditorUiSelectionSnapshot(targets);
                action.Rename("Renamed");
                Assert.That(InputReferenceEditorUtility.TryApplySelection(targets, "action", "Jump",
                    asset, json, snapshot, "map", "Gameplay"), Is.False);
                UnityEngine.Object.DestroyImmediate(second);
                Assert.That(InputReferenceEditorUtility.TryApplySelection(targets, "action", "Renamed",
                    asset, asset.ToJson(), snapshot, "map", "Gameplay"), Is.False);
            }
            finally
            {
                Undo.ClearUndo(first);
                if (second != null) Undo.ClearUndo(second);
                UnityEngine.Object.DestroyImmediate(first);
                if (second != null) UnityEngine.Object.DestroyImmediate(second);
                UnityEngine.Object.DestroyImmediate(asset);
                InputReferenceEditorUtility.InvalidateCache();
            }
        }

        private sealed class InputBindingTarget : ScriptableObject
        {
            public string map = "Gameplay";
            public string action = "";
        }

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
            // A second map of its own, so the test needs only one map in the project and removes what it adds.
            string path = "Assets/InputDrawerProbe_" + Guid.NewGuid().ToString("N") + ".inputactions";
            InputActionAsset probe = ScriptableObject.CreateInstance<InputActionAsset>();
            try
            {
                probe.AddActionMap("DrawerProbe").AddAction("ProbeAction");
                File.WriteAllText(path, probe.ToJson());
                AssetDatabase.ImportAsset(path);
                InputReferenceEditorUtility.InvalidateCache();
                MethodInfo getActions = GetMethod("GetActionOptions");

                Array menu = (Array)getActions.Invoke(null, new object[] { "Menu" });
                Array repeatedMenu = (Array)getActions.Invoke(null, new object[] { "Menu" });
                Array added = (Array)getActions.Invoke(null, new object[] { "DrawerProbe" });

                Assert.That(repeatedMenu, Is.SameAs(menu));
                Assert.That(GetValues(menu), Does.Contain("Start"));
                Assert.That(GetValues(menu), Does.Not.Contain("ProbeAction"));
                Assert.That(GetValues(added), Does.Contain("ProbeAction"));
                Assert.That(GetValues(added), Does.Not.Contain("Start"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(probe);
                AssetDatabase.DeleteAsset(path);
                InputReferenceEditorUtility.InvalidateCache();
            }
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
