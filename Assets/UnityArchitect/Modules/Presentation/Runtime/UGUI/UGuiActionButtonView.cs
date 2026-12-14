using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityArchitect.Systems.Presentation;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    /// <summary>
    /// uGUI button that implements <see cref="IActionButtonView"/>. The label is optional: an icon-only button
    /// (the shell's IconButton) has none, and <see cref="SetLabel"/> then does nothing.
    /// </summary>
    [AddComponentMenu("Unity Architect/Presentation/UGUI/Action Button View")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class UGuiActionButtonView :
        MonoBehaviour,
        IActionButtonView
    {
        [SerializeField]
        private Button button;

        [SerializeField]
        private TMP_Text label;

        [SerializeField]
        private MonoBehaviour textContent;

        [SerializeField]
        private GameObject busyIndicator;

        [SerializeField]
        private UGuiActionButtonMotion motion;

        [SerializeField]
        private bool hideLabelWhileBusy;

        private bool _requestedInteractable = true;
        private bool _isBusy;
        private bool _isListening;

        public event Action Clicked;

        public Button Button => button;
        public TMP_Text Label => label;
        public bool IsInteractable => _requestedInteractable && !_isBusy;
        public bool IsBusy => _isBusy;
        public bool IsVisible => gameObject.activeSelf;

        public void ValidateConfiguration()
        {
            EnsureReferences();
            motion.ValidateConfiguration();
        }

        public void SetLabel(string value)
        {
            EnsureReferences();
            IUiTextContent content = ResolveTextContent();
            if (content != null)
            {
                content.SetLiteralText(value);
                return;
            }

            if (label != null)
            {
                label.text = value ?? string.Empty;
            }
        }

        public void SetInteractable(bool isInteractable)
        {
            EnsureReferences();
            if (_requestedInteractable == isInteractable)
            {
                return;
            }

            _requestedInteractable = isInteractable;
            ApplyState(false);
        }

        public void SetBusy(bool isBusy)
        {
            EnsureReferences();
            if (_isBusy == isBusy)
            {
                return;
            }

            _isBusy = isBusy;
            ApplyState(false);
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
            button = GetComponent<Button>();
            motion = GetComponent<UGuiActionButtonMotion>();
            label = GetComponentInChildren<TMP_Text>(true);
            textContent = FindTextContent(label);
        }

        private void OnEnable()
        {
            EnsureReferences();
            if (!_isListening)
            {
                button.onClick.AddListener(OnClicked);
                _isListening = true;
            }

            ApplyState(true);
        }

        private void OnDisable()
        {
            if (_isListening && button != null)
            {
                button.onClick.RemoveListener(OnClicked);
                _isListening = false;
            }
        }

        private void OnClicked()
        {
            if (!IsInteractable)
            {
                return;
            }

            motion.PlayRelease();
            Clicked?.Invoke();
        }

        private void ApplyState(bool instant)
        {
            bool effectiveInteractable = IsInteractable;
            button.interactable = effectiveInteractable;
            bool hasBusyIndicator = busyIndicator != null;
            if (hasBusyIndicator)
            {
                busyIndicator.SetActive(_isBusy);
            }

            bool shouldHideLabel =
                _isBusy && hasBusyIndicator && hideLabelWhileBusy;
            if (label != null)
            {
                label.gameObject.SetActive(!shouldHideLabel);
            }

            motion.SetInteractionState(effectiveInteractable, _isBusy, instant);
        }

        private void EnsureReferences()
        {
            if (button == null)
            {
                button = GetComponent<Button>();
            }

            if (motion == null)
            {
                motion = GetComponent<UGuiActionButtonMotion>();
            }

            if (label == null)
            {
                label = GetComponentInChildren<TMP_Text>(true);
            }

            if (button == null ||
                motion == null)
            {
                throw new InvalidOperationException(
                    $"Action button view '{name}' requires a Button " +
                    "and UGUI action button motion.");
            }

            _ = ResolveTextContent();
        }

        private IUiTextContent ResolveTextContent()
        {
            if (textContent != null)
            {
                if (textContent is IUiTextContent configuredContent)
                {
                    return configuredContent;
                }

                throw new InvalidOperationException(
                    $"Action button view '{name}' text content " +
                    $"'{textContent.GetType().FullName}' must implement " +
                    $"{nameof(IUiTextContent)}.");
            }

            textContent = FindTextContent(label);
            return textContent as IUiTextContent;
        }

        private static MonoBehaviour FindTextContent(TMP_Text targetLabel)
        {
            if (targetLabel == null)
            {
                return null;
            }

            MonoBehaviour[] behaviours =
                targetLabel.GetComponents<MonoBehaviour>();
            for (int index = 0; index < behaviours.Length; index++)
            {
                MonoBehaviour behaviour = behaviours[index];
                if (behaviour is IUiTextContent)
                {
                    return behaviour;
                }
            }

            return null;
        }
    }
}
