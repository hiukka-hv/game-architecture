using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation
{
    /// <summary>
    /// Shows a different visual for each toggle state.
    /// </summary>
    [AddComponentMenu(
        "Unity Architect/Presentation/UGUI/Toggle Visual State View")]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Toggle))]
    public sealed class UGuiToggleVisualStateView : MonoBehaviour
    {
        [SerializeField]
        private Toggle toggle;

        [SerializeField]
        private ImageBinding[] imageBindings = Array.Empty<ImageBinding>();

        [SerializeField]
        private ObjectBinding[] objectBindings = Array.Empty<ObjectBinding>();

        private readonly List<CanvasGroup> _canvasGroupCache =
            new List<CanvasGroup>();
        private bool _isListening;

        public void ValidateConfiguration()
        {
            EnsureToggle();

            if (imageBindings.Length == 0 && objectBindings.Length == 0)
            {
                throw new InvalidOperationException(
                    $"Toggle visual state view '{name}' requires at least one " +
                    "image or object binding.");
            }

            ValidateImageBindings();
            ValidateObjectBindings();
        }

        public void RefreshVisualState()
        {
            EnsureToggle();
            ApplyState(ResolveState());
        }

        private void Reset()
        {
            toggle = GetComponent<Toggle>();
        }

        private void OnEnable()
        {
            EnsureToggle();
            CaptureDefaults();
            Subscribe();
            ApplyState(ResolveState());
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void OnCanvasGroupChanged()
        {
            if (isActiveAndEnabled)
            {
                RefreshVisualState();
            }
        }

        internal void PreviewState(VisualState state)
        {
            CaptureDefaults();
            ApplyState(state);
        }

        internal VisualState ResolveCurrentState()
        {
            EnsureToggle();
            return ResolveState();
        }

        internal UnityEngine.Object[] GetPreviewTargets()
        {
            List<UnityEngine.Object> targets =
                new List<UnityEngine.Object>();
            AddUnique(targets, this);

            for (int index = 0; index < imageBindings.Length; index++)
            {
                AddUnique(targets, imageBindings[index]?.Target);
            }

            for (int index = 0; index < objectBindings.Length; index++)
            {
                AddUnique(targets, objectBindings[index]?.Target);
            }

            return targets.ToArray();
        }

        private void Subscribe()
        {
            if (_isListening || toggle == null)
            {
                return;
            }

            toggle.onValueChanged.AddListener(OnToggleValueChanged);
            _isListening = true;
        }

        private void Unsubscribe()
        {
            if (!_isListening || toggle == null)
            {
                return;
            }

            toggle.onValueChanged.RemoveListener(OnToggleValueChanged);
            _isListening = false;
        }

        private void OnToggleValueChanged(bool _)
        {
            RefreshVisualState();
        }

        private VisualState ResolveState()
        {
            if (!toggle.interactable || !ParentGroupsAllowInteraction())
            {
                return VisualState.Disabled;
            }

            return toggle.isOn
                ? VisualState.On
                : VisualState.Off;
        }

        private bool ParentGroupsAllowInteraction()
        {
            Transform current = transform;
            while (current != null)
            {
                current.GetComponents(_canvasGroupCache);
                for (int index = 0; index < _canvasGroupCache.Count; index++)
                {
                    CanvasGroup group = _canvasGroupCache[index];
                    if (group.enabled && !group.interactable)
                    {
                        return false;
                    }

                    if (group.ignoreParentGroups)
                    {
                        return true;
                    }
                }

                current = current.parent;
            }

            return true;
        }

        private void EnsureToggle()
        {
            if (toggle == null)
            {
                toggle = GetComponent<Toggle>();
            }

            if (toggle == null)
            {
                throw new InvalidOperationException(
                    $"Toggle visual state view '{name}' requires a Toggle.");
            }
        }

        private void ApplyState(VisualState state)
        {
            for (int index = 0; index < imageBindings.Length; index++)
            {
                ImageBinding binding = imageBindings[index];
                binding?.Apply(state, toggle != null && toggle.isOn ? VisualState.On : VisualState.Off);
            }

            for (int index = 0; index < objectBindings.Length; index++)
            {
                ObjectBinding binding = objectBindings[index];
                binding?.Apply(state);
            }
        }

        private void CaptureDefaults()
        {
            for (int index = 0; index < imageBindings.Length; index++)
            {
                imageBindings[index]?.CaptureDefault();
            }
        }

        private void ValidateImageBindings()
        {
            HashSet<Image> targets = new HashSet<Image>();
            for (int index = 0; index < imageBindings.Length; index++)
            {
                ImageBinding binding = imageBindings[index]
                    ?? throw new InvalidOperationException(
                        $"Toggle visual state view '{name}' image binding " +
                        $"{index} is missing.");
                binding.Validate(name, index);
                if (!targets.Add(binding.Target))
                {
                    throw new InvalidOperationException(
                        $"Toggle visual state view '{name}' contains duplicate " +
                        $"image target '{binding.Target.name}'.");
                }
            }
        }

        private void ValidateObjectBindings()
        {
            HashSet<GameObject> targets = new HashSet<GameObject>();
            for (int index = 0; index < objectBindings.Length; index++)
            {
                ObjectBinding binding = objectBindings[index]
                    ?? throw new InvalidOperationException(
                        $"Toggle visual state view '{name}' object binding " +
                        $"{index} is missing.");
                binding.Validate(name, gameObject, index);
                if (!targets.Add(binding.Target))
                {
                    throw new InvalidOperationException(
                        $"Toggle visual state view '{name}' contains duplicate " +
                        $"object target '{binding.Target.name}'.");
                }
            }
        }

        private static void AddUnique(ICollection<UnityEngine.Object> values, UnityEngine.Object value)
        {
            if (value != null && !values.Contains(value))
            {
                values.Add(value);
            }
        }

        internal enum VisualState
        {
            Off = 0,
            On = 1,
            Disabled = 2
        }

        [Serializable]
        private sealed class ImageBinding
        {
            [SerializeField]
            private Image target;

            [SerializeField]
            private ImageState[] states = Array.Empty<ImageState>();

            [NonSerialized]
            private Sprite _defaultSprite;

            [NonSerialized]
            private Color _defaultTint;

            [NonSerialized]
            private bool _isCaptured;

            public Image Target => target;

            public void CaptureDefault()
            {
                if (_isCaptured || target == null)
                {
                    return;
                }

                _defaultSprite = target.sprite;
                _defaultTint = target.color;
                _isCaptured = true;
            }

            // A binding without a Disabled entry keeps its On/Off look while disabled, so a popup that blocks
            // input during its show or close transition does not swap the image to its default.
            public void Apply(VisualState state, VisualState onOff)
            {
                if (target == null)
                {
                    return;
                }

                CaptureDefault();
                ImageState exact = FindState(state) ?? (state == VisualState.Disabled ? FindState(onOff) : null);
                target.sprite = ResolveSprite(exact);
                target.color = ResolveTint(exact);
            }

            public void Validate(string ownerName, int bindingIndex)
            {
                if (target == null)
                {
                    throw new InvalidOperationException(
                        $"Toggle visual state view '{ownerName}' image binding " +
                        $"{bindingIndex} requires an Image target.");
                }

                HashSet<VisualState> knownStates =
                    new HashSet<VisualState>();
                for (int index = 0; index < states.Length; index++)
                {
                    ImageState state = states[index]
                        ?? throw new InvalidOperationException(
                            $"Toggle visual state view '{ownerName}' image " +
                            $"binding {bindingIndex} state {index} is " +
                            "missing.");
                    if (!knownStates.Add(state.State))
                    {
                        throw new InvalidOperationException(
                            $"Toggle visual state view '{ownerName}' image " +
                            $"binding {bindingIndex} contains duplicate " +
                            $"state '{state.State}'.");
                    }
                }
            }

            private ImageState FindState(VisualState state)
            {
                for (int index = 0; index < states.Length; index++)
                {
                    ImageState candidate = states[index];
                    if (candidate != null && candidate.State == state)
                    {
                        return candidate;
                    }
                }

                return null;
            }

            private Sprite ResolveSprite(ImageState exact)
            {
                if (exact != null && exact.OverrideSprite)
                {
                    return exact.Sprite;
                }

                return _defaultSprite;
            }

            private Color ResolveTint(ImageState exact)
            {
                if (exact != null && exact.OverrideTint)
                {
                    return exact.Tint;
                }

                return _defaultTint;
            }
        }

        [Serializable]
        private sealed class ImageState
        {
            [SerializeField]
            private VisualState state;

            [SerializeField]
            private bool overrideSprite;

            [SerializeField]
            private Sprite sprite;

            [SerializeField]
            private bool overrideTint;

            [SerializeField]
            private Color tint = Color.white;

            public VisualState State => state;
            public bool OverrideSprite => overrideSprite;
            public Sprite Sprite => sprite;
            public bool OverrideTint => overrideTint;
            public Color Tint => tint;
        }

        [Serializable]
        private sealed class ObjectBinding
        {
            [SerializeField]
            private GameObject target;

            [SerializeField]
            private VisualState[] activeStates =
                Array.Empty<VisualState>();

            public GameObject Target => target;

            public void Apply(VisualState state)
            {
                if (target == null)
                {
                    return;
                }

                bool isActive = Array.IndexOf(activeStates, state) >= 0;
                if (target.activeSelf != isActive)
                {
                    target.SetActive(isActive);
                }
            }

            public void Validate(string ownerName, GameObject owner, int bindingIndex)
            {
                if (target == null)
                {
                    throw new InvalidOperationException(
                        $"Toggle visual state view '{ownerName}' object binding " +
                        $"{bindingIndex} requires a GameObject target.");
                }

                if (ReferenceEquals(target, owner))
                {
                    throw new InvalidOperationException(
                        $"Toggle visual state view '{ownerName}' cannot control " +
                        "its own active state.");
                }

                if (activeStates.Length == 0)
                {
                    throw new InvalidOperationException(
                        $"Toggle visual state view '{ownerName}' object binding " +
                        $"{bindingIndex} requires at least one active state.");
                }
            }
        }
    }
}
