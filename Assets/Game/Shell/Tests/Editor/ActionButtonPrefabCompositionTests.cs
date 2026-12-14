using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Localization;
using UnityArchitect.Systems.Presentation;

namespace Game.Tests
{
    public sealed class ActionButtonPrefabCompositionTests
    {
        private const string ActionButtonPath =
            "Assets/Game/Shell/Shared/Prefabs/Controls/ActionButton.prefab";
        private const string IconButtonPath =
            "Assets/Game/Shell/Shared/Prefabs/Controls/IconButton.prefab";
        private const string LocalizedTextPath =
            "Assets/Game/Shell/Shared/Prefabs/Text/LocalizedText.prefab";

        [Test]
        public void ActionButton_LabelIsNestedLocalizedTextPrefab()
        {
            GameObject actionButton = LoadPrefab(ActionButtonPath);
            GameObject localizedText = LoadPrefab(LocalizedTextPath);
            Transform label = actionButton.transform.Find("Label");

            Assert.That(label, Is.Not.Null);
            Assert.That(
                PrefabUtility.GetCorrespondingObjectFromSource(
                    label.gameObject),
                Is.SameAs(localizedText));
        }

        [Test]
        public void ActionButton_NestedLabelOwnsItsBinding()
        {
            GameObject actionButton = LoadPrefab(ActionButtonPath);
            Transform label = actionButton.transform.Find("Label");
            MonoBehaviour view = FindRequiredBehaviour(
                actionButton,
                "UGuiActionButtonView");
            UnityLocalizedText localizedText =
                label.GetComponent<UnityLocalizedText>();

            Assert.That(localizedText, Is.Not.Null);
            Assert.That(localizedText, Is.AssignableTo<IUiTextContent>());
            Assert.That(
                actionButton.GetComponent<UnityLocalizedText>(),
                Is.Null,
                "ActionButton must not own localization for its child text.");

            SerializedObject viewSerialized = new SerializedObject(view);
            Component labelReference = viewSerialized
                .FindProperty("label")
                .objectReferenceValue as Component;
            SerializedObject localizedTextSerialized =
                new SerializedObject(localizedText);
            Component targetReference = localizedTextSerialized
                .FindProperty("target")
                .objectReferenceValue as Component;
            Component textContentReference = viewSerialized
                .FindProperty("textContent")
                .objectReferenceValue as Component;

            Assert.That(labelReference, Is.Not.Null);
            Assert.That(labelReference.gameObject, Is.SameAs(label.gameObject));
            Assert.That(targetReference, Is.SameAs(labelReference));
            Assert.That(textContentReference, Is.SameAs(localizedText));
            Assert.That(
                localizedTextSerialized
                    .FindProperty("localizationKey")
                    .stringValue,
                Is.Empty);
        }

        [Test]
        public void IconButton_HasNoTextAndKeepsTheButtonBehaviour()
        {
            GameObject iconButton = LoadPrefab(IconButtonPath);

            Assert.That(iconButton.GetComponentsInChildren<Component>(true)
                .Any(component => component is TMPro.TMP_Text), Is.False);
            Assert.That(iconButton.transform.childCount, Is.Zero);
            FindRequiredBehaviour(iconButton, "UGuiActionButtonMotion");
            FindRequiredBehaviour(iconButton, "UGuiButtonSensoryFeedback");
            MonoBehaviour view = FindRequiredBehaviour(iconButton, "UGuiActionButtonView");
            Assert.That(view, Is.AssignableTo<IActionButtonView>());
            Assert.That(new SerializedObject(view).FindProperty("label").objectReferenceValue, Is.Null);
        }

        private static MonoBehaviour FindRequiredBehaviour(
            GameObject gameObject,
            string typeName)
        {
            MonoBehaviour behaviour = gameObject
                .GetComponents<MonoBehaviour>()
                .SingleOrDefault(candidate =>
                    candidate != null &&
                    candidate.GetType().Name == typeName);
            Assert.That(
                behaviour,
                Is.Not.Null,
                $"{gameObject.name} must contain {typeName}.");
            return behaviour;
        }

        private static GameObject LoadPrefab(string path)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.That(prefab, Is.Not.Null, $"Missing prefab at {path}.");
            return prefab;
        }
    }
}
