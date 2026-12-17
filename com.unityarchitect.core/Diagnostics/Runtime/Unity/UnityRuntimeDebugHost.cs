using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Platforms.Unity.Bootstrap;
using UnityArchitect.Systems.Logging;

namespace UnityArchitect.Platforms.Unity.Diagnostics
{
    [DisallowMultipleComponent]
    public sealed partial class UnityRuntimeDebugHost :
        MonoBehaviour,
        IUnityApplicationConsumer,
        IApplicationShutdownHandler
    {
        private const float LauncherRefreshSeconds = 0.25f;
        private const float FpsSmoothing = 0.08f;

        private DiagnosticsUiConfig _config;
        private RuntimeDebugPageRegistry _pageRegistry;
        private readonly RuntimeDebugNavigationState _navigation =
            new RuntimeDebugNavigationState();
        private readonly Dictionary<DebugValue, string> _valueCache =
            new Dictionary<DebugValue, string>();
        private readonly Dictionary<DebugTextArea, string> _textCache =
            new Dictionary<DebugTextArea, string>();
        private readonly HashSet<object> _reportedFailures = new HashSet<object>();
        private CancellationTokenSource _shutdownSource;
        private ILogService _log;
        private Task _activeOperation = Task.CompletedTask;
        private bool _stopped;

        private bool _open;
        private bool _initialized;
        private bool _isAllowed;
        private bool _busy;
        private string _status = "Ready";
        private string _search = string.Empty;
        private string _pageSearch = string.Empty;
        private DebugChoice _openChoice;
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
        private bool _viewDirty = true;
        private DebugOverlaySettings _overlays;

        /// <summary>Hides the FPS launcher while <see cref="DebugOverlay.Fps"/> is hidden.</summary>
        public void ConfigureOverlays(DebugOverlaySettings overlays)
        {
            if (_overlays != null)
            {
                _overlays.Changed -= OnOverlayChanged;
            }

            _overlays = overlays;
            if (_overlays != null)
            {
                _overlays.Changed += OnOverlayChanged;
            }

            _viewDirty = true;
        }

        /// <summary>Opens the Diagnostics panel, also while the launcher is hidden; ignored before initialization.</summary>
        public void Open()
        {
            if (_isAllowed && _initialized && !_stopped)
            {
                OpenHub();
            }
        }

        private void OnOverlayChanged(DebugOverlay overlay)
        {
            if (overlay == DebugOverlay.Fps)
            {
                _viewDirty = true;
            }
        }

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
                throw new InvalidOperationException("Runtime debug host is already initialized.");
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
                throw new InvalidOperationException("Runtime debug host must be configured before initialization.");
            }

            if (!_isAllowed)
            {
                enabled = false;
                _initialized = true;
                return;
            }

            _log = serviceProvider.GetService(typeof(ILogService)) as ILogService;
            IReadOnlyList<IDebugPageProvider> providers =
                serviceProvider.GetServices<IDebugPageProvider>();

            _pageRegistry = new RuntimeDebugPageRegistry(providers, ReportException);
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
            ConfigureOverlays(null);
            StopAcceptingOperations();
            ReleaseView();
        }

        public async Task ShutdownAsync(CancellationToken cancellationToken)
        {
            // Owner shutdown drains even when the initiating caller has canceled.
            StopAcceptingOperations();
            await _activeOperation;
            _pageRegistry = null;
            _valueCache.Clear();
            _textCache.Clear();
            _reportedFailures.Clear();
            _showErrors = null;
            _log = null;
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
            HideView();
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
                ReportException(exception);
            }
            finally
            {
                shutdownSource.Dispose();
            }
        }

        // Failures reach the shared log service when composition registered one; the console is the fallback.
        private void ReportException(Exception exception)
        {
            ILogService log = _log;
            if (log != null)
            {
                log.Log(LogLevel.Error, "Runtime debug host failure.", exception);
                return;
            }

            Debug.LogException(exception);
        }

        private void Update()
        {
            if (!_isAllowed || !_initialized)
            {
                return;
            }

            EnsureView();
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
                GoBack();
                return;
            }

            float deltaTime = Time.unscaledDeltaTime;
            if (deltaTime > 0f)
            {
                _smoothedDeltaTime = _smoothedDeltaTime <= 0f
                    ? deltaTime
                    : Mathf.Lerp(_smoothedDeltaTime, deltaTime, FpsSmoothing);
            }
            if (Time.unscaledTime >= _nextLauncherRefresh)
            {
                _fpsText = _smoothedDeltaTime > 0f ? $"{1f / _smoothedDeltaTime:0} FPS" : "FPS —";
                long errors = _logs == null ? 0 : _logs.ErrorCount;
                _errorText = errors == 0 ? string.Empty : errors > 999 ? "999+" : errors.ToString();
                _nextLauncherRefresh = Time.unscaledTime + LauncherRefreshSeconds;
            }

            SyncView(_open && RefreshValueCacheIfNeeded());
        }

        private void RunAsync(string operationName, Func<CancellationToken, Task> operation)
        {
            if (!_isAllowed || _busy || _shutdownSource == null)
            {
                return;
            }

            _activeOperation = ExecuteAsync(operationName, operation, _shutdownSource.Token);
        }

        private async Task ExecuteAsync(
            string operationName,
            Func<CancellationToken, Task> operation,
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
                ReportException(exception);
            }
            finally
            {
                _busy = false;
                _nextValueRefresh = 0f;
            }
        }
    }
}
