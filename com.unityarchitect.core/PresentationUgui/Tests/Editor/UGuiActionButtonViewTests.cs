using System.Reflection;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Tests
{
    public sealed class UGuiActionButtonViewTests
    {
        private Button _button;
        private UGuiActionButtonMotionConfig _config;
        private GameObject _gameObject;
        private GameObject _busyIndicator;
        private TextMeshProUGUI _label;
        private UGuiActionButtonView _view;

        [SetUp]
        public void SetUp()
        {
            _config = ScriptableObject.CreateInstance<
                UGuiActionButtonMotionConfig>();
            _gameObject = new GameObject(
                "ActionButton",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image),
                typeof(CanvasGroup),
                typeof(Button));
            _gameObject.SetActive(false);
            _button = _gameObject.GetComponent<Button>();
            _button.transition = Selectable.Transition.None;

            GameObject labelObject = new GameObject(
                "Label",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(TextMeshProUGUI));
            labelObject.transform.SetParent(_gameObject.transform, false);
            _label = labelObject.GetComponent<TextMeshProUGUI>();

            _busyIndicator = new GameObject(
                "BusyIndicator",
                typeof(RectTransform));
            _busyIndicator.transform.SetParent(
                _gameObject.transform,
                false);

            UGuiActionButtonMotion motion =
                _gameObject.AddComponent<UGuiActionButtonMotion>();
            SerializedObject motionSerialized =
                new SerializedObject(motion);
            motionSerialized.FindProperty("button").objectReferenceValue =
                _button;
            motionSerialized.FindProperty("motionTarget").objectReferenceValue =
                _gameObject.GetComponent<RectTransform>();
            motionSerialized.FindProperty("background").objectReferenceValue =
                _gameObject.GetComponent<Image>();
            motionSerialized.FindProperty("canvasGroup").objectReferenceValue =
                _gameObject.GetComponent<CanvasGroup>();
            motionSerialized.FindProperty("config").objectReferenceValue =
                _config;
            motionSerialized.ApplyModifiedPropertiesWithoutUndo();

            _view = _gameObject.AddComponent<UGuiActionButtonView>();
            SerializedObject viewSerialized =
                new SerializedObject(_view);
            viewSerialized.FindProperty("button").objectReferenceValue =
                _button;
            viewSerialized.FindProperty("label").objectReferenceValue =
                _label;
            viewSerialized.FindProperty("busyIndicator").objectReferenceValue =
                _busyIndicator;
            viewSerialized.FindProperty("hideLabelWhileBusy").boolValue = true;
            viewSerialized.FindProperty("motion").objectReferenceValue =
                motion;
            viewSerialized.ApplyModifiedPropertiesWithoutUndo();
            _gameObject.SetActive(true);
            InvokeLifecycle("OnEnable");
        }

        private void InvokeLifecycle(string methodName)
        {
            MethodInfo method = typeof(UGuiActionButtonView).GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(_view, null);
        }

        [TearDown]
        public void TearDown()
        {
            UnityEngine.Object.DestroyImmediate(_gameObject);
            UnityEngine.Object.DestroyImmediate(_config);
        }

        [Test]
        public void SetBusy_WhenIndicatorExists_OwnsVisualAndInteraction()
        {
            _view.SetBusy(true);

            Assert.That(_view.IsBusy, Is.True);
            Assert.That(_view.IsInteractable, Is.False);
            Assert.That(_button.interactable, Is.False);
            Assert.That(_label.gameObject.activeSelf, Is.False);
            Assert.That(_busyIndicator.activeSelf, Is.True);
        }

        [Test]
        public void SetBusy_WhenIndicatorIsMissing_KeepsLabelVisible()
        {
            SerializedObject serialized = new SerializedObject(_view);
            serialized.FindProperty("busyIndicator").objectReferenceValue = null;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            _view.SetBusy(true);

            Assert.That(_view.IsBusy, Is.True);
            Assert.That(_view.IsInteractable, Is.False);
            Assert.That(_button.interactable, Is.False);
            Assert.That(_label.gameObject.activeSelf, Is.True);
        }

        [Test]
        public void IconOnly_WithoutLabel_StaysUsable()
        {
            UnityEngine.Object.DestroyImmediate(_label.gameObject);
            SerializedObject serialized = new SerializedObject(_view);
            serialized.FindProperty("label").objectReferenceValue = null;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            Assert.DoesNotThrow(() => _view.ValidateConfiguration());
            Assert.DoesNotThrow(() => _view.SetLabel("Ignored"));
            _view.SetBusy(true);

            Assert.That(_button.interactable, Is.False);
            Assert.That(_view.Label, Is.Null);
        }

        [Test]
        public void SetLabel_WhenCalled_UpdatesText()
        {
            _view.SetLabel("Start");

            Assert.That(_label.text, Is.EqualTo("Start"));
        }

        [Test]
        public void SetLabel_WhenTextContentExists_DelegatesLiteralOwnership()
        {
            RecordingTextContent content =
                _label.gameObject.AddComponent<RecordingTextContent>();

            _view.SetLabel("Continue");

            Assert.That(content.Value, Is.EqualTo("Continue"));
            Assert.That(_label.text, Is.Not.EqualTo("Continue"));
        }

        [Test]
        public void UGuiTextContent_WhenDriven_UpdatesConfiguredTarget()
        {
            UGuiTextContent content =
                _label.gameObject.AddComponent<UGuiTextContent>();
            SerializedObject serialized = new SerializedObject(content);
            serialized.FindProperty("target").objectReferenceValue = _label;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            content.SetLiteralText("Settings");

            Assert.That(_label.text, Is.EqualTo("Settings"));
        }

        [Test]
        public void Click_WhenEnabled_RaisesOneSemanticViewEvent()
        {
            int callCount = 0;
            _view.Clicked += () => callCount++;

            _button.onClick.Invoke();

            Assert.That(callCount, Is.EqualTo(1));
        }

        [Test]
        public void SetVisible_WhenToggled_PreservesSingleListener()
        {
            int callCount = 0;
            _view.Clicked += () => callCount++;

            _view.SetVisible(false);
            InvokeLifecycle("OnDisable");
            _view.SetVisible(true);
            InvokeLifecycle("OnEnable");
            _button.onClick.Invoke();

            Assert.That(callCount, Is.EqualTo(1));
            Assert.That(_view.IsVisible, Is.True);
        }

        private sealed class RecordingTextContent :
            MonoBehaviour,
            UnityArchitect.Systems.Presentation.IUiTextContent
        {
            public string Value { get; private set; } = string.Empty;

            public void SetLiteralText(string value)
            {
                Value = value;
            }
        }
    }
}
