using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Profiling;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Platforms.Unity.Bootstrap;

namespace UnityArchitect.Platforms.Unity.Diagnostics
{
    [DisallowMultipleComponent]
    public sealed class UnityRuntimeDebugHost :
        MonoBehaviour,
        IUnityApplicationConsumer
    {
        private const float ReferenceDpi = 160f;
        private const float ToolbarHeight = 72f;
        private const float WideToolsHeight = 56f;
        private const float CompactToolsHeight = 120f;
        private const float PageRowHeight = 56f;
        private const float ControlGap = 8f;
        private const float RowHeight = 56f;
        private const float CompactRowHeight = 96f;
        private const float CompactWidth = 640f;

        internal const float MinimumTouchTarget = 56f;

        private RuntimeDebugConfig _config;
        private RuntimeDebugPageRegistry _pageRegistry;
        private readonly RuntimeDebugNavigationState _navigation =
            new RuntimeDebugNavigationState();
        private readonly Dictionary<DebugValue, string> _valueCache =
            new Dictionary<DebugValue, string>();
        private readonly Dictionary<DebugTextArea, string> _textCache =
            new Dictionary<DebugTextArea, string>();
        private readonly Dictionary<DebugTextArea, Vector2> _textScroll =
            new Dictionary<DebugTextArea, Vector2>();
        private CancellationTokenSource _shutdownSource;

        private Vector2 _pageListScroll;
        private Vector2 _contentScroll;
        private bool _open;
        private bool _initialized;
        private bool _busy;
        private string _status = "Ready";
        private string _search = string.Empty;
        private string _pageSearch = string.Empty;
        private DebugChoice _openChoice;
        private Vector2 _choiceScroll;
        private DebugButton _pendingDestructiveAction;
        private float _pendingDestructiveUntil;
        private float _nextValueRefresh;
        private float _smoothedDeltaTime;

        private GUIStyle _panelStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _valueStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _dangerButtonStyle;
        private GUIStyle _navigationStyle;
        private GUIStyle _selectedNavigationStyle;
        private GUIStyle _textFieldStyle;
        private GUIStyle _textAreaStyle;
        private GUIStyle _placeholderStyle;

        public void Configure(RuntimeDebugConfig config)
        {
            if (_initialized)
            {
                throw new InvalidOperationException(
                    "Runtime debug host is already initialized.");
            }

            _config = config
                ?? throw new ArgumentNullException(nameof(config));
            _config.Validate();
        }

        public void Initialize(IServiceProvider serviceProvider)
        {
            if (_initialized)
            {
                return;
            }

            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            if (_config == null)
            {
                throw new InvalidOperationException(
                    "Runtime debug host must be configured before initialization.");
            }

            if (!_config.ShouldEnable())
            {
                enabled = false;
                _initialized = true;
                return;
            }

            IReadOnlyList<IDebugPageProvider> providers =
                serviceProvider.GetServices<IDebugPageProvider>();

            _pageRegistry = new RuntimeDebugPageRegistry(
                providers,
                Debug.LogException);
            _navigation.ClampToPageCount(_pageRegistry.Count);

            _shutdownSource = new CancellationTokenSource();
            _open = _config.StartOpen;
            enabled = true;
            _initialized = true;
        }

        private void Awake()
        {
            enabled = false;
        }

        private void OnDestroy()
        {
            CancellationTokenSource shutdownSource =
                _shutdownSource;

            _shutdownSource = null;

            if (shutdownSource == null)
            {
                return;
            }

            try
            {
                shutdownSource.Cancel();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
            finally
            {
                shutdownSource.Dispose();
            }
        }

        private void Update()
        {
            if (_open &&
                Keyboard.current != null &&
                Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (!_navigation.DismissPicker())
                {
                    CloseHub();
                }

                return;
            }

            if (!_open ||
                _config == null ||
                !_config.ShowPerformanceSummary)
            {
                return;
            }

            float deltaTime = Time.unscaledDeltaTime;
            if (deltaTime > 0f)
            {
                _smoothedDeltaTime = _smoothedDeltaTime <= 0f
                    ? deltaTime
                    : Mathf.Lerp(_smoothedDeltaTime, deltaTime, 0.08f);
            }
        }

        private void OnGUI()
        {
            if (!_initialized || !enabled)
            {
                return;
            }

            EnsureStyles();

            float scale = CalculateScale();
            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));

            Rect safeArea = GetScaledSafeArea(scale);

            if (!_open)
            {
                Rect buttonRect = new Rect(
                    safeArea.xMax - 120f,
                    safeArea.y + 12f,
                    108f,
                    58f);

                if (GUI.Button(buttonRect, "DEBUG", _buttonStyle))
                {
                    _open = true;
                    _navigation.DismissPicker();
                    _nextValueRefresh = 0f;
                    _smoothedDeltaTime = 0f;
                }

                GUI.matrix = previousMatrix;
                return;
            }

            RefreshValueCacheIfNeeded();

            GUI.depth = -20000;
            DrawBackdrop(safeArea);
            DrawPanel(safeArea);

            GUI.matrix = previousMatrix;
        }

