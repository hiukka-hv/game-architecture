using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Profiling;
using UnityArchitect.Core.Diagnostics;

namespace UnityArchitect.Platforms.Unity.Diagnostics
{
    // Every user action the panel offers. The view only forwards events here, so tests drive
    // the same paths without a UI Toolkit panel.
    public sealed partial class UnityRuntimeDebugHost
    {
        internal bool IsHubOpen => _open;
        internal bool ShowsLauncher => _overlays == null || _overlays.IsShown(DebugOverlay.Fps);
        internal bool IsBusy => _busy;
        internal bool ShowsStatus => _busy || _operationFailed;
        internal bool OperationFailed => _operationFailed;
        internal string FpsText => _fpsText;
        internal string ErrorText => _errorText;
        internal string Search => _search;
        internal string PageSearch => _pageSearch;
        internal string ChoiceSearch => _choiceSearch;
        internal DebugChoice OpenChoiceControl => _openChoice;
        internal RuntimeDebugPageRegistry Pages => _pageRegistry;
        internal RuntimeDebugNavigationState Navigation => _navigation;

        internal void OpenHub()
        {
            _open = true;
            _navigation.DismissPicker();
            _nextValueRefresh = 0f;
            _preparedPage = -1;
            _viewDirty = true;
        }

        internal void OpenErrors()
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

        internal void CloseHub()
        {
            _pendingDestructiveAction = null;
            _openChoice = null;
            _navigation.DismissPicker();
            _open = false;
            _viewDirty = true;
        }

        // Escape and the Back gesture leave the innermost layer first.
        internal void GoBack()
        {
            if (_openChoice != null)
            {
                CloseChoice();
            }
            else if (_navigation.DismissPicker())
            {
                _viewDirty = true;
            }
            else
            {
                CloseHub();
            }
        }

        internal void SelectGroup(DebugPageGroup group)
        {
            if (_busy || _pageRegistry == null || _pageRegistry.GetPageCount(group) == 0 ||
                _pageRegistry.GetGroup(_navigation.SelectedPage) == group)
            {
                return;
            }

            _navigation.SelectPage(_pageRegistry.GetPageIndex(group, 0), _pageRegistry.Count);
            OnPageSelectionChanged();
        }

        internal void MovePage(int offset)
        {
            if (_busy || _pageRegistry == null || _pageRegistry.Count == 0)
            {
                return;
            }

            DebugPageGroup group = _pageRegistry.GetGroup(_navigation.SelectedPage);
            if (_navigation.MoveSelection(offset, _pageRegistry.GetPageIndex(group, 0),
                    _pageRegistry.GetPageCount(group), _pageRegistry.Count))
            {
                OnPageSelectionChanged();
            }
        }

        internal void TogglePagePicker()
        {
            if (_busy || _pageRegistry == null)
            {
                return;
            }

            if (_navigation.TogglePicker(_pageRegistry.Count))
            {
                _pendingDestructiveAction = null;
            }
            _viewDirty = true;
        }

        internal void SelectPage(int index)
        {
            if (_busy || _pageRegistry == null)
            {
                return;
            }

            _navigation.SelectPage(index, _pageRegistry.Count);
            OnPageSelectionChanged();
        }

