using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Presentation;

namespace Game.Tests
{
    public sealed class ActionButtonPrefabCompositionTests
    {
        private const string ActionButtonPath =
            "Assets/Game/Presentation/Prefabs/Controls/ActionButton.prefab";
        private const string LocalizedTextPath =
            "Assets/Game/Presentation/Prefabs/Text/LocalizedText.prefab";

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
        public void ActionButton_NestedLabelKeepsViewAndLocalizationReferences()
        {
            GameObject actionButton = LoadPrefab(ActionButtonPath);
            Transform label = actionButton.transform.Find("Label");
            MonoBehaviour view = FindRequiredBehaviour(
                actionButton,
                "UGuiActionButtonView");
            MonoBehaviour localizedText = FindRequiredBehaviour(
                label.gameObject,
                "UnityLocalizedText");
            Assert.That(localizedText, Is.AssignableTo<IUiTextContent>());

            SerializedObject viewSerialized = new SerializedObject(view);
            Component labelReference = viewSerialized
                .FindProperty("label")
                .objectReferenceValue as Component;
            SerializedObject localizedTextSerialized =
                new SerializedObject(localizedText);
            Component targetReference = localizedTextSerialized
                .FindProperty("target")
                .objectReferenceValue as Component;

            Assert.That(labelReference, Is.Not.Null);
            Assert.That(labelReference.gameObject, Is.SameAs(label.gameObject));
            Assert.That(targetReference, Is.SameAs(labelReference));
            Assert.That(
                localizedTextSerialized
                    .FindProperty("localizationKey")
                    .stringValue,
                Is.EqualTo("ui.action.start"));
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
