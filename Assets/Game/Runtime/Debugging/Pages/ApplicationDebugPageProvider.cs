using System;
using UnityEngine;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.Lifecycle;

namespace Game.Debugging
{
    internal sealed class ApplicationDebugPageProvider :
        IDebugPageProvider,
        IDisposable
    {
        private readonly DebugServiceAccessor _services;
        private readonly IUnityLifecycle _lifecycle;
        private bool _hasFocus = Application.isFocused;
        private bool _isPaused;
        private bool _disposed;

        public string Id => "application";
        public string DisplayName => "App";
        public int Order => 0;

        public ApplicationDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);

            _lifecycle = _services.TryGet<IUnityLifecycle>();

            if (_lifecycle != null)
            {
                _lifecycle.FocusChanged += OnFocusChanged;
                _lifecycle.PauseChanged += OnPauseChanged;
            }
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Application")
                .Value("Platform", () => Application.platform.ToString())
                .Value("Version", () => Application.version)
                .Value("Unity", () => Application.unityVersion)
                .Value("Development Build", () => Debug.isDebugBuild.ToString())
                .Value("Target FPS", () => Application.targetFrameRate.ToString())
                .Value("Focused", () => _hasFocus.ToString())
                .Value("Paused", () => _isPaused.ToString())
                .Value("Uptime", () => $"{Time.realtimeSinceStartupAsDouble:0.0}s")
                .Header("Device")
                .Value("Model", () => SystemInfo.deviceModel)
                .Value("OS", () => SystemInfo.operatingSystem)
                .Value("CPU", () => $"{SystemInfo.processorType} ({SystemInfo.processorCount})")
                .Value("RAM", () => $"{SystemInfo.systemMemorySize} MB")
                .Value("Graphics", () => SystemInfo.graphicsDeviceName)
                .Value("Resolution", () => $"{Screen.width} × {Screen.height} @ {Screen.dpi:0} dpi")
                .Header("Game Flow")
                .Value(
                    "Completed",
                    () => _services.TryGet<IGameFlow>()?.IsCompleted.ToString()
                          ?? "Unavailable")
                .Build();
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            if (_lifecycle != null)
            {
                _lifecycle.FocusChanged -= OnFocusChanged;
                _lifecycle.PauseChanged -= OnPauseChanged;
            }
        }

        private void OnFocusChanged(bool hasFocus)
        {
            _hasFocus = hasFocus;
        }

        private void OnPauseChanged(bool isPaused)
        {
            _isPaused = isPaused;
        }
    }

}
