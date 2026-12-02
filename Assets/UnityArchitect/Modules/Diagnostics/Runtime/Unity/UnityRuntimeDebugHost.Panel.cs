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
        private static Rect GetPanelRect(Rect safeArea)
        {
            return new Rect(
                safeArea.x + PanelMargin,
                safeArea.y + PanelMargin,
                safeArea.width - PanelMargin * 2f,
                safeArea.height - PanelMargin * 2f);
        }

        private void DrawBackdrop(Rect safeArea)
        {
            Color previousColor = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, BackdropAlpha);
            GUI.DrawTexture(safeArea, Texture2D.whiteTexture);
            GUI.color = previousColor;
        }

        private void DrawPanel(Rect safeArea)
        {
            Rect panelRect = GetPanelRect(safeArea);

            GUI.Box(panelRect, GUIContent.none, _panelStyle);

            Rect titleRect = new Rect(
                panelRect.x + 18f,
                panelRect.y + 10f,
                panelRect.width - 130f,
                ToolbarHeight - 12f);

            GUI.Label(
                titleRect,
                IsCompactLayout(panelRect.width)
                    ? "Debug Hub"
                    : "Unity Architect Debug Hub",
                _titleStyle);

            Rect closeRect = new Rect(panelRect.xMax - 110f, panelRect.y + 10f, 92f, MinimumTouchTarget);

            if (GUI.Button(closeRect, "CLOSE", _buttonStyle))
            {
                CloseHub();
                return;
            }

            float contentX = panelRect.x + PanelInset;
            float contentWidth = panelRect.width - PanelInset * 2f;
            Rect navigationRect = new Rect(
                contentX,
                panelRect.y + ToolbarHeight,
                contentWidth,
                GetNavigationHeight(contentWidth));

            GUI.enabled = !_busy;
            DrawPageNavigation(navigationRect);
            GUI.enabled = true;

            if (_navigation.IsPickerOpen)
            {
                Rect pickerRect = new Rect(
                    contentX,
                    navigationRect.yMax + ControlGap,
                    contentWidth,
                    panelRect.yMax - navigationRect.yMax - ContentBottomReserve);

                DrawPagePicker(pickerRect);
                return;
            }

            Rect toolsRect = new Rect(contentX, navigationRect.yMax + 4f, contentWidth, GetToolsHeight(contentWidth));

            DrawTools(toolsRect);

            string statusSummary = GetStatusSummary();
            float statusHeight = _busy || _operationFailed
                ? Mathf.Min(112f, Mathf.Max(56f,
                    _labelStyle.CalcHeight(new GUIContent(statusSummary), toolsRect.width)) + 8f)
                : 0f;
            if (statusHeight > 0f)
            {
                Color previous = GUI.contentColor;
                GUI.contentColor = _operationFailed ? SeverityColor(DebugSeverity.Error) : Color.white;
                GUI.Label(new Rect(toolsRect.x, toolsRect.yMax + 4f, toolsRect.width, statusHeight),
                    statusSummary, _labelStyle);
                GUI.contentColor = previous;
            }

            Rect contentRect = new Rect(
                contentX,
                toolsRect.yMax + 8f + statusHeight,
                contentWidth,
                Mathf.Max(1f, panelRect.yMax - toolsRect.yMax - ContentBottomReserve - statusHeight));

            DrawContent(contentRect);
        }

        private void DrawTools(Rect rect)
        {
            const float buttonGap = 6f;

            const float copyWidth = 80f;
            const float refreshWidth = 100f;
            float searchWidth = Mathf.Max(1f, rect.width - copyWidth - refreshWidth - buttonGap * 2f);

            Rect searchRect = new Rect(rect.x, rect.y, searchWidth, rect.height);

            DrawSearchField(searchRect);

            Rect copyRect = new Rect(searchRect.xMax + buttonGap, rect.y, copyWidth, rect.height);
            Rect refreshRect = new Rect(copyRect.xMax + buttonGap, rect.y, refreshWidth, rect.height);

            DrawToolButtons(copyRect, refreshRect);
        }

        private void DrawSearchField(Rect rect)
        {
            GUI.SetNextControlName("UnityArchitectDebugSearch");
            string nextSearch = GUI.TextField(rect, _search, _textFieldStyle);

            if (string.IsNullOrEmpty(nextSearch))
            {
                GUI.Label(rect, "Search…", _placeholderStyle);
            }

            if (!string.Equals(_search, nextSearch, StringComparison.Ordinal))
            {
                _search = nextSearch;
                _contentScroll = Vector2.zero;
            }
        }

        private void DrawToolButtons(Rect copyRect, Rect refreshRect)
        {
            if (GUI.Button(copyRect, "Copy", _buttonStyle))
            {
                CopySelectedPageSnapshot();
            }

            if (GUI.Button(refreshRect, "Reload", _buttonStyle) && !_busy)
            {
                _preparedPage = -1;
                _reportedFailures.Clear();
                _operationFailed = false;
                _valueCache.Clear();
                _textCache.Clear();
                _nextValueRefresh = 0f;
                _status = "Values refreshed";
            }
        }

        private void DrawPageNavigation(Rect rect)
        {
            int pageCount = _pageRegistry.Count;
            if (pageCount == 0)
            {
                GUI.Label(rect, "No debug providers registered.", _labelStyle);
                return;
            }

            _navigation.ClampToPageCount(pageCount);

            Rect groupRect = new Rect(rect.x, rect.y, rect.width, GetGroupNavigationHeight(rect.width));
            DrawGroupNavigation(groupRect);

            Rect pageRect = new Rect(rect.x, groupRect.yMax + ControlGap, rect.width, MinimumTouchTarget);
            DrawGroupPageNavigation(pageRect);
        }

        private void DrawGroupNavigation(Rect rect)
        {
            DebugPageGroup selectedGroup = _pageRegistry.GetGroup(_navigation.SelectedPage);
            int groupCount = _pageRegistry.GroupCount;
            int columnCount = GetGroupColumnCount(rect.width);
            float buttonWidth =
                (rect.width - ControlGap * (columnCount - 1)) /
                columnCount;

            for (int groupIndex = 0;
                 groupIndex < groupCount;
                 groupIndex++)
            {
                DebugPageGroup group = _pageRegistry.GetGroupAt(groupIndex);
                int groupPageCount = _pageRegistry.GetPageCount(group);
                int columnIndex = groupIndex % columnCount;
                int rowIndex = groupIndex / columnCount;
                Rect buttonRect = new Rect(
                    rect.x + columnIndex * (buttonWidth + ControlGap),
                    rect.y + rowIndex *
                    (MinimumTouchTarget + ControlGap),
                    buttonWidth,
                    MinimumTouchTarget);

                GUI.enabled = !_busy && groupPageCount > 0;

                bool selected = selectedGroup == group;
                bool clicked = GUI.Button(
                    buttonRect,
                    GetGroupDisplayName(group),
                    selected
                        ? _selectedNavigationStyle
                        : _navigationStyle);

                GUI.enabled = true;

                if (!clicked || selected)
                {
                    continue;
                }

                int firstPageIndex = _pageRegistry.GetPageIndex(group, 0);
                _navigation.SelectPage(firstPageIndex, _pageRegistry.Count);
                OnPageSelectionChanged();
            }
        }

        private void DrawGroupPageNavigation(Rect rect)
        {
            int totalPageCount = _pageRegistry.Count;
            DebugPageGroup group = _pageRegistry.GetGroup(_navigation.SelectedPage);
            int pageCount = _pageRegistry.GetPageCount(group);
            int firstPageIndex = _pageRegistry.GetPageIndex(group, 0);

            Rect previousRect = new Rect(rect.x, rect.y, MinimumTouchTarget, MinimumTouchTarget);
            Rect nextRect = new Rect(rect.xMax - MinimumTouchTarget, rect.y, MinimumTouchTarget, MinimumTouchTarget);
            Rect pickerRect = new Rect(
                previousRect.xMax + ControlGap,
                rect.y,
                rect.width - MinimumTouchTarget * 2f - ControlGap * 2f,
                MinimumTouchTarget);

            GUI.enabled = !_busy && pageCount > 1;

            if (GUI.Button(previousRect, "<", _navigationStyle) &&
                _navigation.MoveSelection(
                    -1,
                    firstPageIndex,
                    pageCount,
                    totalPageCount))
            {
                OnPageSelectionChanged();
            }

            if (GUI.Button(nextRect, ">", _navigationStyle) &&
                _navigation.MoveSelection(
                    1,
                    firstPageIndex,
                    pageCount,
                    totalPageCount))
            {
                OnPageSelectionChanged();
            }

            GUI.enabled = !_busy;

            if (GUI.Button(
                    pickerRect,
                    _pageRegistry.GetDisplayName(_navigation.SelectedPage),
                    _navigation.IsPickerOpen
                        ? _selectedNavigationStyle
                        : _navigationStyle))
            {
                bool isOpen = _navigation.TogglePicker(totalPageCount);
                if (isOpen)
                {
                    _pageListScroll = Vector2.zero;
                    _pendingDestructiveAction = null;
                    GUI.FocusControl(null);
                }
            }
            GUI.enabled = true;
        }

        private void DrawPagePicker(Rect rect)
        {
            DebugPageGroup group = _pageRegistry.GetGroup(_navigation.SelectedPage);
            int pageCount = _pageRegistry.GetPageCount(group);

            Rect searchRect = new Rect(rect.x, rect.y, rect.width, MinimumTouchTarget);
            DrawPageSearchField(searchRect);

            Rect listRect = new Rect(
                rect.x,
                searchRect.yMax + ControlGap,
                rect.width,
                rect.height - MinimumTouchTarget - ControlGap);
            int visiblePageCount = GetVisiblePageCount(group, pageCount);
            float contentHeight = GetPageListContentHeight(visiblePageCount);
            Rect viewRect = new Rect(
                0f,
                0f,
                listRect.width - ScrollbarWidth,
                Mathf.Max(listRect.height, contentHeight));

            _pageListScroll = GUI.BeginScrollView(listRect, _pageListScroll, viewRect);

            try
            {
                int visiblePageIndex = 0;

                for (int pageIndexInGroup = 0;
                     pageIndexInGroup < pageCount;
                     pageIndexInGroup++)
                {
                    int index = _pageRegistry.GetPageIndex(group, pageIndexInGroup);

                    if (!PageMatches(index))
                    {
                        continue;
                    }

                    Rect itemRect = new Rect(
                        0f,
                        visiblePageIndex * (PageRowHeight + ControlGap),
                        viewRect.width,
                        PageRowHeight);
                    visiblePageIndex++;

                    if (!GUI.Button(
                            itemRect,
                            _pageRegistry.GetDisplayName(index),
                            index == _navigation.SelectedPage
                                ? _selectedNavigationStyle
                                : _navigationStyle))
                    {
                        continue;
                    }

                    _navigation.SelectPage(index, _pageRegistry.Count);
                    OnPageSelectionChanged();
                }

                if (visiblePageCount == 0)
                {
                    GUI.Label(
                        new Rect(0f, 0f, viewRect.width, PageRowHeight),
                        "No pages match the current search.",
                        _labelStyle);
                }
            }
            finally
            {
                GUI.EndScrollView();
            }
        }

        private void DrawPageSearchField(Rect rect)
        {
            GUI.SetNextControlName("UnityArchitectDebugPageSearch");
            string nextSearch = GUI.TextField(rect, _pageSearch, _textFieldStyle);

            if (string.IsNullOrEmpty(nextSearch))
            {
                GUI.Label(rect, "Search pages…", _placeholderStyle);
            }

            if (!string.Equals(_pageSearch, nextSearch, StringComparison.Ordinal))
            {
                _pageSearch = nextSearch;
                _pageListScroll = Vector2.zero;
            }
        }

        private int GetVisiblePageCount(DebugPageGroup group, int pageCount)
        {
            int visiblePageCount = 0;

            for (int pageIndexInGroup = 0;
                 pageIndexInGroup < pageCount;
                 pageIndexInGroup++)
            {
                int pageIndex = _pageRegistry.GetPageIndex(group, pageIndexInGroup);

                if (PageMatches(pageIndex))
                {
                    visiblePageCount++;
                }
            }

            return visiblePageCount;
        }

        private bool PageMatches(int pageIndex)
        {
            string query = _pageSearch?.Trim();
            if (string.IsNullOrEmpty(query))
            {
                return true;
            }

            return _pageRegistry.GetDisplayName(pageIndex).IndexOf(
                       query,
                       StringComparison.OrdinalIgnoreCase) >= 0 ||
                   _pageRegistry.GetId(pageIndex).IndexOf(
                       query,
                       StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static string GetGroupDisplayName(DebugPageGroup group)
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

        private void OnPageSelectionChanged()
        {
            _openChoice = null;
            _preparedPage = -1;
            _search = string.Empty;
            _textScroll.Clear();
            _nextValueRefresh = 0f;
            _contentScroll = Vector2.zero;
            _pageSearch = string.Empty;
            _pendingDestructiveAction = null;
            GUI.FocusControl(null);
        }

        private string GetStatusSummary()
        {
            const int maximumSummaryLength = 160;
            string summary = _status.Replace('\r', ' ').Replace('\n', ' ');
            if (summary.Length > maximumSummaryLength)
            {
                summary = summary.Substring(0, maximumSummaryLength) + "…";
            }
            return _operationFailed ? summary + " See Logs for details." : summary;
        }

        private string BuildFooterStatus()
        {
            string status = _busy ? "Working…" : _status;
            if (!_config.ShowPerformanceSummary)
            {
                return status;
            }

            float framesPerSecond = _smoothedDeltaTime > 0f
                ? 1f / _smoothedDeltaTime
                : 0f;
            long memoryMb = Profiler.GetTotalAllocatedMemoryLong() /
                            (1024L * 1024L);

            return $"{status}  •  {framesPerSecond:0} FPS  •  {memoryMb} MB";
        }
    }
}
