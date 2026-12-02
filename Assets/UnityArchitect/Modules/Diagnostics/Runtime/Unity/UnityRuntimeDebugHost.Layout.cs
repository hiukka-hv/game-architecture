using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Profiling;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Platforms.Unity.Bootstrap;

namespace UnityArchitect.Platforms.Unity.Diagnostics
{
    public sealed partial class UnityRuntimeDebugHost
    {
        private float CalculateScale()
        {
            float shortEdge = Mathf.Min(Screen.safeArea.width, Screen.safeArea.height);
            float preferred = shortEdge / _config.ReferenceShortEdge * _config.UiScale;
            return Mathf.Min(Mathf.Clamp(preferred, 0.75f, 6f), shortEdge / 360f);
        }

        internal static float GetToolsHeight(float width)
        {
            return WideToolsHeight;
        }

        internal static float GetNavigationHeight(float width)
        {
            return GetGroupNavigationHeight(width) +
                   ControlGap +
                   MinimumTouchTarget;
        }

        internal static int GetGroupColumnCount(float width)
        {
            float fourColumnWidth = MinimumTouchTarget * 4f +
                                    ControlGap * 3f;
            if (width >= fourColumnWidth)
            {
                return 4;
            }

            float twoColumnWidth = MinimumTouchTarget * 2f + ControlGap;
            return width >= twoColumnWidth ? 2 : 1;
        }

        internal static float GetPageListContentHeight(int pageCount)
        {
            if (pageCount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(pageCount));
            }

            return pageCount == 0
                ? 0f
                : pageCount * PageRowHeight +
                  (pageCount - 1) * ControlGap;
        }

        private static float GetGroupNavigationHeight(float width)
        {
            int columnCount = GetGroupColumnCount(width);
            int rowCount = (4 + columnCount - 1) / columnCount;
            return rowCount * MinimumTouchTarget +
                   (rowCount - 1) * ControlGap;
        }

        private static bool IsCompactLayout(float width)
        {
            return width < CompactWidth;
        }

        private static Rect GetScaledSafeArea(float scale)
        {
            Rect safeArea = Screen.safeArea;

            return new Rect(
                safeArea.x / scale,
                (Screen.height - safeArea.yMax) / scale,
                safeArea.width / scale,
                safeArea.height / scale);
        }

        private float CalculateContentHeight(DebugPage page, float width)
        {
            float height = 56f;

            for (int index = 0;
                 index < page.Controls.Count;
                 index++)
            {
                DebugControl control = page.Controls[index];
                if (ControlMatches(control))
                {
                    height += GetControlHeight(control, width) + 8f;
                }
            }

            return height;
        }

        private float GetControlHeight(DebugControl control, float width)
        {
            bool compact = width < CompactWidth;
            if (control is DebugTextArea area)
            {
                if (area.Expand)
                {
                    return Mathf.Max(240f, 32f + _textAreaStyle.CalcHeight(
                        new GUIContent(GetCachedText(area)), Mathf.Max(1f, width))) + _expandedTextExtra;
                }
                return 240f;
            }

            if (control is DebugChoice choice)
            {
                return 112f;
            }

            if (control is DebugActionRow row)
            {
                // Reserve a second row on narrow displays without shrinking touch targets.
                int columns = GetActionColumns(row, width);
                return ((row.Buttons.Count + columns - 1) / columns) *
                    (MinimumTouchTarget + ControlGap);
            }
            if (control is DebugHeader)
            {
                return 52f;
            }

            if (control is DebugValue value)
            {
                float valueWidth = compact ? width : width - Mathf.Min(300f, width * 0.42f) - 12f;
                float textHeight = _valueStyle.CalcHeight(new GUIContent(GetCachedValue(value)), Mathf.Max(1f, valueWidth));
                return Mathf.Max(compact ? CompactRowHeight : RowHeight, textHeight + (compact ? 38f : 0f));
            }

            return compact && !(control is DebugButton)
                ? CompactRowHeight
                : RowHeight;
        }

        private int GetActionColumns(DebugActionRow row, float width)
        {
            float minimumWidth = MinimumTouchTarget;
            foreach (DebugButton button in row.Buttons)
            {
                minimumWidth = Mathf.Max(minimumWidth,
                    _buttonStyle.CalcSize(new GUIContent(button.IsDestructive ? "CONFIRM: " + button.Label : button.Label)).x);
            }
            return Mathf.Max(1, Mathf.Min(row.Buttons.Count,
                Mathf.FloorToInt((width + ControlGap) / (minimumWidth + ControlGap))));
        }

        private void EnsureStyles()
        {
            if (_panelStyle != null)
            {
                return;
            }

            _panelStyle = new GUIStyle(GUI.skin.box)
            {
                padding = new RectOffset(16, 16, 16, 16)
            };

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 26,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };

            _headerStyle = new GUIStyle(_titleStyle)
            {
                fontSize = 24,
                alignment = TextAnchor.LowerLeft
            };

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 22,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true
            };

            _valueStyle = new GUIStyle(_labelStyle)
            {
                alignment = TextAnchor.MiddleRight
            };

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 20,
                wordWrap = true,
                fontStyle = FontStyle.Bold
            };

            _dangerButtonStyle = new GUIStyle(_buttonStyle);
            _dangerButtonStyle.normal.textColor = new Color(1f, 0.45f, 0.4f);
            _dangerButtonStyle.hover.textColor = Color.white;

            _navigationStyle = new GUIStyle(_buttonStyle)
            {
                fontSize = 20,
                wordWrap = true
            };

            _selectedNavigationStyle = new GUIStyle(_navigationStyle);
            _selectedNavigationStyle.normal.textColor =
                new Color(0.3f, 0.85f, 1f);

            _textFieldStyle = new GUIStyle(GUI.skin.textField)
            {
                fontSize = 22,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(12, 12, 8, 8)
            };

            _placeholderStyle = new GUIStyle(_textFieldStyle)
            {
                normal =
                {
                    textColor = new Color(1f, 1f, 1f, 0.45f)
                }
            };
            _textAreaStyle = new GUIStyle(_textFieldStyle)
            {
                alignment = TextAnchor.UpperLeft,
                wordWrap = true
            };
        }
    }
}
