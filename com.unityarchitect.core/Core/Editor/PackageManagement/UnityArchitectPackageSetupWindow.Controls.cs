using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Editor.PackageManagement
{
    public sealed partial class UnityArchitectPackageSetupWindow
    {
        private static readonly GUILayoutOption[] EmptyOptions = Array.Empty<GUILayoutOption>();
        private static readonly GUIContent SharedButtonContent = new GUIContent();

        private static GUIStyle _pageStyle;
        private static GUIStyle _cardStyle;
        private static GUIStyle _pageTitleStyle;
        private static GUIStyle _sectionTitleStyle;
        private static GUIStyle _compactButtonStyle;
        private static GUIStyle _primaryButtonStyle;

        private static void DrawPageHeader(string title, string description)
        {
            EditorGUILayout.LabelField(title, PageTitleStyle);
            EditorGUILayout.LabelField(description, EditorStyles.wordWrappedMiniLabel);
        }

        private static bool CompactButton(string label, float minimumWidth, string tooltip = null)
        {
            SetButtonContent(label, tooltip);
            GUIStyle style = CompactButtonStyle;
            float width = MeasureButtonWidth(SharedButtonContent, style, minimumWidth);
            Rect position = GUILayoutUtility.GetRect(width, width, ControlHeight, ControlHeight, style, EmptyOptions);
            return GUI.Button(position, SharedButtonContent, style);
        }

        private static bool PrimaryButton(string label, float width = 0f)
        {
            SetButtonContent(label, null);
            GUIStyle style = PrimaryButtonStyle;
            float resolvedWidth = MeasureButtonWidth(SharedButtonContent, style, width);
            Rect position = GUILayoutUtility.GetRect(
                resolvedWidth,
                resolvedWidth,
                PrimaryActionHeight,
                PrimaryActionHeight,
                style,
                EmptyOptions);
            return GUI.Button(position, SharedButtonContent, style);
        }

        private static float MeasureButtonWidth(GUIContent content, GUIStyle style, float minimumWidth)
        {
            return Mathf.Max(Mathf.Max(0f, minimumWidth), style.CalcSize(content).x + ButtonHorizontalPadding);
        }

        private static float AccumulateButtonGroupWidth(float currentWidth, string label, GUIStyle style, float minimumWidth = 0f)
        {
            SetButtonContent(label, null);
            return Mathf.Max(currentWidth, MeasureButtonWidth(SharedButtonContent, style, minimumWidth));
        }

        private static void SetButtonContent(string label, string tooltip)
        {
            SharedButtonContent.text = label ?? string.Empty;
            SharedButtonContent.tooltip = tooltip ?? string.Empty;
            SharedButtonContent.image = null;
        }

        private static GUIStyle PageStyle =>
            _pageStyle ??= new GUIStyle { padding = new RectOffset(8, 8, 8, 8) };

        private static GUIStyle CardStyle =>
            _cardStyle ??= new GUIStyle(EditorStyles.helpBox)
            {
                padding = new RectOffset(8, 8, 6, 8),
                margin = new RectOffset(0, 0, 0, 6)
            };

        private static GUIStyle PageTitleStyle =>
            _pageTitleStyle ??= new GUIStyle(EditorStyles.boldLabel)
            {
                fontSize = 14,
                margin = new RectOffset(0, 0, 0, 1)
            };

        private static GUIStyle SectionTitleStyle =>
            _sectionTitleStyle ??= new GUIStyle(EditorStyles.boldLabel)
            {
                margin = new RectOffset(0, 0, 1, 2)
            };

        private static GUIStyle CompactButtonStyle =>
            _compactButtonStyle ??= new GUIStyle(EditorStyles.miniButton)
            {
                fixedHeight = ControlHeight,
                stretchWidth = false,
                stretchHeight = false
            };

        private static GUIStyle PrimaryButtonStyle =>
            _primaryButtonStyle ??= new GUIStyle(GUI.skin.button)
            {
                fixedHeight = PrimaryActionHeight,
                stretchWidth = false,
                stretchHeight = false
            };
    }
}
