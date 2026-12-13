using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Platforms.Unity.UGUI.Presentation;

namespace Game.Tests
{
    public sealed class DropdownPrefabCompositionTests
    {
        private const string DropdownPath =
            "Assets/Game/Shell/Shared/Prefabs/Controls/Dropdown.prefab";
        private const string LocalizedTextPath =
            "Assets/Game/Shell/Shared/Prefabs/Text/LocalizedText.prefab";

        [Test]
        public void Dropdown_WhenImported_UsesNativeControlAndSharedTextPrefabs()
        {
            GameObject dropdownPrefab = LoadPrefab(DropdownPath);
            GameObject localizedTextPrefab = LoadPrefab(LocalizedTextPath);
            Component dropdown = dropdownPrefab.GetComponent(
                "TMPro.TMP_Dropdown");
            UGuiDropdownView view =
                dropdownPrefab.GetComponent<UGuiDropdownView>();

            Assert.That(dropdown, Is.Not.Null);
            Assert.That(view, Is.Not.Null);
            SerializedObject viewSerialized = new SerializedObject(view);
            Assert.That(
                viewSerialized.FindProperty("dropdown").objectReferenceValue,
                Is.SameAs(dropdown));

            UnityLocalizedText[] labels = dropdownPrefab
                .GetComponentsInChildren<UnityLocalizedText>(true);
            Assert.That(labels, Has.Length.EqualTo(2));
            Assert.That(
                labels.Select(value =>
                    PrefabUtility.GetCorrespondingObjectFromOriginalSource(
                        value.gameObject)),
                Is.All.SameAs(localizedTextPrefab));
            Assert.That(
                labels.Select(value => value.FontProfile),
                Is.All.Null,
                "Labels take the font profile the application registers, so a game's profile reaches them.");
            SerializedObject dropdownSerialized =
                new SerializedObject(dropdown);
            Assert.That(
                dropdownSerialized.FindProperty("m_CaptionText")
                    .objectReferenceValue,
                Is.Not.Null);
            Assert.That(
                dropdownSerialized.FindProperty("m_ItemText")
                    .objectReferenceValue,
                Is.Not.Null);

            Transform template = dropdownPrefab.transform.Find("Template");
            Image controlBackground = dropdownPrefab.GetComponent<Image>();
            Image templateBackground = template.GetComponent<Image>();
            Image itemBackground = template.Find(
                    "Viewport/Content/Item/Item Background")
                .GetComponent<Image>();

            Assert.That(template.gameObject.activeSelf, Is.False);
            AssertReadable(
                GetTargetGraphic(labels[0]).color,
                controlBackground.color);
            AssertReadable(
                GetTargetGraphic(labels[1]).color,
                itemBackground.color);
            Assert.That(Luminance(templateBackground.color), Is.LessThan(0.2f));
        }

        private static Graphic GetTargetGraphic(UnityLocalizedText binding)
        {
            Graphic target = new SerializedObject(binding)
                .FindProperty("target")
                .objectReferenceValue as Graphic;
            Assert.That(target, Is.Not.Null);
            return target;
        }

        private static void AssertReadable(Color foreground, Color background)
        {
            Assert.That(
                Mathf.Abs(Luminance(foreground) - Luminance(background)),
                Is.GreaterThan(0.5f));
        }

        private static float Luminance(Color color) =>
            (0.2126f * color.r) +
            (0.7152f * color.g) +
            (0.0722f * color.b);

        private static GameObject LoadPrefab(string path)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(prefab, Is.Not.Null, $"Missing prefab at {path}.");
            return prefab;
        }
    }
}
