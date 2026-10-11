using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Profiling;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Platforms.Unity.Bootstrap;

namespace UnityArchitect.Platforms.Unity.Diagnostics
{
    [DisallowMultipleComponent]
    public sealed class UnityRuntimeDebugHost :
        MonoBehaviour,
        IUnityApplicationConsumer,
        IApplicationShutdownHandler
    {
        private const float ToolbarHeight = 72f;
        private const float WideToolsHeight = 56f;
        private const float PageRowHeight = 56f;
        private const float ControlGap = 8f;
        private const float RowHeight = 56f;
        private const float CompactRowHeight = 96f;
        private const float CompactWidth = 640f;

        internal const float MinimumTouchTarget = 56f;

        private DiagnosticsUiConfig _config;
        private RuntimeDebugPageRegistry _pageRegistry;
        private readonly RuntimeDebugNavigationState _navigation =
            new RuntimeDebugNavigationState();
        private readonly Dictionary<DebugValue, string> _valueCache =
            new Dictionary<DebugValue, string>();
        private readonly Dictionary<DebugTextArea, string> _textCache =
            new Dictionary<DebugTextArea, string>();
        private readonly Dictionary<DebugTextArea, Vector2> _textScroll =
            new Dictionary<DebugTextArea, Vector2>();
        private readonly HashSet<object> _reportedFailures = new HashSet<object>();
        private CancellationTokenSource _shutdownSource;
        private Task _activeOperation = Task.CompletedTask;
        private bool _stopped;

        private Vector2 _pageListScroll;
        private Vector2 _contentScroll;
        private bool _open;
        private bool _initialized;
        private bool _isAllowed;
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
        private int _preparedPage = -1;
        private string _choiceSearch = string.Empty;
        private string _fpsText = "FPS —";
        private string _errorText = string.Empty;
        private bool _operationFailed;
        private float _nextLauncherRefresh;
        private UnityRuntimeLogBuffer _logs;
        private string _logsPageId;
        private Action _showErrors;
        private float _expandedTextExtra;
        private GUIStyle _fpsStyle;
        private GUIStyle _fpsErrorStyle;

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

        public void ConfigureLogShortcut(UnityRuntimeLogBuffer logs, string pageId, Action showErrors)
        {
            _logs = logs ?? throw new ArgumentNullException(nameof(logs));
            _logsPageId = pageId ?? throw new ArgumentNullException(nameof(pageId));
            _showErrors = showErrors ?? throw new ArgumentNullException(nameof(showErrors));
        }

        public void Configure(DiagnosticsUiConfig config, bool isAllowed)
        {
            if (_initialized)
            {
                throw new InvalidOperationException(
                    "Runtime debug host is already initialized.");
            }

            _config = config
                ?? throw new ArgumentNullException(nameof(config));
            _config.Validate();
            _isAllowed = isAllowed;
        }

        public void Initialize(IServiceProvider serviceProvider)
        {
            if (_stopped)
            {
                throw new InvalidOperationException("A stopped debug host cannot be initialized again.");
            }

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

            if (!_isAllowed)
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
            StopAcceptingOperations();
        }

        public async Task ShutdownAsync(CancellationToken cancellationToken)
        {
            // Owner shutdown drains even when the initiating caller has canceled.
            StopAcceptingOperations();
            await _activeOperation;
            _pageRegistry = null;
            _valueCache.Clear();
            _textCache.Clear();
            _textScroll.Clear();
            _reportedFailures.Clear();
            _showErrors = null;
        }

        private void StopAcceptingOperations()
        {
            _stopped = true;
            if (this != null)
            {
                enabled = false;
            }
            _open = false;
            _openChoice = null;
            _pendingDestructiveAction = null;
            _navigation.DismissPicker();
            if (_logs != null)
            {
                _logs.StopCapture();
            }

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
            if (!_isAllowed || !_initialized)
            {
                return;
            }

            if (_open && !_busy && _pageRegistry != null && _pageRegistry.Count > 0 &&
                _preparedPage != _navigation.SelectedPage)
            {
                _preparedPage = _navigation.SelectedPage;
                DebugPage page = _pageRegistry.GetOrCreatePage(_preparedPage);
                RunAsync("Load " + page.DisplayName, page.OpenAsync);
            }
            if (_open &&
                Keyboard.current != null &&
                Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (_openChoice != null)
                {
                    _openChoice = null;
                }
                else if (!_navigation.DismissPicker())
                {
                    CloseHub();
                }

                return;
            }

            if (_config == null)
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
            if (Time.unscaledTime >= _nextLauncherRefresh)
            {
                _fpsText = _smoothedDeltaTime > 0f ? $"{1f / _smoothedDeltaTime:0} FPS" : "FPS —";
                long errors = _logs == null ? 0 : _logs.ErrorCount;
                _errorText = errors == 0 ? string.Empty : errors > 999 ? "999+" : errors.ToString();
                _nextLauncherRefresh = Time.unscaledTime + 0.25f;
            }
        }

        private void OnGUI()
        {
            if (!_isAllowed || !_initialized || !enabled)
            {
                return;
            }

            EnsureStyles();

            float scale = CalculateScale();
            Matrix4x4 previousMatrix = GUI.matrix;
            int previousDepth = GUI.depth;
            bool previousEnabled = GUI.enabled;
            Color previousColor = GUI.color;
            Color previousContentColor = GUI.contentColor;
            Color previousBackgroundColor = GUI.backgroundColor;
            try
            {
                GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
                Rect safeArea = GetScaledSafeArea(scale);
                GUI.depth = -20000;

                if (!_open)
                {
                    // The launcher is independent of the dialog's UiScale.
                    GUI.matrix = Matrix4x4.identity;
                    DrawFpsLauncher();
                    return;
                }

                RefreshValueCacheIfNeeded();
                DrawBackdrop(safeArea);
                if (_openChoice != null)
                {
                    DrawChoicePicker(safeArea);
                }
                else
                {
                    DrawPanel(safeArea);
                }
            }
            catch (ExitGUIException)
            {
                throw;
            }
            catch (Exception exception)
            {
                ReportControlFailure(_openChoice ?? (object)this,
                    _openChoice?.Label ?? "Diagnostics UI", exception);
                _openChoice = null;
            }
            finally
            {
                GUI.matrix = previousMatrix;
                GUI.depth = previousDepth;
                GUI.enabled = previousEnabled;
                GUI.color = previousColor;
                GUI.contentColor = previousContentColor;
                GUI.backgroundColor = previousBackgroundColor;
            }
        }

        internal static Rect GetFpsRect(
            Rect safeArea, RuntimeDebugCorner corner, Vector2 contentSize, Vector2 offset)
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

            GUI.enabled = !_busy;
            DrawPageNavigation(navigationRect);
            GUI.enabled = true;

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
                panelRect.x + 16f,
                toolsRect.yMax + 8f + statusHeight,
                panelRect.width - 32f,
                Mathf.Max(1f, panelRect.yMax - toolsRect.yMax - 24f - statusHeight));

