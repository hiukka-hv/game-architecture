using System;
using UnityArchitect.Systems.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    /// <summary>
    /// uGUI slider that implements <see cref="ISliderView"/>.
    /// </summary>
    [AddComponentMenu("Unity Architect/Presentation/UGUI/Slider View")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Slider))]
    public sealed class UGuiSliderView : MonoBehaviour, ISliderView
    {
        [SerializeField]
        private Slider target;

        private bool _isListening;

        public event Action<float> ValueChanged;

        public Slider Target => target;

        public float Value
        {
            get
            {
                EnsureTarget();
                return target.value;
            }
        }

        public bool IsInteractable
        {
            get
            {
                EnsureTarget();
                return target.interactable;
            }
        }

        public bool IsVisible => gameObject.activeSelf;

        public void ValidateConfiguration()
        {
            EnsureTarget();
        }

        public void SetValue(float value)
        {
            EnsureTarget();
            target.SetValueWithoutNotify(value);
        }

        public void SetInteractable(bool isInteractable)
        {
            EnsureTarget();
            if (target.interactable != isInteractable)
            {
                target.interactable = isInteractable;
            }
        }

        public void SetVisible(bool isVisible)
        {
            if (gameObject.activeSelf != isVisible)
            {
                gameObject.SetActive(isVisible);
            }
        }

        private void Reset()
        {
            target = GetComponent<Slider>();
        }

        private void OnEnable()
        {
            EnsureTarget();
            if (!_isListening)
            {
                target.onValueChanged.AddListener(OnValueChanged);
                _isListening = true;
            }
        }

        private void OnDisable()
        {
            if (_isListening && target != null)
            {
                target.onValueChanged.RemoveListener(OnValueChanged);
                _isListening = false;
            }
        }

        private void OnValueChanged(float value)
        {
            ValueChanged?.Invoke(value);
        }

        private void EnsureTarget()
        {
            if (target == null)
            {
                target = GetComponent<Slider>();
            }

            if (target == null)
            {
                throw new InvalidOperationException(
                    $"UGUI slider view '{name}' requires a Slider target.");
            }
        }
    }
}
