using System;
using System.Collections.Generic;
using System.Text;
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
        private void DrawContent(Rect rect)
        {
            if (_pageRegistry.Count == 0)
            {
                GUI.Label(rect, "No debug providers registered.", _labelStyle);
                return;
            }

            DebugPage page = _pageRegistry.GetOrCreatePage(_navigation.SelectedPage);

            float contentWidth = Mathf.Max(1f, rect.width - ScrollbarWidth);
            _expandedTextExtra = 0f;
            int expandedCount = 0;
            foreach (DebugControl control in page.Controls)
            {
                if (control is DebugTextArea area && area.Expand && ControlMatches(control))
                {
                    expandedCount++;
                }
            }
            if (expandedCount > 0)
            {
                _expandedTextExtra = Mathf.Max(0f, rect.height -
                    CalculateContentHeight(page, contentWidth)) / expandedCount;
            }
            float contentHeight = CalculateContentHeight(page, contentWidth);
            Rect viewRect = new Rect(0f, 0f, rect.width - ScrollbarWidth, contentHeight);

            _contentScroll = GUI.BeginScrollView(rect, _contentScroll, viewRect);

            try
            {
                float y = 0f;
                int visibleControlCount = 0;

                for (int index = 0;
                     index < page.Controls.Count;
                     index++)
                {
                    DebugControl control = page.Controls[index];
                    if (!ControlMatches(control))
                    {
                        continue;
                    }

                    float controlHeight = GetControlHeight(control, contentWidth);
                    DrawControl(control, new Rect(0f, y, viewRect.width, controlHeight));

                    y += controlHeight + 8f;
                    visibleControlCount++;
                }

                if (visibleControlCount == 0)
                {
                    GUI.Label(
                        new Rect(0f, y, viewRect.width, RowHeight),
                        "No controls match the current search.",
                        _labelStyle);
                    y += RowHeight;
                }

                GUI.Label(new Rect(0f, y + 8f, viewRect.width, 40f), BuildFooterStatus(), _valueStyle);
            }
            finally
            {
                GUI.EndScrollView();
            }
        }

        private void DrawControl(DebugControl control, Rect rect)
        {
            bool previousEnabled = GUI.enabled;
            Color previousContentColor = GUI.contentColor;
            try
            {
                GUI.enabled = previousEnabled && !_busy;
                if (control is DebugHeader header)
                {
                    GUI.Label(rect, header.Label, _headerStyle);
                    return;
                }

                if (control is DebugActionRow actions)
                {
                    DrawActionRow(actions, rect);
                    return;
                }

                if (control is DebugChoice choice)
                {
                    DrawChoice(choice, rect);
                    return;
                }

                if (control is DebugTextArea area)
                {
                    DrawTextArea(area, rect);
                    return;
                }

                DrawLabelledControl(control, rect);
            }
            catch (ExitGUIException)
            {
                throw;
            }
            catch (Exception exception)
            {
                ReportControlFailure(control, control.Label, exception);
            }
            finally
            {
                GUI.enabled = previousEnabled;
                GUI.contentColor = previousContentColor;
            }
        }

        private void DrawActionRow(DebugActionRow actions, Rect rect)
        {
            int columns = GetActionColumns(actions, rect.width);
            float width = (rect.width - (columns - 1) * ControlGap) / columns;
            for (int index = 0; index < actions.Buttons.Count; index++)
            {
                DrawButton(actions.Buttons[index], new Rect(
                    rect.x + (index % columns) * (width + ControlGap),
                    rect.y + (index / columns) * (MinimumTouchTarget + ControlGap),
                    width, MinimumTouchTarget));
            }
        }

        // Draws a label plus an input for the value, button, toggle, slider and text-field controls.
        private void DrawLabelledControl(DebugControl control, Rect rect)
        {
            bool compact = rect.width < CompactWidth;
            float labelWidth = Mathf.Min(300f, rect.width * 0.42f);
            Rect labelRect = compact
                ? new Rect(rect.x, rect.y, rect.width, 34f)
                : new Rect(rect.x, rect.y, labelWidth, rect.height);
            Rect fieldRect = compact
                ? new Rect(rect.x, rect.y + 38f, rect.width, rect.height - 38f)
                : new Rect(rect.x + labelWidth + 12f, rect.y, rect.width - labelWidth - 12f, rect.height);

            if (control is DebugValue value)
            {
                GUI.Label(labelRect, value.Label, _labelStyle);
                GUI.Label(fieldRect, GetCachedValue(value), _valueStyle);
            }
            else if (control is DebugButton button)
            {
                DrawButton(button, rect);
            }
            else if (control is DebugToggle toggle)
            {
                DrawToggle(toggle, labelRect, fieldRect);
            }
            else if (control is DebugSlider slider)
            {
                float current = slider.GetValue();
                GUI.Label(labelRect, $"{slider.Label}: {current:0.00}", _labelStyle);
                float next = GUI.HorizontalSlider(fieldRect, current, slider.Minimum, slider.Maximum);

                ApplySliderValue(slider, current, next);
            }
            else if (control is DebugTextField textField)
            {
                GUI.Label(labelRect, textField.Label, _labelStyle);
                string current = textField.GetValue();
                string next = GUI.TextField(fieldRect, current, _textFieldStyle);

                if (!_busy && !string.Equals(current, next, StringComparison.Ordinal))
                {
                    _pendingDestructiveAction = null;
                    textField.SetValue(next);
                }
            }
        }

        private void DrawToggle(DebugToggle toggle, Rect labelRect, Rect fieldRect)
        {
            bool current = toggle.GetValue();
            bool next = GUI.Toggle(fieldRect, current, current ? "ON" : "OFF", _buttonStyle);
            GUI.Label(labelRect, toggle.Label, _labelStyle);

            if (next != current && !_busy)
            {
                _pendingDestructiveAction = null;
                RunAsync(
                    $"Set {toggle.Label}",
                    token => toggle.SetValueAsync(next, token));
            }
        }

        private void DrawTextArea(DebugTextArea area, Rect rect)
        {
            GUI.Label(new Rect(rect.x, rect.y, rect.width, 30f), area.Label, _labelStyle);
            string text = GetCachedText(area);
            Rect viewport = new Rect(rect.x, rect.y + 32f, rect.width, rect.height - 32f);
            if (area.Expand)
            {
                GUI.TextArea(viewport, text, _textAreaStyle);
                return;
            }

            float width = Mathf.Max(1f, rect.width - 24f);
            float height = Mathf.Max(viewport.height, _textAreaStyle.CalcHeight(new GUIContent(text), width));
            _textScroll.TryGetValue(area, out Vector2 scroll);
            _textScroll[area] = GUI.BeginScrollView(viewport, scroll, new Rect(0f, 0f, width, height));
            try
            {
                GUI.TextArea(new Rect(0f, 0f, width, height), text, _textAreaStyle);
            }
            finally
            {
                GUI.EndScrollView();
            }
        }

        private void ApplySliderValue(DebugSlider slider, float current, float next)
        {
            if (!_busy && _shutdownSource != null && !Mathf.Approximately(current, next))
            {
                _pendingDestructiveAction = null;
                slider.SetValue(next);
            }
        }

        private void ReportControlFailure(object source, string label, Exception exception)
        {
            _pendingDestructiveAction = null;
            _operationFailed = true;
            _status = $"{label}: {exception.Message}";
            // Bound repeated repaint failures by their source, not exception text.
            // Reload explicitly allows another diagnostic attempt to be logged.
            if (_reportedFailures.Add(source))
            {
                ReportException(exception);
            }
        }

        private void DrawButton(DebugButton button, Rect rect)
        {
            bool awaitingConfirmation = IsAwaitingConfirmation(button);

            string text = awaitingConfirmation
                ? $"CONFIRM: {button.Label}"
                : button.Label;

            bool previousEnabled = GUI.enabled;
            bool clicked;
            try
            {
                GUI.enabled = previousEnabled && !_busy;
                clicked = GUI.Button(rect, text, button.IsDestructive ? _dangerButtonStyle : _buttonStyle);
            }
            finally
            {
                GUI.enabled = previousEnabled;
            }

            if (!clicked)
            {
                return;
            }

            if (button.IsDestructive && !awaitingConfirmation)
            {
                BeginDestructiveConfirmation(button);
                return;
            }

            _pendingDestructiveAction = null;
            RunAsync(button.Label, button.ExecuteAsync);
        }

        private bool IsAwaitingConfirmation(DebugButton button)
        {
            return ReferenceEquals(_pendingDestructiveAction, button) &&
                Time.unscaledTime <= _pendingDestructiveUntil;
        }

        private void BeginDestructiveConfirmation(DebugButton button)
        {
            _pendingDestructiveAction = button;
            _pendingDestructiveUntil = Time.unscaledTime + _config.DestructiveConfirmationSeconds;
            _status = $"Tap again within {_config.DestructiveConfirmationSeconds:G} seconds to confirm.";
        }

        private void DrawChoice(DebugChoice choice, Rect rect)
        {
            IReadOnlyList<string> options = choice.Options();
            int selected = choice.Selected();
            GUI.Label(new Rect(rect.x, rect.y, rect.width, 32f), choice.Label, _labelStyle);
            string label = selected >= 0 && selected < options.Count ? options[selected] :
                options.Count == 0 ? "No items — Refresh to retry" : $"Choose ({options.Count})…";
            Color previousColor = GUI.contentColor;
            if (selected >= 0 && selected < options.Count && choice.Severity != null)
            {
                GUI.contentColor = SeverityColor(choice.Severity(selected));
            }
            bool clicked = GUI.Button(new Rect(rect.x, rect.y + 36f, rect.width, 72f), label, _navigationStyle);
            GUI.contentColor = previousColor;
            if (clicked)
            {
                _openChoice = choice;
                _choiceSearch = string.Empty;
                _choiceScroll = Vector2.zero;
                GUI.FocusControl(null);
            }
        }

        private void DrawChoicePicker(Rect safeArea)
        {
            DebugChoice choice = _openChoice;
            Rect panel = GetPanelRect(safeArea);
            GUI.Box(panel, GUIContent.none, _panelStyle);
            GUI.Label(new Rect(panel.x + 12f, panel.y + 8f, panel.width - 124f, 56f),
                choice.Label, _headerStyle);
            if (GUI.Button(new Rect(panel.xMax - 104f, panel.y + 8f, 92f, 56f), "Back", _buttonStyle))
            {
                _openChoice = null;
                GUI.FocusControl(null);
                return;
            }
            Rect search = new Rect(panel.x + 12f, panel.y + 76f, panel.width - 24f, 56f);
            string query = GUI.TextField(search, _choiceSearch, _textFieldStyle);
            if (query != _choiceSearch)
            {
                _choiceSearch = query;
                _choiceScroll = Vector2.zero;
            }
            if (query.Length == 0)
            {
                GUI.Label(search, "Search items…", _placeholderStyle);
            }
            IReadOnlyList<string> options = choice.Options();
            int selected = choice.Selected();
            int matches = 0;
            for (int index = 0; index < options.Count; index++)
            {
                if (options[index].IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    matches++;
                }
            }
            Rect list = new Rect(panel.x + 12f, search.yMax + 12f, panel.width - 24f,
                Mathf.Max(56f, panel.yMax - search.yMax - 24f));
            if (matches == 0)
            {
                GUI.Label(list, "No matching items. Clear the search, or go Back and Refresh.", _labelStyle);
                return;
            }
            _choiceScroll = GUI.BeginScrollView(list, _choiceScroll,
                new Rect(0f, 0f, list.width - 26f, matches * 88f));
            try
            {
                int row = 0;
                for (int index = 0; index < options.Count; index++)
                {
                    if (options[index].IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        continue;
                    }
                    Color previous = GUI.contentColor;
                    GUI.contentColor = choice.Severity == null ? Color.white : SeverityColor(choice.Severity(index));
                    bool clicked = GUI.Button(new Rect(0f, row++ * 88f, list.width - 26f, 80f),
                        (index == selected ? "✓ " : "") + options[index],
                        index == selected ? _selectedNavigationStyle : _navigationStyle);
                    GUI.contentColor = previous;
                    if (clicked && !_busy)
                    {
                        int captured = index;
                        _pendingDestructiveAction = null;
                        _openChoice = null;
                        _valueCache.Clear();
                        _textCache.Clear();
                        _textScroll.Clear();
                        GUI.FocusControl(null);
                        RunAsync("Select " + choice.Label, token => choice.SelectAsync(captured, token));
                    }
                }
            }
            finally
            {
                GUI.EndScrollView();
            }
        }
    }
}
