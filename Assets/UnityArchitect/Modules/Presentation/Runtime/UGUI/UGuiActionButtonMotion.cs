using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    [AddComponentMenu("Unity Architect/Presentation/UGUI/Action Button Motion")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Button))]
    public sealed class UGuiActionButtonMotion :
        MonoBehaviour,
        IPointerEnterHandler,
        IPointerExitHandler,
        IPointerDownHandler,
        IPointerUpHandler,
        ISelectHandler,
        IDeselectHandler,
        ISubmitHandler
    {
        private const float ScaleEpsilon = 0.0001f;

        [SerializeField]
        private Button button;

        [SerializeField]
        private RectTransform motionTarget;

        [SerializeField]
        private Graphic background;

        [SerializeField]
        private CanvasGroup canvasGroup;

        [SerializeField]
        private UGuiActionButtonMotionConfig config;

        private Color _baseColor = Color.white;
        private float _baseAlpha = 1f;
        private bool _isPointerInside;
        private bool _isPointerDown;
        private bool _isSelected;
        private bool _isInteractable = true;
        private bool _isBusy;
        private bool _isCaptured;
        private ReleasePhase _releasePhase;

        public Button Button => button;
        public RectTransform MotionTarget => motionTarget;
        public UGuiActionButtonMotionConfig Config => config;
        public bool IsBusy => _isBusy;

        public void ValidateConfiguration()
        {
            EnsureReferences();
            config.Validate();

            if (button.transition != Selectable.Transition.None)
            {
                throw new InvalidOperationException(
                    $"Action button motion '{name}' requires the native " +
                    "Unity Button transition to be None so custom motion " +
                    "does not compete with the native transition.");
            }
        }

        public void SetInteractionState(
            bool isInteractable,
            bool isBusy,
            bool instant = false)
        {
            EnsureCaptured();
            _isInteractable = isInteractable;
            _isBusy = isBusy;

            if (!isInteractable || isBusy)
            {
                _isPointerDown = false;
                _releasePhase = ReleasePhase.None;
            }

            if (instant)
            {
                ApplyImmediate();
            }
        }

        public void PlayRelease()
        {
            if (!_isInteractable || _isBusy)
            {
                return;
            }

            _isPointerDown = false;
            _releasePhase = ReleasePhase.Expand;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            _isPointerInside = true;
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _isPointerInside = false;
            _isPointerDown = false;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (_isInteractable && !_isBusy)
            {
                _isPointerDown = true;
                _releasePhase = ReleasePhase.None;
            }
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            if (_isPointerDown)
            {
                PlayRelease();
            }
        }

        public void OnSelect(BaseEventData eventData)
        {
            _isSelected = true;
        }

        public void OnDeselect(BaseEventData eventData)
        {
            _isSelected = false;
            _isPointerDown = false;
        }

        public void OnSubmit(BaseEventData eventData)
        {
            PlayRelease();
        }

        internal void Tick(float unscaledDeltaTime)
        {
            EnsureCaptured();

            if (unscaledDeltaTime < 0f ||
                float.IsNaN(unscaledDeltaTime) ||
                float.IsInfinity(unscaledDeltaTime))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(unscaledDeltaTime));
            }

            float duration = _releasePhase == ReleasePhase.None
                ? config.TransitionDuration
                : config.ReleaseDuration * 0.5f;
            float interpolation = Mathf.Clamp01(unscaledDeltaTime / duration);
            float targetScale = ResolveTargetScale();
            Vector3 currentScale = motionTarget.localScale;
            float nextScale = Mathf.Lerp(
                currentScale.x,
                targetScale,
                interpolation);

            if (Mathf.Abs(nextScale - targetScale) <= ScaleEpsilon)
            {
                nextScale = targetScale;
                AdvanceReleasePhase();
            }

            motionTarget.localScale = new Vector3(
                nextScale,
                nextScale,
                currentScale.z);
            background.color = Color.Lerp(
                background.color,
                ResolveTargetColor(),
                interpolation);
            canvasGroup.alpha = Mathf.MoveTowards(
                canvasGroup.alpha,
                ResolveTargetAlpha(),
                interpolation);
        }

        private void Reset()
        {
            button = GetComponent<Button>();
            motionTarget = transform as RectTransform;
            background = GetComponent<Graphic>();
            canvasGroup = GetComponent<CanvasGroup>();
        }

        private void OnEnable()
        {
            EnsureCaptured();
            ApplyImmediate();
        }

        private void Update()
        {
            Tick(Time.unscaledDeltaTime);
        }

        private void EnsureCaptured()
        {
            if (_isCaptured)
            {
                return;
            }

            ValidateConfiguration();
            _baseColor = background.color;
            _baseAlpha = canvasGroup.alpha;
            _isInteractable = button.interactable;
            _isCaptured = true;
        }

        private void EnsureReferences()
        {
            if (button == null)
            {
                button = GetComponent<Button>();
            }

            if (motionTarget == null)
            {
                motionTarget = transform as RectTransform;
            }

            if (background == null)
            {
                background = GetComponent<Graphic>();
            }

            if (canvasGroup == null)
            {
                canvasGroup = GetComponent<CanvasGroup>();
            }

            if (button == null ||
                motionTarget == null ||
                background == null ||
                canvasGroup == null ||
                config == null)
            {
                throw new InvalidOperationException(
                    $"Action button motion '{name}' requires a Button, " +
                    "RectTransform, Graphic, CanvasGroup, and motion config.");
            }
        }

        private void ApplyImmediate()
        {
            float scale = ResolveTargetScale();
            Vector3 current = motionTarget.localScale;
            motionTarget.localScale = new Vector3(scale, scale, current.z);
            background.color = ResolveTargetColor();
            canvasGroup.alpha = ResolveTargetAlpha();
        }

        private void AdvanceReleasePhase()
        {
            if (_releasePhase == ReleasePhase.Expand)
            {
                _releasePhase = ReleasePhase.Settle;
            }
            else if (_releasePhase == ReleasePhase.Settle)
            {
                _releasePhase = ReleasePhase.None;
            }
        }

        private float ResolveTargetScale()
        {
            if (!_isInteractable || _isBusy)
            {
                return 1f;
            }

            switch (_releasePhase)
            {
                case ReleasePhase.Expand:
                    return config.ReleaseOvershootScale;
                case ReleasePhase.Settle:
                    return ResolveRestingScale();
                default:
                    return _isPointerDown
                        ? config.PressedScale
                        : ResolveRestingScale();
            }
        }

        private float ResolveRestingScale()
        {
            return _isPointerInside || _isSelected
                ? config.HighlightedScale
                : 1f;
        }

        private Color ResolveTargetColor()
        {
            float brightness = 1f;
            if (_isBusy)
            {
                brightness = config.BusyBrightness;
            }
            else if (_isInteractable)
            {
                if (_isPointerDown)
                {
                    brightness = config.PressedBrightness;
                }
                else if (_isPointerInside || _isSelected)
                {
                    brightness = config.HighlightedBrightness;
                }
            }

            return new Color(
                Mathf.Clamp01(_baseColor.r * brightness),
                Mathf.Clamp01(_baseColor.g * brightness),
                Mathf.Clamp01(_baseColor.b * brightness),
                _baseColor.a);
        }

        private float ResolveTargetAlpha()
        {
            return _isInteractable || _isBusy
                ? _baseAlpha
                : _baseAlpha * config.DisabledAlpha;
        }

        private enum ReleasePhase
        {
            None = 0,
            Expand = 1,
            Settle = 2
        }
    }
}
