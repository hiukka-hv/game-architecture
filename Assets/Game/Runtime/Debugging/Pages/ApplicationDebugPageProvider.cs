using System;
using UnityEngine;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.GameFlow;
using UnityArchitect.Platforms.Unity.Lifecycle;

namespace Game.Debugging
{
    internal sealed class ApplicationDebugPageProvider :
        IDebugPageProvider,
        IDebugPageGroupProvider
    {
        private readonly DebugServiceAccessor _services;
        private readonly IUnityLifecycle _lifecycle;

        public string Id => "application";
        public string DisplayName => "App";
        public int Order => 0;
        public DebugPageGroup Group => DebugPageGroup.Overview;

        public ApplicationDebugPageProvider(
            DebugServiceAccessor services)
        {
            _services = services
                ?? throw new ArgumentNullException(nameof(services));

            _lifecycle =
                _services.TryGetApplication<IUnityLifecycle>();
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
                .Value(
                    "Focused",
                    () => (_lifecycle?.HasFocus ?? Application.isFocused)
                        .ToString())
                .Value(
                    "Paused",
                    () => (_lifecycle?.IsPaused ?? false).ToString())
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
                    () => _services.TryGetApplication<IGameFlow>()
                              ?.IsCompleted.ToString()
                          ?? "Unavailable")
                .Build();
        }
    }

}
