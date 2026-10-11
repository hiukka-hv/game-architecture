using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.UINavigation.Editor;
using UnityArchitect.Platforms.Unity.Scene;

namespace UnityArchitect.Platforms.Unity.UINavigation.Tests
{
    public sealed class UINavigationRouteEditorUtilityTests
    {
        [Test]
        public void InitialRoute_DuplicateOwnersCannotBeCommittedAndExistingValueIsPreserved()
        {
            UnityUINavigationInstaller installer = CreateInstaller();
            CreateScreen("First", "shared", _sceneRootObject.transform);
            UnityUINavigationScreen second = CreateScreen("Second", "shared", _sceneRootObject.transform);
            InvalidateCacheMethod.Invoke(null, null);
            RefreshCacheMethod.Invoke(null, null);
            using (var owner = new SerializedObject(installer))
            {
                owner.FindProperty("initialScreenRoute").stringValue = "shared";
                owner.ApplyModifiedPropertiesWithoutUndo();
                Func<UINavigationRoutePicker.Option[]> resolve = () =>
                    UINavigationRouteEditorUtility.GetInitialRouteOptions(
                        UINavigationRouteEditorUtility.GetAssignedScreenOptions(owner.FindProperty("targets")));
                var options = resolve();
                Assert.That(options, Has.Length.EqualTo(2));
                Assert.That(options[0].MatchCount, Is.EqualTo(2));
                var picker = new UINavigationRoutePicker("Initial", options, "shared",
                    new UnityEngine.Object[] { installer }, "initialScreenRoute", resolve);
                Assert.That(picker.TryApply("shared"), Is.False);
                owner.Update();
                Assert.That(owner.FindProperty("initialScreenRoute").stringValue, Is.EqualTo("shared"));
                Assert.That(picker.TryApply(string.Empty), Is.True);
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                owner.Update();
                Assert.That(owner.FindProperty("initialScreenRoute").stringValue, Is.EqualTo("shared"));
                Undo.ClearUndo(installer);
            }
        }

        [Test]
        public void RouteSelection_RevalidatesSourceAndPreservesChangedTarget()
        {
            GameScene target = ScriptableObject.CreateInstance<GameScene>();
            try
            {
                UINavigationRoutePicker.Option[] options =
                {
                    new UINavigationRoutePicker.Option("route", "Route", "", 1)
                };
                UINavigationRoutePicker picker = new UINavigationRoutePicker("Test", options, "",
                    new UnityEngine.Object[] { target }, "id", () => options);
                options = Array.Empty<UINavigationRoutePicker.Option>();
                Assert.That(picker.TryApply("route"), Is.False);
                options = new[] { new UINavigationRoutePicker.Option("route", "Route", "", 1) };
                Assert.That(picker.TryApply("route"), Is.True);
                Undo.FlushUndoRecordObjects();
                Undo.PerformUndo();
                SerializedObject owner = new SerializedObject(target);
                Assert.That(owner.FindProperty("id").stringValue, Is.Null.Or.Empty);
                owner.FindProperty("id").stringValue = "newer";
                owner.ApplyModifiedPropertiesWithoutUndo();
                Assert.That(picker.TryApply("route"), Is.False);
                Assert.That(owner.FindProperty("id").stringValue, Is.EqualTo("newer"));
            }
            finally
            {
                Undo.ClearUndo(target);
                UnityEngine.Object.DestroyImmediate(target);
            }
        }

        [Test]
        public void RouteContext_ScreensBelongToSelectedInstallerRoot()
        {
            UnityUINavigationInstaller installer = CreateInstaller();
            UnityUINavigationScreen local = CreateScreen(
                "Local", "shared", _sceneRootObject.transform);
            _additionalTargetObject = new GameObject("Other Root");
            _additionalTargetObject.AddComponent<UnitySceneRoot>();
            UnityUINavigationInstaller other =
                _additionalTargetObject.AddComponent<UnityUINavigationInstaller>();
            CreateScreen("Other", "shared", _additionalTargetObject.transform);

            UINavigationRouteContext context = new UINavigationRouteContext
            {
                Installer = installer
            };
            var options = context.GetScreens(true);
            Assert.That(options, Has.Length.EqualTo(1));
            Assert.That(options[0].Target, Is.SameAs(local));
            Func<bool> guard = context.CaptureGuard();
            Assert.That(guard(), Is.True);
            context.Installer = other;
            Assert.That(guard(), Is.False);
            Assert.That(context.GetScreens(true)[0].Target, Is.Not.SameAs(local));
            context.Installer = null;
            Assert.That(context.GetScreens(), Is.Empty);
            Assert.That(context.IsReady, Is.False);
        }

