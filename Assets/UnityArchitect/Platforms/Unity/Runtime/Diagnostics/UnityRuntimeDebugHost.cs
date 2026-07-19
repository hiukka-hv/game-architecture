using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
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
        private const float ToolbarHeight = 64f;
        private const float RowHeight = 56f;

        private RuntimeDebugConfig _config;
        private DebugPage[] _pages = Array.Empty<DebugPage>();
        private readonly Dictionary<DebugValue, string> _valueCache =
            new Dictionary<DebugValue, string>();
        private CancellationTokenSource _shutdownSource;

        private Vector2 _tabScroll;
        private Vector2 _contentScroll;
        private int _selectedPage;
        private bool _open;
        private bool _initialized;
        private bool _busy;
        private string _status = "Ready";
        private DebugButton _pendingDestructiveAction;
        private float _pendingDestructiveUntil;
        private float _nextValueRefresh;

        private GUIStyle _panelStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _headerStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _valueStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _dangerButtonStyle;
        private GUIStyle _tabStyle;
        private GUIStyle _selectedTabStyle;
        private GUIStyle _textFieldStyle;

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

            IReadOnlyList<IDebugPageProvider> providers =
                serviceProvider.GetServices<IDebugPageProvider>();

            List<IDebugPageProvider> sortedProviders =
                new List<IDebugPageProvider>(providers);

            sortedProviders.Sort(
                (left, right) =>
                {
                    int orderComparison =
                        left.Order.CompareTo(right.Order);

                    return orderComparison != 0
                        ? orderComparison
                        : string.Compare(
                            left.DisplayName,
                            right.DisplayName,
                            StringComparison.Ordinal);
                });

            _pages = new DebugPage[sortedProviders.Count];

            for (int index = 0;
                 index < sortedProviders.Count;
                 index++)
            {
                _pages[index] =
                    sortedProviders[index].CreatePage()
                    ?? throw new InvalidOperationException(
                        $"Debug provider '{sortedProviders[index].Id}' returned null.");
            }

            _shutdownSource = new CancellationTokenSource();
            _open = _config.StartOpen;
            _initialized = true;
            enabled = _config.ShouldEnable();
        }

        private void Awake()
        {
            enabled = false;
        }

        private void OnDestroy()
        {
            _shutdownSource?.Cancel();
            _shutdownSource?.Dispose();
            _shutdownSource = null;
        }

        private void OnGUI()
        {
            if (!_initialized || !enabled)
            {
                return;
            }

            RefreshValueCacheIfNeeded();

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
                }

                GUI.matrix = previousMatrix;
                return;
            }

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

            GUI.Label(titleRect, "Unity Architect Debug Hub", _titleStyle);

            Rect closeRect = new Rect(
                panelRect.xMax - 104f,
                panelRect.y + 10f,
                86f,
                48f);

            if (GUI.Button(closeRect, "CLOSE", _buttonStyle))
            {
                _open = false;
                GUI.FocusControl(null);
                return;
            }

            Rect tabsRect = new Rect(
                panelRect.x + 16f,
                panelRect.y + ToolbarHeight,
                panelRect.width - 32f,
                62f);

            DrawTabs(tabsRect);

            Rect contentRect = new Rect(
                panelRect.x + 16f,
                tabsRect.yMax + 8f,
                panelRect.width - 32f,
                panelRect.height - ToolbarHeight - 100f);

            DrawContent(contentRect);
        }

        private void DrawTabs(Rect rect)
        {
            float width = Math.Max(
                rect.width,
                _pages.Length * 150f);

            Rect viewRect = new Rect(0f, 0f, width, 54f);
            _tabScroll = GUI.BeginScrollView(rect, _tabScroll, viewRect);

            for (int index = 0;
                 index < _pages.Length;
                 index++)
            {
                Rect tabRect = new Rect(index * 150f, 0f, 142f, 50f);

                if (GUI.Button(
                        tabRect,
                        _pages[index].DisplayName,
                        index == _selectedPage
                            ? _selectedTabStyle
                            : _tabStyle))
                {
                    _selectedPage = index;
                    _contentScroll = Vector2.zero;
                    _pendingDestructiveAction = null;
                    GUI.FocusControl(null);
                }
            }

            GUI.EndScrollView();
        }

        private void DrawContent(Rect rect)
        {
            if (_pages.Length == 0)
            {
                GUI.Label(rect, "No debug providers registered.", _labelStyle);
                return;
            }

            DebugPage page =
                _pages[Mathf.Clamp(_selectedPage, 0, _pages.Length - 1)];

            float contentHeight = CalculateContentHeight(page);
            Rect viewRect = new Rect(0f, 0f, rect.width - 22f, contentHeight);

            _contentScroll = GUI.BeginScrollView(
                rect,
                _contentScroll,
                viewRect);

            float y = 0f;

            for (int index = 0;
                 index < page.Controls.Count;
                 index++)
            {
                DrawControl(
                    page.Controls[index],
                    new Rect(0f, y, viewRect.width, RowHeight));

                y += page.Controls[index] is DebugHeader
                    ? 52f
                    : RowHeight + 8f;
            }

            GUI.Label(
                new Rect(0f, y + 8f, viewRect.width, 40f),
                _busy ? "Working…" : _status,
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

                float labelWidth = Mathf.Min(300f, rect.width * 0.42f);
                Rect labelRect = new Rect(rect.x, rect.y, labelWidth, rect.height);
                Rect fieldRect = new Rect(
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
                    string next = GUI.TextField(fieldRect, current, _textFieldStyle);

                    if (!string.Equals(current, next, StringComparison.Ordinal))
                    {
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

            ExecuteAsync(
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
            }
        }

        private static float CalculateContentHeight(DebugPage page)
        {
            float height = 56f;

            for (int index = 0;
                 index < page.Controls.Count;
                 index++)
            {
                height += page.Controls[index] is DebugHeader
                    ? 52f
                    : RowHeight + 8f;
            }

            return height;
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
            _nextValueRefresh =
                Time.unscaledTime + _config.RefreshInterval;
        }

        private string GetCachedValue(DebugValue value)
        {
            if (_valueCache.TryGetValue(value, out string cached))
            {
                return cached;
            }

            string current = SafeValue(value.GetValue());
            _valueCache.Add(value, current);
            return current;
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
                fontStyle = FontStyle.Bold
            };

            _dangerButtonStyle = new GUIStyle(_buttonStyle);
            _dangerButtonStyle.normal.textColor = new Color(1f, 0.45f, 0.4f);
            _dangerButtonStyle.hover.textColor = Color.white;

            _tabStyle = new GUIStyle(_buttonStyle)
            {
                fontSize = 15
            };

            _selectedTabStyle = new GUIStyle(_tabStyle);
            _selectedTabStyle.normal.textColor = new Color(0.3f, 0.85f, 1f);

            _textFieldStyle = new GUIStyle(GUI.skin.textField)
            {
                fontSize = 17,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(12, 12, 8, 8)
            };
        }
    }
}
