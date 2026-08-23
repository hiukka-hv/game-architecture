using System;
using UnityArchitect.Systems.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    [AddComponentMenu("Unity Architect/Presentation/UGUI/Toggle View")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Toggle))]
    public sealed class UGuiToggleView : MonoBehaviour, IToggleView
    {
        [SerializeField]
        private Toggle target;

        private bool _isListening;

        public event Action<bool> ValueChanged;

        public Toggle Target => target;

        public bool IsOn
        {
            get
            {
                EnsureTarget();
                return target.isOn;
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

        public void SetIsOn(bool isOn)
        {
            EnsureTarget();
            target.SetIsOnWithoutNotify(isOn);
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
            target = GetComponent<Toggle>();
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

        private void OnValueChanged(bool isOn)
        {
            ValueChanged?.Invoke(isOn);
        }

        private void EnsureTarget()
        {
            if (target == null)
            {
                target = GetComponent<Toggle>();
            }

            if (target == null)
            {
                throw new InvalidOperationException(
                    $"UGUI toggle view '{name}' requires a Toggle target.");
            }
        }
    }
}