        [Test]
        public void RouteContext_CountsAllAssignedCatalogsAndRejectsChangedSources()
        {
            UnityUINavigationInstaller installer = CreateInstaller();
            UINavigationCatalog first = ScriptableObject.CreateInstance<UINavigationCatalog>();
            UINavigationCatalog second = ScriptableObject.CreateInstance<UINavigationCatalog>();
            UINavigationCatalog inactive = ScriptableObject.CreateInstance<UINavigationCatalog>();
            try
            {
                SetCatalogRoute(first, "shared");
                SetCatalogRoute(second, "shared");
                SetCatalogRoute(inactive, "shared");
                SetInstallerCatalogs(installer, first);
                UINavigationRouteContext context = new UINavigationRouteContext
                {
                    Installer = installer
                };
                context.GetPopups(null, true);
                Assert.That(context.CountPopupMatches("shared"), Is.EqualTo(1));
                Func<bool> singleGuard = context.CaptureGuard();
                SetInstallerCatalogs(installer, first, second);
                Assert.That(singleGuard(), Is.False);
                context.GetPopups(null, true);
                Assert.That(context.CountPopupMatches("shared"), Is.EqualTo(2));
                Func<bool> catalogGuard = context.CaptureGuard();
                SetCatalogRoute(second, "renamed");
                Assert.That(catalogGuard(), Is.False);
                context.GetPopups(null, true);
                Assert.That(context.CountPopupMatches("shared"), Is.EqualTo(1));
                Assert.That(context.CountPopupMatches("renamed"), Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(first);
                UnityEngine.Object.DestroyImmediate(second);
                UnityEngine.Object.DestroyImmediate(inactive);
            }
        }

        [Test]
        public void RoutePicker_ContextChangeRejectsEvenClearWithoutWritingTarget()
        {
            UnityUINavigationInstaller installer = CreateInstaller();
            GameScene target = ScriptableObject.CreateInstance<GameScene>();
            try
            {
                UINavigationRouteContext context = new UINavigationRouteContext
                {
                    Installer = installer
                };
                UINavigationRoutePicker picker = new UINavigationRoutePicker(
                    "Test", Array.Empty<UINavigationRoutePicker.Option>(), "",
                    new UnityEngine.Object[] { target }, "id",
                    () => Array.Empty<UINavigationRoutePicker.Option>(), context.CaptureGuard());
                context.Installer = null;
                Assert.That(picker.TryApply(string.Empty), Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(target);
            }
        }

        private static void SetInstallerCatalogs(
            UnityUINavigationInstaller installer, params UINavigationCatalog[] catalogs)
        {
            using (SerializedObject owner = new SerializedObject(installer))
            {
                SerializedProperty items = owner.FindProperty("catalogs");
                items.arraySize = catalogs.Length;
                for (int index = 0; index < catalogs.Length; index++)
                {
                    items.GetArrayElementAtIndex(index).objectReferenceValue = catalogs[index];
                }

                owner.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void SetCatalogRoute(UINavigationCatalog catalog, string route)
        {
            using (SerializedObject owner = new SerializedObject(catalog))
            {
                SerializedProperty items = owner.FindProperty("entries");
                items.arraySize = 1;
                items.GetArrayElementAtIndex(0).FindPropertyRelative("route").stringValue = route;
                owner.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private const string UtilityTypeName =
            "UnityArchitect.Platforms.Unity.UINavigation.Editor." +
            "UINavigationRouteEditorUtility, " +
            "UnityArchitect.Platforms.Unity.UINavigation.Editor";
        private const string PickerTypeName =
            "UnityArchitect.Platforms.Unity.UINavigation.Editor." +
            "UINavigationRoutePicker, " +
            "UnityArchitect.Platforms.Unity.UINavigation.Editor";
        private const string CatalogUtilityTypeName =
            "UnityArchitect.Platforms.Unity.UINavigation.Editor." +
            "UINavigationCatalogEditorUtility, " +
            "UnityArchitect.Platforms.Unity.UINavigation.Editor";
        private const string PopupDrawerTypeName =
            "UnityArchitect.Platforms.Unity.UINavigation.Editor." +
            "PopupRoutePropertyDrawer, " +
            "UnityArchitect.Platforms.Unity.UINavigation.Editor";
        private const string ScreenDrawerTypeName =
            "UnityArchitect.Platforms.Unity.UINavigation.Editor." +
            "ScreenRoutePropertyDrawer, " +
            "UnityArchitect.Platforms.Unity.UINavigation.Editor";

        private static readonly Type UtilityType =
            Type.GetType(UtilityTypeName, true);

        private static readonly Type CatalogUtilityType =
            Type.GetType(CatalogUtilityTypeName, true);

        private static readonly MethodInfo GetAssignedOptionsMethod =
            UtilityType.GetMethod(
                "GetAssignedScreenOptions",
                BindingFlags.Public | BindingFlags.Static);

        private static readonly MethodInfo GetLoadedScreensMethod =
            UtilityType.GetMethod(
                "GetLoadedScreens",
                BindingFlags.NonPublic | BindingFlags.Static);

        private static readonly MethodInfo InvalidateCacheMethod =
            UtilityType.GetMethod(
                "InvalidateSceneCache",
                BindingFlags.NonPublic | BindingFlags.Static);

        private static readonly MethodInfo RefreshCacheMethod =
            UtilityType.GetMethod(
                "RefreshSceneCache",
                BindingFlags.NonPublic | BindingFlags.Static);

        private static readonly FieldInfo ScreenRouteField =
            typeof(UnityUINavigationScreen).GetField(
                "route",
                BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly MethodInfo PickerMatchesMethod =
            Type.GetType(PickerTypeName, true).GetMethod(
                "MatchesSearch",
                BindingFlags.NonPublic | BindingFlags.Static);

        private static readonly MethodInfo PickerOptionSelectableMethod =
            Type.GetType(PickerTypeName, true).GetMethod(
                "IsOptionSelectable",
                BindingFlags.NonPublic | BindingFlags.Static);

        private static readonly MethodInfo InvalidateCatalogCacheMethod =
            CatalogUtilityType.GetMethod(
                "InvalidateCache",
                BindingFlags.Public | BindingFlags.Static);

        private static readonly MethodInfo GetPopupSnapshotGenerationMethod =
            CatalogUtilityType.GetMethod(
                "GetPopupSnapshotGenerationForTests",
                BindingFlags.NonPublic | BindingFlags.Static);

        private GameObject _sceneRootObject;
        private GameObject _additionalTargetObject;

        [TearDown]
        public void TearDown()
        {
            if (_additionalTargetObject != null)
            {
                UnityEngine.Object.DestroyImmediate(
                    _additionalTargetObject);
                _additionalTargetObject = null;
            }

            if (_sceneRootObject != null)
            {
                UnityEngine.Object.DestroyImmediate(_sceneRootObject);
                _sceneRootObject = null;
            }

            InvalidateCacheMethod.Invoke(null, null);
        }

        [Test]
        public void AssignedOptions_MergeAdditionalAndDiscoveredScreensOnce()
        {
            UnityUINavigationInstaller installer = CreateInstaller();
            UnityUINavigationScreen menu = CreateScreen(
                "Menu Screen",
                "screens/menu",
                _sceneRootObject.transform);
            CreateScreen(
                "Credits Screen",
                "screens/credits",
                _sceneRootObject.transform);
            _additionalTargetObject = new GameObject("Legacy Screen");
            UnityUINavigationScreen legacy = CreateScreen(
                "Legacy Screen",
                "screens/legacy",
                _additionalTargetObject.transform);

            SerializedObject serializedInstaller =
                new SerializedObject(installer);
            SerializedProperty targets =
                serializedInstaller.FindProperty("targets");
            targets.arraySize = 2;
            targets.GetArrayElementAtIndex(0).objectReferenceValue = legacy;
            targets.GetArrayElementAtIndex(1).objectReferenceValue = menu;
            serializedInstaller.ApplyModifiedPropertiesWithoutUndo();
            InvalidateCacheMethod.Invoke(null, null);
            RefreshCacheMethod.Invoke(null, null);

            Array options = (Array)GetAssignedOptionsMethod.Invoke(
                null,
                new object[] { targets });

            Assert.That(options, Has.Length.EqualTo(3));
            Assert.That(
                GetRoute(options, 0),
                Is.EqualTo("screens/credits"));
            Assert.That(
                GetRoute(options, 1),
                Is.EqualTo("screens/legacy"));
            Assert.That(
                GetRoute(options, 2),
                Is.EqualTo("screens/menu"));
        }

        [Test]
        public void LoadedScreenDiscovery_IsCachedUntilInvalidated()
        {
            CreateInstaller();
            CreateScreen(
                "Menu Screen",
                "screens/menu",
                _sceneRootObject.transform);
            InvalidateCacheMethod.Invoke(null, null);
            RefreshCacheMethod.Invoke(null, null);

            Array first = (Array)GetLoadedScreensMethod.Invoke(null, null);
            Array second = (Array)GetLoadedScreensMethod.Invoke(null, null);

            Assert.That(second, Is.SameAs(first));

            InvalidateCacheMethod.Invoke(null, null);
            RefreshCacheMethod.Invoke(null, null);
            Array refreshed =
                (Array)GetLoadedScreensMethod.Invoke(null, null);

            Assert.That(refreshed, Is.Not.SameAs(first));
        }

        [Test]
        public void RoutePicker_SearchesRouteTargetAndAssetContext()
        {
            Assert.That(
                PickerMatchesMethod.Invoke(
                    null,
                    new object[]
                    {
                        "settings",
                        "Settings",
                        "Menu Catalog · SettingsPopup.prefab",
                        "prefab"
                    }),
                Is.True);
            Assert.That(
                PickerMatchesMethod.Invoke(
                    null,
                    new object[]
                    {
                        "settings",
                        "Settings",
                        "Menu Catalog",
                        "credits"
                    }),
                Is.False);
        }

        [TestCase(1, true)]
        [TestCase(2, false)]
        public void RoutePicker_WhenMatchCountIsNotUnique_DisablesOption(
            int matchCount,
            bool expected)
        {
            Assert.That(
                PickerOptionSelectableMethod.Invoke(
                    null,
                    new object[] { matchCount }),
                Is.EqualTo(expected));
        }

        [Test]
        public void PopupCatalog_WhenReadRepeatedly_ReusesSnapshotUntilInvalidated()
        {
            InvalidateCatalogCacheMethod.Invoke(null, null);
            int first = (int)GetPopupSnapshotGenerationMethod.Invoke(
                null,
                null);
            int repeated = (int)GetPopupSnapshotGenerationMethod.Invoke(
                null,
                null);

            Assert.That(repeated, Is.EqualTo(first));

            InvalidateCatalogCacheMethod.Invoke(null, null);
            int refreshed = (int)GetPopupSnapshotGenerationMethod.Invoke(
                null,
                null);
            Assert.That(refreshed, Is.EqualTo(first + 1));
        }

        [TestCase(PopupDrawerTypeName, false, false, "popup/settings",
            false, false, "Loading")]
        [TestCase(PopupDrawerTypeName, false, true, "popup/settings",
            false, true, "Ambiguous")]
        [TestCase(ScreenDrawerTypeName, false, false, "screens/menu",
            false, false, "Loading")]
        [TestCase(ScreenDrawerTypeName, false, true, "screens/menu",
            false, true, "Ambiguous")]
        public void RouteSelectorState_RepresentsCacheAndDuplicateStatus(
            string drawerTypeName,
            bool isMixed,
            bool cacheReady,
            string value,
            bool isMissing,
            bool isAmbiguous,
            string expected)
        {
            MethodInfo getState = Type.GetType(drawerTypeName, true)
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

        private UnityUINavigationInstaller CreateInstaller()
        {
            _sceneRootObject = new GameObject("Scene Root");
            _sceneRootObject.AddComponent<UnitySceneRoot>();

            GameObject scopeObject = new GameObject("Local Scope");
            scopeObject.transform.SetParent(
                _sceneRootObject.transform,
                false);
            scopeObject.AddComponent<UnityLocalSceneServiceScope>();
            return scopeObject.AddComponent<UnityUINavigationInstaller>();
        }

        private static UnityUINavigationScreen CreateScreen(
            string name,
            string route,
            Transform parent)
        {
            GameObject screenObject = new GameObject(name);
            screenObject.transform.SetParent(parent, false);
            screenObject.AddComponent<CanvasGroup>();
            UnityUINavigationScreen screen =
                screenObject.AddComponent<UnityUINavigationScreen>();
            ScreenRouteField.SetValue(screen, route);
            return screen;
        }

        private static string GetRoute(Array options, int index)
        {
            object option = options.GetValue(index);
            PropertyInfo routeProperty = option.GetType().GetProperty(
                "Route",
                BindingFlags.Public | BindingFlags.Instance);
            return (string)routeProperty.GetValue(option);
        }
    }
}
