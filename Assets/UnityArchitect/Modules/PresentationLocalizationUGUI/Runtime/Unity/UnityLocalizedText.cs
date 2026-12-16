using System;
using TMPro;
using UnityEngine;
using UnityArchitect.Systems.Localization;
using UnityArchitect.Systems.Presentation;

namespace UnityArchitect.Platforms.Unity.Localization
{
    /// <summary>
    /// Fills a TMP text from a localization key and picks the font for the current locale.
    /// </summary>
    [AddComponentMenu("Unity Architect/Localization/Localized Text")]
    [DisallowMultipleComponent]
    public sealed class UnityLocalizedText :
        MonoBehaviour,
        ILocalizedUiTextContent
    {
        [SerializeField]
        private TMP_Text target;

        [SerializeField]
        [LocalizationKey]
        private string localizationKey = string.Empty;

        [Tooltip("Fonts for this text only. Leave empty to use the profile the application registers.")]
        [SerializeField]
        private LocalizedFontProfile fontProfile;

#if UNITY_EDITOR
        /// <summary>Set by the Editor: shows the key's fallback text while the Editor is not playing.</summary>
        internal static Action<UnityLocalizedText> EditorPreviewRequested;
#endif

        private object[] _arguments = Array.Empty<object>();
        private UnityLocalizationScope _scope;

        public TMP_Text Target => target;

        public string LocalizationKey => localizationKey;

        public LocalizedFontProfile FontProfile => fontProfile;

        public int ArgumentCount => _arguments.Length;

        public void SetLocalizationKey(string key)
        {
            string next = key ?? string.Empty;
            if (string.Equals(localizationKey, next, StringComparison.Ordinal))
            {
                return;
            }

            localizationKey = next;
            _scope?.Refresh(this);
        }

        public void SetLiteralText(string value)
        {
            localizationKey = string.Empty;
            _arguments = Array.Empty<object>();

            if (target != null)
            {
                target.text = value ?? string.Empty;
            }
        }

        public void SetArguments(params object[] arguments)
        {
            object[] next = CopyArguments(arguments);
            if (ArgumentsEqual(_arguments, next))
            {
                return;
            }

            _arguments = next;
            _scope?.Refresh(this);
        }

        public void ClearArguments()
        {
            SetArguments();
        }

        private void Reset()
        {
            target = GetComponent<TMP_Text>();
        }

        private void OnEnable()
        {
            AttachToNearestScope();
            RequestEditorPreview();
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            RequestEditorPreview();
        }
#endif

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        private void RequestEditorPreview()
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                EditorPreviewRequested?.Invoke(this);
            }
#endif
        }

        private void OnTransformParentChanged()
        {
            AttachToNearestScope();
        }

        private void OnDestroy()
        {
            UnityLocalizationScope scope = _scope;
            _scope = null;
            scope?.Unregister(this);
        }

        internal void Attach(UnityLocalizationScope scope)
        {
            if (scope == null)
            {
                throw new ArgumentNullException(nameof(scope));
            }

            if (ReferenceEquals(_scope, scope))
            {
                return;
            }

            UnityLocalizationScope previous = _scope;
            _scope = scope;
            previous?.Unregister(this);
        }

        internal void Detach(UnityLocalizationScope scope)
        {
            if (ReferenceEquals(_scope, scope))
            {
                _scope = null;
            }
        }

        internal void Render(ILocalizationService localization, LocalizedFontProfile defaultProfile = null)
        {
            if (localization == null)
            {
                throw new ArgumentNullException(nameof(localization));
            }

            if (target == null)
            {
                return;
            }

            TMP_FontAsset resolvedFont =
                (fontProfile != null ? fontProfile : defaultProfile)?.Resolve(localization.CurrentLocale);
            if (resolvedFont != null && target.font != resolvedFont)
            {
                target.font = resolvedFont;
            }

            if (string.IsNullOrWhiteSpace(localizationKey))
            {
                return;
            }

            target.text = _arguments.Length == 0
                ? localization.Get(localizationKey)
                : localization.Format(localizationKey, _arguments);
        }

        private void AttachToNearestScope()
        {
            UnityLocalizationScope nearest =
                GetComponentInParent<UnityLocalizationScope>(true);
            if (ReferenceEquals(nearest, _scope))
            {
                return;
            }

            UnityLocalizationScope previous = _scope;
            _scope = null;
            previous?.Unregister(this);
            nearest?.Register(this);
        }

        private static object[] CopyArguments(object[] arguments)
        {
            if (arguments == null || arguments.Length == 0)
            {
                return Array.Empty<object>();
            }

            object[] copy = new object[arguments.Length];
            Array.Copy(arguments, copy, arguments.Length);
            return copy;
        }

        private static bool ArgumentsEqual(object[] left, object[] right)
        {
            if (ReferenceEquals(left, right))
            {
                return true;
            }

            if (left == null || right == null || left.Length != right.Length)
            {
                return false;
            }

            for (int index = 0; index < left.Length; index++)
            {
                if (!Equals(left[index], right[index]))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
