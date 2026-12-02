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
        internal static Rect GetFpsRect(Rect safeArea, RuntimeDebugCorner corner, Vector2 contentSize, Vector2 offset)
        {
            float width = Mathf.Min(safeArea.width, contentSize.x);
            float height = Mathf.Min(safeArea.height, contentSize.y);
            bool right = corner == RuntimeDebugCorner.TopRight || corner == RuntimeDebugCorner.BottomRight;
            bool bottom = corner == RuntimeDebugCorner.BottomLeft || corner == RuntimeDebugCorner.BottomRight;
            float x = right ? safeArea.xMax - width - offset.x : safeArea.x + offset.x;
            float y = bottom ? safeArea.yMax - height - offset.y : safeArea.y + offset.y;
            return new Rect(Mathf.Clamp(x, safeArea.x, safeArea.xMax - width),
                Mathf.Clamp(y, safeArea.y, safeArea.yMax - height), width, height);
        }

        private void DrawFpsLauncher()
        {
            if (_fpsStyle == null)
            {
                _fpsStyle = new GUIStyle(GUI.skin.label)
                {
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.UpperLeft,
                    padding = new RectOffset(0, 0, 0, 0)
                };
                _fpsStyle.normal.textColor = Color.white;
                _fpsErrorStyle = new GUIStyle(_fpsStyle);
                _fpsErrorStyle.normal.textColor = new Color(1f, 0.25f, 0.25f);
            }
            _fpsStyle.fontSize = _config.FpsFontSize;
            _fpsErrorStyle.fontSize = _config.FpsFontSize;
            Rect safeArea = GetScaledSafeArea(1f);
            Vector2 textSize = _fpsStyle.CalcSize(new GUIContent(_fpsText));
            bool hasErrors = !string.IsNullOrEmpty(_errorText);
            Vector2 badgeSize = hasErrors
                ? _fpsErrorStyle.CalcSize(new GUIContent(_errorText)) : Vector2.zero;
            float badgeWidth = hasErrors ? Mathf.Max(56f, badgeSize.x) : 0f;
            float gap = hasErrors ? 8f : 0f;
            Rect rect = GetFpsRect(safeArea, _config.FpsCorner,
                new Vector2(textSize.x + gap + badgeWidth, Mathf.Max(textSize.y, badgeSize.y)),
                _config.FpsOffset);
            Rect text = new Rect(rect.x, rect.y, Mathf.Max(1f, rect.width - badgeWidth - gap), rect.height);
            GUI.Label(text, _fpsText, _fpsStyle);
            bool bottom = _config.FpsCorner == RuntimeDebugCorner.BottomLeft ||
                _config.FpsCorner == RuntimeDebugCorner.BottomRight;
            float touchHeight = Mathf.Min(safeArea.height, Mathf.Max(56f, rect.height));
            float touchY = Mathf.Clamp(bottom ? rect.yMax - touchHeight : rect.y,
                safeArea.y, safeArea.yMax - touchHeight);
            Rect textTouch = new Rect(text.x, touchY, text.width, touchHeight);
            if (GUI.Button(textTouch, GUIContent.none, GUIStyle.none))
            {
                _open = true;
                _navigation.DismissPicker();
                _nextValueRefresh = 0f;
                _preparedPage = -1;
            }
            if (hasErrors)
            {
                Rect badge = new Rect(text.xMax + gap, rect.y, badgeWidth, rect.height);
                _fpsErrorStyle.alignment = TextAnchor.UpperRight;
                GUI.Label(badge, _errorText, _fpsErrorStyle);
                if (GUI.Button(new Rect(badge.x, touchY, badge.width, touchHeight),
                    GUIContent.none, GUIStyle.none))
                {
                    OpenErrors();
                }
            }
        }

        private void OpenErrors()
        {
            if (_busy || _pageRegistry == null)
            {
                return;
            }
            for (int index = 0; index < _pageRegistry.Count; index++)
            {
                if (string.Equals(_pageRegistry.GetId(index), _logsPageId, StringComparison.OrdinalIgnoreCase))
                {
                    _showErrors();
                    _navigation.SelectPage(index, _pageRegistry.Count);
                    OnPageSelectionChanged();
                    _open = true;
                    return;
                }
            }
        }

        private void CloseHub()
        {
            _pendingDestructiveAction = null;
            _openChoice = null;
            _navigation.DismissPicker();
            _open = false;
            GUI.FocusControl(null);
        }
    }
}