        internal bool PageMatches(int pageIndex)
        {
            string query = _pageSearch?.Trim();
            if (string.IsNullOrEmpty(query))
            {
                return true;
            }

            return _pageRegistry.GetDisplayName(pageIndex).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   _pageRegistry.GetId(pageIndex).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        internal void SetSearch(string value)
        {
            _search = value ?? string.Empty;
            _viewDirty = true;
        }

        internal void SetPageSearch(string value)
        {
            _pageSearch = value ?? string.Empty;
            _viewDirty = true;
        }

        internal void SetChoiceSearch(string value)
        {
            _choiceSearch = value ?? string.Empty;
            _viewDirty = true;
        }

        internal void ReloadValues()
        {
            if (_busy)
            {
                return;
            }

            _preparedPage = -1;
            _reportedFailures.Clear();
            _operationFailed = false;
            _valueCache.Clear();
            _textCache.Clear();
            _nextValueRefresh = 0f;
            _status = "Values refreshed";
            _viewDirty = true;
        }

        internal void PressButton(DebugButton button)
        {
            if (_busy)
            {
                return;
            }

            if (button.IsDestructive && !IsAwaitingConfirmation(button))
            {
                BeginDestructiveConfirmation(button);
                return;
            }

            _pendingDestructiveAction = null;
            RunAsync(button.Label, button.ExecuteAsync);
        }

        internal string GetButtonText(DebugButton button)
        {
            return IsAwaitingConfirmation(button) ? $"CONFIRM: {button.Label}" : button.Label;
        }

        internal void SetToggle(DebugToggle toggle, bool next)
        {
            if (_busy)
            {
                return;
            }

            _pendingDestructiveAction = null;
            RunAsync($"Set {toggle.Label}", token => toggle.SetValueAsync(next, token));
        }

        internal void ApplySliderValue(DebugSlider slider, float current, float next)
        {
            if (!_busy && _shutdownSource != null && !Mathf.Approximately(current, next))
            {
                _pendingDestructiveAction = null;
                slider.SetValue(next);
            }
        }

        internal void SetTextValue(DebugTextField field, string next)
        {
            if (_busy || string.Equals(field.GetValue(), next, StringComparison.Ordinal))
            {
                return;
            }

            _pendingDestructiveAction = null;
            field.SetValue(next);
        }

        internal void OpenChoice(DebugChoice choice)
        {
            if (_busy)
            {
                return;
            }

            _openChoice = choice;
            _choiceSearch = string.Empty;
            _viewDirty = true;
        }

        internal void CloseChoice()
        {
            _openChoice = null;
            _viewDirty = true;
        }

        internal void SelectChoiceOption(int index)
        {
            DebugChoice choice = _openChoice;
            if (_busy || choice == null)
            {
                return;
            }

            _pendingDestructiveAction = null;
            _openChoice = null;
            _valueCache.Clear();
            _textCache.Clear();
            _viewDirty = true;
            RunAsync("Select " + choice.Label, token => choice.SelectAsync(index, token));
        }

        internal static string GetChoiceText(IReadOnlyList<string> options, int selected)
        {
            return selected >= 0 && selected < options.Count ? options[selected] :
                options.Count == 0 ? "No items — Reload to retry" : $"Choose ({options.Count})…";
        }

        internal static string GetGroupDisplayName(DebugPageGroup group)
        {
            switch (group)
            {
                case DebugPageGroup.Overview:
                    return "APP";
                case DebugPageGroup.Modules:
                    return "MODULES";
                case DebugPageGroup.Data:
                    return "DATA";
                case DebugPageGroup.Logs:
                    return "LOGS";
                default:
                    throw new ArgumentOutOfRangeException(nameof(group), group, "Debug page group is not supported.");
            }
        }

        internal void ReportControlFailure(object source, string label, Exception exception)
        {
            _pendingDestructiveAction = null;
            _operationFailed = true;
            _status = $"{label}: {exception.Message}";
            // Bound repeated refresh failures by their source, not exception text.
            // Reload explicitly allows another diagnostic attempt to be logged.
            if (_reportedFailures.Add(source))
            {
                ReportException(exception);
            }
        }

        internal string GetStatusSummary()
        {
            const int maximumSummaryLength = 160;
            string summary = _status.Replace('\r', ' ').Replace('\n', ' ');
            if (summary.Length > maximumSummaryLength)
            {
                summary = summary.Substring(0, maximumSummaryLength) + "…";
            }
            return _operationFailed ? summary + " See Logs for details." : summary;
        }

        internal string BuildFooterStatus()
        {
            string status = _busy ? "Working…" : _status;
            if (!_config.ShowPerformanceSummary)
            {
                return status;
            }

            float framesPerSecond = _smoothedDeltaTime > 0f ? 1f / _smoothedDeltaTime : 0f;
            long memoryMb = Profiler.GetTotalAllocatedMemoryLong() / (1024L * 1024L);
            return $"{status}  •  {framesPerSecond:0} FPS  •  {memoryMb} MB";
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

        private void OnPageSelectionChanged()
        {
            _openChoice = null;
            _preparedPage = -1;
            _search = string.Empty;
            _nextValueRefresh = 0f;
            _pageSearch = string.Empty;
            _pendingDestructiveAction = null;
            _viewDirty = true;
        }
    }
}
