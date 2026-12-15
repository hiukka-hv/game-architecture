using System.Linq;
using Game.Shop;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Platforms.Unity.UGUI.Presentation;
using UnityArchitect.Platforms.Unity.UINavigation;

namespace Game.Tests
{
    public sealed class ShopPopupCompositionTests
    {
        private const string PopupPath =
            "Assets/Game/Shell/Menu/Shop/Prefabs/" +
            "ShopPopup.prefab";
        private const string CatalogPath =
            "Assets/Game/Shell/Menu/Configs/" +
            "MenuUINavigationCatalog.asset";
        private const string AddressableGroupPath =
            "Assets/AddressableAssetsData/AssetGroups/" +
            "Menu.asset";
        private const string PackRowPath = "Assets/Game/Shell/Menu/Shop/Prefabs/ShopPackRow.prefab";
        private const string ActionButtonPath =
            "Assets/Game/Shell/Shared/Prefabs/Controls/" +
            "ActionButton.prefab";
        private const string LocalizedTextPath =
            "Assets/Game/Shell/Shared/Prefabs/Text/LocalizedText.prefab";
        private const string PopupGuid =
            "f97fc755e17141c081574ad8228a1931";

        [Test]
        public void ShopPopup_WhenImported_IsCompleteSharedPrefabMvpPopup()
        {
            GameObject popup = Load<GameObject>(PopupPath);
            Assert.That(
                popup.GetComponentsInChildren<UnityUINavigationPopup>(true),
                Has.Length.EqualTo(1));
            ShopView view = RequireSingle<ShopView>(popup);
            ShopPresenterBinder binder =
                RequireSingle<ShopPresenterBinder>(popup);
            Assert.That(view.gameObject.name, Is.EqualTo("View"));
            Assert.That(binder.gameObject.name, Is.EqualTo("Presenter"));
            Assert.That(view.gameObject.activeSelf, Is.False);
            Assert.DoesNotThrow(view.ValidateConfiguration);
            Transform template = view.transform.Find("VisualRoot/PackList/ShopPackRow");
            Assert.That(template, Is.Not.Null);
            Assert.That(template.gameObject.activeSelf, Is.False);
            Assert.That(
                PrefabUtility.GetCorrespondingObjectFromOriginalSource(template.gameObject),
                Is.SameAs(Load<GameObject>(PackRowPath)));
            Assert.That(
                view.transform.Find("VisualRoot/StatusText"),
                Is.Not.Null);

            AssertSharedRoots<UGuiActionButtonView>(
                popup,
                ActionButtonPath,
                3);
            // Status, Restore and Close labels, and the row template's five texts and Buy label.
            AssertLocalizedTextRoots(popup, 9, 0);
        }

        [Test]
        public void ShopCatalog_WhenImported_IsAddressableKeepAlivePopup()
        {
            UINavigationCatalog catalog =
                Load<UINavigationCatalog>(CatalogPath);
            Assert.DoesNotThrow(catalog.Validate);
            Assert.That(catalog.Entries, Has.Count.EqualTo(2), "settings and shop; debug lives in the Persistent catalog");
            UINavigationCatalogEntry entry = catalog.Entries.Single(
                value => value.Route == "shop");
            Assert.That(entry.ResourceKey, Is.EqualTo(PopupGuid));
            Assert.That(
                entry.LoadPolicy,
                Is.EqualTo(UINavigationLoadPolicy.KeepAlive));
            Assert.That(
                entry.PreloadMode,
                Is.EqualTo(UINavigationPreloadMode.None));

            UnityEngine.Object group =
                AssetDatabase.LoadMainAssetAtPath(AddressableGroupPath);
            SerializedProperty entries = new SerializedObject(group)
                .FindProperty("m_SerializeEntries");
            bool found = false;
            for (int index = 0; index < entries.arraySize; index++)
            {
                SerializedProperty item =
                    entries.GetArrayElementAtIndex(index);
                if (item.FindPropertyRelative("m_GUID").stringValue !=
                    PopupGuid)
                {
                    continue;
                }

                Assert.That(
                    item.FindPropertyRelative("m_Address").stringValue,
                    Is.EqualTo("ShopPopup"));
                found = true;
            }

            Assert.That(found, Is.True, "Shop popup is not Addressable.");
        }

        private static void AssertSharedRoots<TComponent>(
            GameObject root,
            string sourcePath,
            int expectedCount)
            where TComponent : Component
        {
            GameObject source = Load<GameObject>(sourcePath);
            TComponent[] components =
                root.GetComponentsInChildren<TComponent>(true);
            Assert.That(components, Has.Length.EqualTo(expectedCount));
            foreach (TComponent component in components)
            {
                Assert.That(
                    PrefabUtility.GetCorrespondingObjectFromOriginalSource(
                        component.gameObject),
                    Is.SameAs(source));
            }
        }

        private static void AssertLocalizedTextRoots(
            GameObject root,
            int expectedTextCount,
            int expectedButtonCount)
        {
            GameObject textSource = Load<GameObject>(LocalizedTextPath);
            GameObject buttonSource = Load<GameObject>(ActionButtonPath);
            GameObject[] sourceRoots = root
                .GetComponentsInChildren<UnityLocalizedText>(true)
                .Select(component =>
                    PrefabUtility.GetCorrespondingObjectFromOriginalSource(
                        component.gameObject))
                .ToArray();

            Assert.That(
                sourceRoots.Count(source => source == textSource),
                Is.EqualTo(expectedTextCount));
            Assert.That(
                sourceRoots.Count(source => source == buttonSource),
                Is.EqualTo(expectedButtonCount));
            Assert.That(
                sourceRoots.All(source =>
                    source == textSource || source == buttonSource),
                Is.True);
        }

        private static T RequireSingle<T>(GameObject root)
            where T : Component
        {
            T[] values = root.GetComponentsInChildren<T>(true);
            Assert.That(values, Has.Length.EqualTo(1));
            return values[0];
        }

        private static T Load<T>(string path)
            where T : UnityEngine.Object
        {
            T value = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.That(value, Is.Not.Null, $"Missing asset '{path}'.");
            return value;
        }
    }
}
