using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.EditorUi
{
    /// <summary>Shared editor styles, created on first use, and selection colors.</summary>
    public static class EditorUiStyles
    {
        private static GUIStyle _pageTitle;
        private static GUIStyle _subtitle;
        private static GUIStyle _sectionTitle;
        private static GUIStyle _status;
        private static GUIStyle _listPrimary;
        private static GUIStyle _listSecondary;
        private static GUIStyle _listBadge;
        private static GUIStyle _compactButton;
        private static GUIStyle _primaryButton;
        private static GUIStyle _toolbarButton;

        public static GUIStyle PageTitle =>
            _pageTitle ??= CreatePageTitle();

        public static GUIStyle Subtitle =>
            _subtitle ??= CreateSubtitle();

        public static GUIStyle SectionTitle =>
            _sectionTitle ??= CreateSectionTitle();

        public static GUIStyle Status =>
            _status ??= CreateStatus();

        public static GUIStyle ListPrimary =>
            _listPrimary ??= CreateListPrimary();

        public static GUIStyle ListSecondary =>
            _listSecondary ??= CreateListSecondary();

        public static GUIStyle ListBadge =>
            _listBadge ??= CreateListBadge();

        public static GUIStyle CompactButton =>
            _compactButton ??= CreateCompactButton();

        public static GUIStyle PrimaryButton =>
            _primaryButton ??= CreatePrimaryButton();

        public static GUIStyle ToolbarButton =>
            _toolbarButton ??= CreateToolbarButton();

        public static Color SelectionFillColor =>
            EditorGUIUtility.isProSkin
                ? new Color(0.20f, 0.48f, 0.78f, 0.45f)
                : new Color(0.18f, 0.45f, 0.82f, 0.28f);

        public static Color SelectionAccentColor =>
            new Color(0.20f, 0.58f, 0.95f, 1f);

        private static GUIStyle CreatePageTitle()
        {
            return new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 14,
                margin = new RectOffset(0, 0, 0, 1)
            };
        }

        private static GUIStyle CreateSubtitle()
        {
            return new GUIStyle(EditorStyles.wordWrappedMiniLabel)
            {
                margin = new RectOffset(0, 0, 0, 2)
            };
        }

        private static GUIStyle CreateSectionTitle()
        {
            return new GUIStyle(EditorStyles.boldLabel)
            {
                margin = new RectOffset(0, 0, 1, 2)
            };
        }

        private static GUIStyle CreateStatus()
        {
            return new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip
            };
        }

        private static GUIStyle CreateListPrimary()
        {
            return new GUIStyle(EditorStyles.label)
            {
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                margin = new RectOffset()
            };
        }

        private static GUIStyle CreateListSecondary()
        {
            return new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                clipping = TextClipping.Clip,
                margin = new RectOffset()
            };
        }

        private static GUIStyle CreateListBadge()
        {
            return new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleRight,
                clipping = TextClipping.Clip,
                margin = new RectOffset()
            };
        }

        private static GUIStyle CreateCompactButton()
        {
            return new GUIStyle(EditorStyles.miniButton)
            {
                fixedHeight = EditorUiMetrics.ControlHeight,
                stretchWidth = false,
                stretchHeight = false
            };
        }

        private static GUIStyle CreatePrimaryButton()
        {
            return new GUIStyle(GUI.skin.button)
            {
                fixedHeight = EditorUiMetrics.PrimaryActionHeight,
                stretchWidth = false,
                stretchHeight = false
            };
        }

        private static GUIStyle CreateToolbarButton()
        {
            return new GUIStyle(EditorStyles.toolbarButton)
            {
                fixedHeight = EditorUiMetrics.ToolbarHeight,
                stretchWidth = false,
                stretchHeight = false
            };
        }
    }
}
