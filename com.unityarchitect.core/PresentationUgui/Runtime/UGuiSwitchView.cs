using System;
using System.Collections;
using UnityArchitect.Systems.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    /// <summary>
    /// Animated on/off switch that implements <see cref="IToggleView"/>.
    /// </summary>
    [AddComponentMenu("Unity Architect/Presentation/UGUI/Switch View")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Toggle))]
    public sealed class UGuiSwitchView : MonoBehaviour, IToggleView
    {
        [Header("Input")]
        [SerializeField]
        private Toggle target;

        [SerializeField]
        private RectTransform handle;

        [SerializeField]
        private UGuiToggleVisualStateView visualState;

        [SerializeField]
        private Vector2 offHandlePosition = new Vector2(-16f, 0f);

        [SerializeField]
        private Vector2 onHandlePosition = new Vector2(16f, 0f);

        [Min(0f)]
        [SerializeField]
        private float transitionDuration = 0.12f;

        private Coroutine _transition;
        private bool _isListening;

        public event Action<bool> ValueChanged;

        public bool IsOn
        {
            get
            {
                EnsureConfiguration();
                return target.isOn;
            }
        }

        public bool IsInteractable
        {
            get
            {
                EnsureConfiguration();
                return target.interactable;
            }
        }

        public bool IsVisible => gameObject.activeSelf;

        public void ValidateConfiguration()
        {
            EnsureConfiguration();
        }

        public void SetIsOn(bool isOn)
        {
            EnsureConfiguration();
            target.SetIsOnWithoutNotify(isOn);
            ApplyVisualState(isOn, false);
        }

        public void SetInteractable(bool isInteractable)
        {
            EnsureConfiguration();
            if (target.interactable != isInteractable)
            {
                target.interactable = isInteractable;
            }

            ApplyVisualState(target.isOn, false);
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
            visualState = GetComponent<UGuiToggleVisualStateView>();
        }

        private void OnEnable()
        {
            EnsureConfiguration();
            if (!_isListening)
            {
                target.onValueChanged.AddListener(OnValueChanged);
                _isListening = true;
            }

            ApplyVisualState(target.isOn, false);
        }

        private void OnDisable()
        {
            StopTransition();
            if (_isListening && target != null)
            {
                target.onValueChanged.RemoveListener(OnValueChanged);
                _isListening = false;
            }
        }

        private void OnValueChanged(bool isOn)
        {
            ApplyVisualState(isOn, true);
            ValueChanged?.Invoke(isOn);
        }

        private void ApplyVisualState(bool isOn, bool animate)
        {
            StopTransition();

            Vector2 targetPosition = isOn
                ? onHandlePosition
                : offHandlePosition;
            visualState?.RefreshVisualState();

            if (!animate ||
                transitionDuration <= 0f ||
                !Application.isPlaying)
            {
                handle.anchoredPosition = targetPosition;
                return;
            }

            _transition = StartCoroutine(AnimateVisualState(targetPosition));
        }

        private IEnumerator AnimateVisualState(Vector2 targetPosition)
        {
            Vector2 initialPosition = handle.anchoredPosition;
            float elapsed = 0f;

            while (elapsed < transitionDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float progress = Mathf.Clamp01(elapsed / transitionDuration);
                float eased = progress * progress * (3f - 2f * progress);
                handle.anchoredPosition = Vector2.Lerp(initialPosition, targetPosition, eased);
                yield return null;
            }

            handle.anchoredPosition = targetPosition;
            _transition = null;
        }

        private void StopTransition()
        {
            if (_transition == null)
            {
                return;
            }

            StopCoroutine(_transition);
            _transition = null;
        }

        private void EnsureConfiguration()
        {
            if (target == null)
            {
                target = GetComponent<Toggle>();
            }

            if (target == null)
            {
                throw new InvalidOperationException(
                    $"UGUI switch view '{name}' requires a Toggle target.");
            }

            if (handle == null)
            {
                throw new InvalidOperationException(
                    $"UGUI switch view '{name}' requires a handle transform.");
            }

            if (float.IsNaN(transitionDuration) ||
                float.IsInfinity(transitionDuration) ||
                transitionDuration < 0f)
            {
                throw new InvalidOperationException(
                    $"UGUI switch view '{name}' transition duration must " +
                    "be finite and non-negative.");
            }

            visualState?.ValidateConfiguration();
        }
    }
}