        private void DrawBackdrop(Rect safeArea)
        {
            Color previousColor = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.72f);
            GUI.DrawTexture(safeArea, Texture2D.whiteTexture);
            GUI.color = previousColor;
        }

        private void DrawPanel(Rect safeArea)
        {
            Rect panelRect = new Rect(
                safeArea.x + 12f,
                safeArea.y + 12f,
                safeArea.width - 24f,
                safeArea.height - 24f);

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

            Rect closeRect = new Rect(
                panelRect.xMax - 110f,
                panelRect.y + 10f,
                92f,
                MinimumTouchTarget);

            if (GUI.Button(closeRect, "CLOSE", _buttonStyle))
            {
                CloseHub();
                return;
            }

            Rect navigationRect = new Rect(
                panelRect.x + 16f,
                panelRect.y + ToolbarHeight,
                panelRect.width - 32f,
                GetNavigationHeight(panelRect.width - 32f));

            DrawPageNavigation(navigationRect);

            if (_navigation.IsPickerOpen)
            {
                Rect pickerRect = new Rect(
                    panelRect.x + 16f,
                    navigationRect.yMax + 8f,
                    panelRect.width - 32f,
                    panelRect.yMax - navigationRect.yMax - 24f);

                DrawPagePicker(pickerRect);
                return;
            }

            float toolsHeight = GetToolsHeight(panelRect.width - 32f);

            Rect toolsRect = new Rect(
                panelRect.x + 16f,
                navigationRect.yMax + 4f,
                panelRect.width - 32f,
                toolsHeight);

            DrawTools(toolsRect);

            Rect contentRect = new Rect(
                panelRect.x + 16f,
                toolsRect.yMax + 8f,
                panelRect.width - 32f,
                panelRect.yMax - toolsRect.yMax - 24f);

            DrawContent(contentRect);
        }

        private void DrawTools(Rect rect)
        {
            const float buttonGap = 6f;

            if (IsCompactLayout(rect.width))
            {
                Rect compactSearchRect = new Rect(
                    rect.x,
                    rect.y,
                    rect.width,
                    MinimumTouchTarget);
                DrawSearchField(compactSearchRect);

                float buttonWidth = (rect.width - buttonGap) * 0.5f;
                float buttonsY = compactSearchRect.yMax + ControlGap;
                Rect compactCopyRect = new Rect(
                    rect.x,
                    buttonsY,
                    buttonWidth,
                    MinimumTouchTarget);
                Rect compactRefreshRect = new Rect(
                    compactCopyRect.xMax + buttonGap,
                    buttonsY,
                    buttonWidth,
                    MinimumTouchTarget);

                DrawToolButtons(
                    compactCopyRect,
                    compactRefreshRect);
                return;
            }

            const float copyWidth = 92f;
            const float refreshWidth = 104f;
            float searchWidth = Mathf.Max(
                120f,
                rect.width - copyWidth - refreshWidth - buttonGap * 2f);

            Rect searchRect = new Rect(
                rect.x,
                rect.y,
                searchWidth,
                rect.height);

            DrawSearchField(searchRect);

            Rect copyRect = new Rect(
                searchRect.xMax + buttonGap,
                rect.y,
                copyWidth,
                rect.height);
            Rect refreshRect = new Rect(
                copyRect.xMax + buttonGap,
                rect.y,
                refreshWidth,
                rect.height);

            DrawToolButtons(copyRect, refreshRect);
        }

        private void DrawSearchField(Rect rect)
        {
            GUI.SetNextControlName("UnityArchitectDebugSearch");
            string nextSearch = GUI.TextField(
                rect,
                _search,
                _textFieldStyle);

            if (string.IsNullOrEmpty(nextSearch))
            {
                GUI.Label(rect, "Search this page…", _placeholderStyle);
            }

            if (!string.Equals(_search, nextSearch, StringComparison.Ordinal))
            {
                _search = nextSearch;
                _contentScroll = Vector2.zero;
            }
        }

        private void DrawToolButtons(
            Rect copyRect,
            Rect refreshRect)
        {
            if (GUI.Button(copyRect, "COPY", _buttonStyle))
            {
                CopySelectedPageSnapshot();
            }

            if (GUI.Button(refreshRect, "REFRESH", _buttonStyle))
            {
                _valueCache.Clear();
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

            Rect groupRect = new Rect(
                rect.x,
                rect.y,
                rect.width,
                GetGroupNavigationHeight(rect.width));
            DrawGroupNavigation(groupRect);

            Rect pageRect = new Rect(
                rect.x,
                groupRect.yMax + ControlGap,
                rect.width,
                MinimumTouchTarget);
            DrawGroupPageNavigation(pageRect);
        }

        private void DrawGroupNavigation(Rect rect)
        {
            DebugPageGroup selectedGroup = _pageRegistry.GetGroup(
                _navigation.SelectedPage);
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

                GUI.enabled = groupPageCount > 0;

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
            DebugPageGroup group = _pageRegistry.GetGroup(
                _navigation.SelectedPage);
            int pageCount = _pageRegistry.GetPageCount(group);
            int firstPageIndex = _pageRegistry.GetPageIndex(group, 0);

            Rect previousRect = new Rect(
                rect.x,
                rect.y,
                MinimumTouchTarget,
                MinimumTouchTarget);
            Rect nextRect = new Rect(
                rect.xMax - MinimumTouchTarget,
                rect.y,
                MinimumTouchTarget,
                MinimumTouchTarget);
            Rect pickerRect = new Rect(
                previousRect.xMax + ControlGap,
                rect.y,
                rect.width - MinimumTouchTarget * 2f - ControlGap * 2f,
                MinimumTouchTarget);

            GUI.enabled = pageCount > 1;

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

            GUI.enabled = true;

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
        }

        private void DrawPagePicker(Rect rect)
        {
            DebugPageGroup group = _pageRegistry.GetGroup(
                _navigation.SelectedPage);
            int pageCount = _pageRegistry.GetPageCount(group);

            Rect searchRect = new Rect(
                rect.x,
                rect.y,
                rect.width,
                MinimumTouchTarget);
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
                listRect.width - 22f,
                Mathf.Max(listRect.height, contentHeight));

            _pageListScroll = GUI.BeginScrollView(
                listRect,
                _pageListScroll,
                viewRect);

            int visiblePageIndex = 0;

            for (int pageIndexInGroup = 0;
                 pageIndexInGroup < pageCount;
                 pageIndexInGroup++)
            {
                int index = _pageRegistry.GetPageIndex(
                    group,
                    pageIndexInGroup);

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

            GUI.EndScrollView();
        }

        private void DrawPageSearchField(Rect rect)
        {
            GUI.SetNextControlName("UnityArchitectDebugPageSearch");
            string nextSearch = GUI.TextField(
                rect,
                _pageSearch,
                _textFieldStyle);

            if (string.IsNullOrEmpty(nextSearch))
            {
                GUI.Label(rect, "Search pages…", _placeholderStyle);
            }

            if (!string.Equals(
                    _pageSearch,
                    nextSearch,
                    StringComparison.Ordinal))
            {
                _pageSearch = nextSearch;
                _pageListScroll = Vector2.zero;
            }
        }

        private void DrawContent(Rect rect)
        {
            if (_pageRegistry.Count == 0)
            {
                GUI.Label(rect, "No debug providers registered.", _labelStyle);
                return;
            }

            DebugPage page = _pageRegistry.GetOrCreatePage(
                _navigation.SelectedPage);

            float contentWidth = Mathf.Max(1f, rect.width - 22f);
            float contentHeight = CalculateContentHeight(page, contentWidth);
            Rect viewRect = new Rect(0f, 0f, rect.width - 22f, contentHeight);

            _contentScroll = GUI.BeginScrollView(
                rect,
                _contentScroll,
                viewRect);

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
                DrawControl(
                    control,
                    new Rect(0f, y, viewRect.width, controlHeight));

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

            GUI.Label(
                new Rect(0f, y + 8f, viewRect.width, 40f),
                BuildFooterStatus(),
                _valueStyle);

            GUI.EndScrollView();
        }

        private void DrawControl(DebugControl control, Rect rect)
        {
            try
            {
                if (control is DebugHeader header)
                {
                    GUI.Label(rect, header.Label, _headerStyle);
                    return;
                }

                if (control is DebugActionRow actions)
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
                    return;
                }

                if (control is DebugChoice choice)
                {
                    DrawChoice(choice, rect);
                    return;
                }

                if (control is DebugTextArea area)
                {
                    GUI.Label(new Rect(rect.x, rect.y, rect.width, 30f), area.Label, _labelStyle);
                    string text = GetCachedText(area);
                    Rect viewport = new Rect(rect.x, rect.y + 32f, rect.width, rect.height - 32f);
                    float width = Mathf.Max(1f, rect.width - 24f);
                    float height = Mathf.Max(viewport.height, _textAreaStyle.CalcHeight(new GUIContent(text), width));
                    _textScroll.TryGetValue(area, out Vector2 scroll);
                    _textScroll[area] = GUI.BeginScrollView(viewport, scroll, new Rect(0f, 0f, width, height));
                    GUI.TextArea(new Rect(0f, 0f, width, height), text, _textAreaStyle);
                    GUI.EndScrollView();
                    return;
                }

                bool compact = rect.width < CompactWidth;
                float labelWidth = Mathf.Min(300f, rect.width * 0.42f);
                Rect labelRect = compact
                    ? new Rect(rect.x, rect.y, rect.width, 34f)
                    : new Rect(rect.x, rect.y, labelWidth, rect.height);
                Rect fieldRect = compact
                    ? new Rect(rect.x, rect.y + 38f, rect.width, rect.height - 38f)
                    : new Rect(
                        rect.x + labelWidth + 12f,
                        rect.y,
                        rect.width - labelWidth - 12f,
                        rect.height);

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
                    bool current = toggle.GetValue();
                    bool next = GUI.Toggle(fieldRect, current, current ? "ON" : "OFF", _buttonStyle);
                    GUI.Label(labelRect, toggle.Label, _labelStyle);

                    if (next != current && !_busy)
                    {
                        RunAsync(
                            $"Set {toggle.Label}",
                            token => toggle.SetValueAsync(next, token));
                    }
                }
                else if (control is DebugSlider slider)
                {
                    float current = slider.GetValue();
                    GUI.Label(labelRect, $"{slider.Label}: {current:0.00}", _labelStyle);
                    float next = GUI.HorizontalSlider(
                        fieldRect,
                        current,
                        slider.Minimum,
                        slider.Maximum);

                    if (!Mathf.Approximately(current, next))
                    {
                        slider.SetValue(next);
                    }
                }
                else if (control is DebugTextField textField)
                {
                    GUI.Label(labelRect, textField.Label, _labelStyle);
                    string current = textField.GetValue();
                    GUI.enabled = !_busy;
                    string next = GUI.TextField(fieldRect, current, _textFieldStyle);
                    GUI.enabled = true;

                    if (!string.Equals(current, next, StringComparison.Ordinal))
                    {
                        _pendingDestructiveAction = null;
                        textField.SetValue(next);
                    }
                }
            }
            catch (Exception exception)
            {
                _status = $"{control.Label}: {exception.Message}";
            }
        }

        private void DrawButton(DebugButton button, Rect rect)
        {
            bool awaitingConfirmation =
                ReferenceEquals(_pendingDestructiveAction, button) &&
                Time.unscaledTime <= _pendingDestructiveUntil;

            string text = awaitingConfirmation
                ? $"CONFIRM: {button.Label}"
                : button.Label;

            GUI.enabled = !_busy;

            bool clicked = GUI.Button(
                rect,
                text,
                button.IsDestructive
                    ? _dangerButtonStyle
                    : _buttonStyle);

            GUI.enabled = true;

            if (!clicked)
            {
                return;
            }

            if (button.IsDestructive && !awaitingConfirmation)
            {
                _pendingDestructiveAction = button;
                _pendingDestructiveUntil = Time.unscaledTime + 3f;
                _status = "Tap again within 3 seconds to confirm.";
                return;
            }

            _pendingDestructiveAction = null;
            RunAsync(button.Label, button.ExecuteAsync);
        }

        private void RunAsync(
            string operationName,
            Func<CancellationToken, System.Threading.Tasks.Task> operation)
        {
            if (_busy || _shutdownSource == null)
            {
                return;
            }

            _ = ExecuteAsync(
                operationName,
                operation,
                _shutdownSource.Token);
        }

        private async UniTaskVoid ExecuteAsync(
            string operationName,
            Func<CancellationToken, System.Threading.Tasks.Task> operation,
            CancellationToken cancellationToken)
        {
            _busy = true;
            _status = $"{operationName}…";

            try
            {
                await operation(cancellationToken).AsUniTask();
                _status = $"{operationName}: completed";
            }
            catch (OperationCanceledException)
            {
                _status = $"{operationName}: canceled";
            }
            catch (Exception exception)
            {
                _status = $"{operationName}: {exception.Message}";
                Debug.LogException(exception);
            }
            finally
            {
                _busy = false;
                _nextValueRefresh = 0f;
            }
        }

        private float CalculateContentHeight(
            DebugPage page,
            float width)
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

        private float GetControlHeight(
            DebugControl control,
            float width)
        {
            bool compact = width < CompactWidth;
            if (control is DebugTextArea)
            {
                return 240f;
            }

            if (control is DebugChoice choice)
            {
                return ReferenceEquals(choice, _openChoice) ? 320f : 88f;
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

        private bool ControlMatches(DebugControl control)
        {
            string query = _search?.Trim();
            if (string.IsNullOrEmpty(query))
            {
                return true;
            }

            if (control.Label.IndexOf(
                    query,
                    StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return true;
            }

            return control is DebugValue value &&
                   GetCachedValue(value).IndexOf(
                       query,
                       StringComparison.OrdinalIgnoreCase) >= 0;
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

        private void CopySelectedPageSnapshot()
        {
            if (_pageRegistry.Count == 0)
            {
                _status = "No debug page to copy";
                return;
            }

            DebugPage page = _pageRegistry.GetOrCreatePage(
                _navigation.SelectedPage);
            StringBuilder builder = new StringBuilder(1024);
            builder.AppendLine($"[{page.DisplayName}]");

            for (int index = 0; index < page.Controls.Count; index++)
            {
                DebugControl control = page.Controls[index];

                try
                {
                    if (control is DebugHeader header)
                    {
                        builder.AppendLine();
                        builder.AppendLine(header.Label);
                    }
                    else if (control is DebugValue value)
                    {
                        builder.AppendLine($"{value.Label}: {GetCachedValue(value)}");
                    }
                    else if (control is DebugToggle toggle)
                    {
                        builder.AppendLine($"{toggle.Label}: {toggle.GetValue()}");
                    }
                    else if (control is DebugSlider slider)
                    {
                        builder.AppendLine($"{slider.Label}: {slider.GetValue():0.###}");
                    }
                    else if (control is DebugTextField textField)
                    {
                        builder.AppendLine($"{textField.Label}: {textField.GetValue()}");
                    }
                }
                catch (Exception exception)
                {
                    builder.AppendLine($"{control.Label}: <error: {exception.Message}>");
                }
            }

            GUIUtility.systemCopyBuffer = builder.ToString();
            _status = $"Copied {page.DisplayName} snapshot";
        }

        private float CalculateScale()
        {
            float dpiScale = Screen.dpi > 0f
                ? Screen.dpi / ReferenceDpi
                : Mathf.Min(Screen.width, Screen.height) / 720f;

            return Mathf.Clamp(
                dpiScale * _config.UiScale,
                0.85f,
                2.25f);
        }

        internal static float GetToolsHeight(float width)
        {
            return IsCompactLayout(width)
                ? CompactToolsHeight
                : WideToolsHeight;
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

        private int GetVisiblePageCount(
            DebugPageGroup group,
            int pageCount)
        {
            int visiblePageCount = 0;

            for (int pageIndexInGroup = 0;
                 pageIndexInGroup < pageCount;
                 pageIndexInGroup++)
            {
                int pageIndex = _pageRegistry.GetPageIndex(
                    group,
                    pageIndexInGroup);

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
                    throw new ArgumentOutOfRangeException(
                        nameof(group),
                        group,
                        "Debug page group is not supported.");
            }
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

        private void OnPageSelectionChanged()
        {
            _openChoice = null;
            _textScroll.Clear();
            _nextValueRefresh = 0f;
            _contentScroll = Vector2.zero;
            _pageSearch = string.Empty;
            _pendingDestructiveAction = null;
            GUI.FocusControl(null);
        }

        private void DrawChoice(DebugChoice choice, Rect rect)
        {
            IReadOnlyList<string> options = choice.Options();
            int selected = choice.Selected();
            GUI.Label(new Rect(rect.x, rect.y, rect.width, 28f), choice.Label, _labelStyle);
            string label = selected >= 0 && selected < options.Count ? options[selected] : "Select…";
            if (GUI.Button(new Rect(rect.x, rect.y + 30f, rect.width, 56f), label, _navigationStyle))
            {
                _openChoice = ReferenceEquals(_openChoice, choice) ? null : choice;
                _choiceScroll = Vector2.zero;
                GUI.FocusControl(null);
            }

            if (!ReferenceEquals(_openChoice, choice))
            {
                return;
            }

            Rect list = new Rect(rect.x, rect.y + 94f, rect.width, rect.height - 94f);
            _choiceScroll = GUI.BeginScrollView(list, _choiceScroll,
                new Rect(0f, 0f, list.width - 24f, options.Count * 60f));
            for (int index = 0; index < options.Count; index++)
            {
                if (GUI.Button(new Rect(0f, index * 60f, list.width - 24f, 56f),
                    options[index], _navigationStyle) && !_busy)
                {
                    choice.Select(index);
                    _pendingDestructiveAction = null;
                    _openChoice = null;
                    _valueCache.Clear();
                    _textCache.Clear();
                    _textScroll.Clear();
                    GUI.FocusControl(null);
                }
            }
            GUI.EndScrollView();
        }

        private void CloseHub()
        {
            _navigation.DismissPicker();
            _open = false;
            GUI.FocusControl(null);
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

        private static string SafeValue(string value)
        {
            return string.IsNullOrEmpty(value) ? "—" : value;
        }

        private void RefreshValueCacheIfNeeded()
        {
            if (Time.unscaledTime < _nextValueRefresh)
            {
                return;
            }

            _valueCache.Clear();
            _textCache.Clear();
            _nextValueRefresh =
                Time.unscaledTime + _config.RefreshInterval;
        }

        private string GetCachedValue(DebugValue value)
        {
            if (_valueCache.TryGetValue(value, out string cached))
            {
                return cached;
            }

            string current;

            try
            {
                current = SafeValue(value.GetValue());
            }
            catch (Exception exception)
            {
                current =
                    $"ERROR · {exception.GetType().Name}: {exception.Message}";
            }

            _valueCache.Add(value, current);
            return current;
        }

        private string GetCachedText(DebugTextArea area)
        {
            if (!_textCache.TryGetValue(area, out string text))
            {
                try
                {
                    text = area.Read() ?? string.Empty;
                }
                catch (Exception exception)
                {
                    text = "ERROR: " + exception.Message;
                }
                _textCache.Add(area, text);
            }
            return text;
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
                fontSize = 24,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };

            _headerStyle = new GUIStyle(_titleStyle)
            {
                fontSize = 20,
                alignment = TextAnchor.LowerLeft
            };

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 17,
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true
            };

            _valueStyle = new GUIStyle(_labelStyle)
            {
                alignment = TextAnchor.MiddleRight
            };

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 17,
                wordWrap = true,
                fontStyle = FontStyle.Bold
            };

            _dangerButtonStyle = new GUIStyle(_buttonStyle);
            _dangerButtonStyle.normal.textColor = new Color(1f, 0.45f, 0.4f);
            _dangerButtonStyle.hover.textColor = Color.white;

            _navigationStyle = new GUIStyle(_buttonStyle)
            {
                fontSize = 15,
                wordWrap = true
            };

            _selectedNavigationStyle = new GUIStyle(_navigationStyle);
            _selectedNavigationStyle.normal.textColor =
                new Color(0.3f, 0.85f, 1f);

            _textFieldStyle = new GUIStyle(GUI.skin.textField)
            {
                fontSize = 17,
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
