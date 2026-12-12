using System.Linq;
using NUnit.Framework;
using UnityArchitect.Systems.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Tests
{
    public sealed class ValueControlPrefabCompositionTests
    {
        private const string SliderPath =
            "Assets/Game/Shell/Shared/Prefabs/Controls/Slider.prefab";
        private const string TogglePath =
            "Assets/Game/Shell/Shared/Prefabs/Controls/Toggle.prefab";

        [Test]
        public void Slider_WhenImported_ComposesNativeControlAndViewAdapter()
        {
            GameObject prefab = LoadPrefab(SliderPath);
            Slider slider = prefab.GetComponent<Slider>();
            MonoBehaviour view = FindRequiredBehaviour(
                prefab,
                "UGuiSliderView");

            Assert.That(slider, Is.Not.Null);
            Assert.That(view, Is.AssignableTo<ISliderView>());
            Assert.That(
                new SerializedObject(view)
                    .FindProperty("target")
                    .objectReferenceValue,
                Is.SameAs(slider));
            Assert.That(slider.fillRect, Is.Not.Null);
            Assert.That(slider.handleRect, Is.Not.Null);
        }

        [Test]
        public void Toggle_WhenImported_ComposesNativeControlAndViewAdapter()
        {
            GameObject prefab = LoadPrefab(TogglePath);
            Toggle toggle = prefab.GetComponent<Toggle>();
            MonoBehaviour view = FindRequiredBehaviour(
                prefab,
                "UGuiToggleView");

            Assert.That(toggle, Is.Not.Null);
            Assert.That(view, Is.AssignableTo<IToggleView>());
            Assert.That(
                new SerializedObject(view)
                    .FindProperty("target")
                    .objectReferenceValue,
                Is.SameAs(toggle));
            Assert.That(toggle.graphic, Is.Not.Null);
            Assert.That(toggle.targetGraphic, Is.Not.Null);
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