            DrawContent(contentRect);
        }

        private void DrawTools(Rect rect)
        {
            const float buttonGap = 6f;

            const float copyWidth = 80f;
            const float refreshWidth = 100f;
            float searchWidth = Mathf.Max(
                1f,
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
                GUI.Label(rect, "Search…", _placeholderStyle);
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

            try
            {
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
            }
            finally
            {
                GUI.EndScrollView();
            }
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
            Rect viewRect = new Rect(0f, 0f, rect.width - 22f, contentHeight);

            _contentScroll = GUI.BeginScrollView(
                rect,
                _contentScroll,
                viewRect);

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
                        _pendingDestructiveAction = null;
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
                Debug.LogException(exception);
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
                clicked = GUI.Button(
                    rect,
                    text,
                    button.IsDestructive
                        ? _dangerButtonStyle
                        : _buttonStyle);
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

        private void RunAsync(
            string operationName,
            Func<CancellationToken, System.Threading.Tasks.Task> operation)
        {
            if (!_isAllowed || _busy || _shutdownSource == null)
            {
                return;
            }

            _activeOperation = ExecuteAsync(
                operationName,
                operation,
                _shutdownSource.Token);
        }

        private async Task ExecuteAsync(
            string operationName,
            Func<CancellationToken, System.Threading.Tasks.Task> operation,
            CancellationToken cancellationToken)
        {
            _busy = true;
            _operationFailed = false;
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
                _operationFailed = true;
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

        private bool ControlMatches(DebugControl control)
        {
            try
            {
                if (control.VisibleWhen != null && !control.VisibleWhen())
                {
                    return false;
                }
            }
            catch (ExitGUIException)
            {
                throw;
            }
            catch (Exception exception)
            {
                ReportControlFailure(control, control.Label, exception);
                return false;
            }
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
                catch (ExitGUIException)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    ReportControlFailure(control, control.Label, exception);
                    builder.AppendLine($"{control.Label}: <error: {exception.Message}>");
                }
            }

            GUIUtility.systemCopyBuffer = builder.ToString();
            if (!_operationFailed)
            {
                _status = $"Copied {page.DisplayName} snapshot";
            }
        }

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
            _preparedPage = -1;
            _search = string.Empty;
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
            Rect panel = new Rect(safeArea.x + 12f, safeArea.y + 12f,
                safeArea.width - 24f, safeArea.height - 24f);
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

        private static Color SeverityColor(DebugSeverity severity)
        {
            return severity == DebugSeverity.Error ? new Color(1f, 0.4f, 0.38f) :
                severity == DebugSeverity.Warning ? new Color(1f, 0.82f, 0.3f) : Color.white;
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
            catch (ExitGUIException)
            {
                throw;
            }
            catch (Exception exception)
            {
                ReportControlFailure(value, value.Label, exception);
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
                catch (ExitGUIException)
                {
                    throw;
                }
                catch (Exception exception)
                {
                    ReportControlFailure(area, area.Label, exception);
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
