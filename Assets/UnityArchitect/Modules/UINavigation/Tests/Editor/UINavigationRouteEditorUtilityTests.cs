using System;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Scene;

namespace UnityArchitect.Platforms.Unity.UINavigation.Tests
{
    public sealed class UINavigationRouteEditorUtilityTests
    {
        private const string UtilityTypeName =
            "UnityArchitect.Platforms.Unity.UINavigation.Editor." +
            "UINavigationRouteEditorUtility, " +
            "UnityArchitect.Platforms.Unity.UINavigation.Editor";
        private const string PickerTypeName =
            "UnityArchitect.Platforms.Unity.UINavigation.Editor." +
            "UINavigationRoutePicker, " +
            "UnityArchitect.Platforms.Unity.UINavigation.Editor";

        private static readonly Type UtilityType =
            Type.GetType(UtilityTypeName, true);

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

        private static readonly FieldInfo ScreenRouteField =
            typeof(UnityUINavigationScreen).GetField(
                "route",
                BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly MethodInfo PickerMatchesMethod =
            Type.GetType(PickerTypeName, true).GetMethod(
                "MatchesSearch",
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

            Array first = (Array)GetLoadedScreensMethod.Invoke(null, null);
            Array second = (Array)GetLoadedScreensMethod.Invoke(null, null);

            Assert.That(second, Is.SameAs(first));

            InvalidateCacheMethod.Invoke(null, null);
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
