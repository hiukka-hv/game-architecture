using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Game.Bootstrap;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.GameFlow;
using UnityArchitect.GameFlow.Scene;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Audio;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Resource;
using UnityArchitect.Systems.Save;
using UnityArchitect.Systems.Scene;

namespace Game.Debugging
{
    internal sealed class DebugServiceAccessor
    {
        private readonly IServiceProvider _services;
        private readonly ISharedServiceProvider _sharedServices;

        public DebugServiceAccessor(IServiceProvider services)
        {
            _services = services
                ?? throw new ArgumentNullException(nameof(services));
            _sharedServices =
                services.GetService<ISharedServiceProvider>();
        }

        public TService Get<TService>() where TService : class
        {
            return TryGet<TService>()
                   ?? throw new InvalidOperationException(
                       $"Service '{typeof(TService).Name}' is not available.");
        }

        public TService TryGet<TService>() where TService : class
        {
            return _sharedServices?.GetService(typeof(TService)) as TService
                   ?? _services.GetService<TService>();
        }
    }

    internal sealed class ApplicationDebugPageProvider :
        IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private bool _hasFocus = Application.isFocused;
        private bool _isPaused;

        public string Id => "application";
        public string DisplayName => "App";
        public int Order => 0;

        public ApplicationDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);

            IUnityLifecycle lifecycle = _services.TryGet<IUnityLifecycle>();

            if (lifecycle != null)
            {
                lifecycle.FocusChanged += hasFocus => _hasFocus = hasFocus;
                lifecycle.PauseChanged += isPaused => _isPaused = isPaused;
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
    }

    internal sealed class SceneDebugPageProvider : IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private readonly SceneCatalog _catalog;

        public string Id => "scene";
        public string DisplayName => "Scenes";
        public int Order => 10;

        public SceneDebugPageProvider(
            IServiceProvider services,
            SceneCatalog catalog)
        {
            _services = new DebugServiceAccessor(services);
            _catalog = catalog
                ?? throw new ArgumentNullException(nameof(catalog));
        }

        public DebugPage CreatePage()
        {
            DebugPageBuilder builder =
                new DebugPageBuilder(Id, DisplayName)
                    .Header("Scene Service");

            for (int index = 0;
                 index < _catalog.Scenes.Count;
                 index++)
            {
                GameScene scene = _catalog.Scenes[index];
                GameScene capturedScene = scene;

                builder
                    .Header($"{scene.Id} ({(scene.Persistent ? "Persistent" : "Transient")})")
                    .Value("Address", () => capturedScene.Address)
                    .Value("Loaded", () => SceneService().IsLoaded(capturedScene).ToString())
                    .Value("Initialized", () => SceneService().IsInitialized(capturedScene).ToString())
                    .Value("Entered", () => SceneService().IsEntered(capturedScene.Id).ToString())
                    .Button(
                        $"Load {scene.Id}",
                        token => SceneService().LoadAsync(
                            capturedScene,
                            cancellationToken: token))
                    .Button(
                        $"Prepare {scene.Id}",
                        token => SceneService().PrepareAsync(
                            capturedScene,
                            false,
                            token))
                    .Button(
                        $"Set {scene.Id} Active",
                        token => SceneService().SetAsActiveSceneAsync(
                            capturedScene,
                            token));

                if (!scene.Persistent)
                {
                    builder.Button(
                        $"Unload {scene.Id}",
                        token => SceneService().UnloadAsync(
                            capturedScene,
                            token),
                        true);
                }
            }

            return builder.Build();
        }

        private ISceneService SceneService()
        {
            return _services.Get<ISceneService>();
        }
    }

    [Serializable]
    internal sealed class DebugSavePayload
    {
        public string Message;
        public long TimestampUtc;
        public int Sequence;
    }

    internal sealed class SaveDebugPageProvider : IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private string _key = "debug_probe";
        private string _result = "Not executed";
        private int _sequence;

        public string Id => "save";
        public string DisplayName => "Save";
        public int Order => 20;

        public SaveDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Save Storage")
                .TextField("Key", () => _key, value => _key = NormalizeKey(value), "debug_probe")
                .Value("Result", () => _result)
                .Button("Exists", CheckExistsAsync)
                .Button("Write Test Payload", WriteAsync)
                .Button("Read Test Payload", ReadAsync)
                .Button("Delete Key", DeleteAsync, true)
                .Button("Delete All Saves", DeleteAllAsync, true)
                .Build();
        }

        private async Task CheckExistsAsync(CancellationToken token)
        {
            bool exists = await SaveService().ExistsAsync(RequireKey(), token);
            _result = exists ? "Exists" : "Not found";
        }

        private async Task WriteAsync(CancellationToken token)
        {
            DebugSavePayload payload = new DebugSavePayload
            {
                Message = "Unity Architect debug payload",
                TimestampUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                Sequence = ++_sequence
            };

            await SaveService().SaveAsync(RequireKey(), payload, token);
            _result = $"Saved sequence {payload.Sequence}";
        }

        private async Task ReadAsync(CancellationToken token)
        {
            SaveLoadResult<DebugSavePayload> result =
                await SaveService().TryLoadAsync<DebugSavePayload>(
                    RequireKey(),
                    token);

            _result = result.Status == SaveLoadStatus.Succeeded
                ? $"Loaded #{result.Value.Sequence}: {result.Value.Message}"
                : result.Status.ToString();
        }

        private async Task DeleteAsync(CancellationToken token)
        {
            await SaveService().DeleteAsync(RequireKey(), token);
            _result = "Deleted";
        }

        private async Task DeleteAllAsync(CancellationToken token)
        {
            await SaveService().DeleteAllAsync(token);
            _result = "All saves deleted";
        }

        private ISaveService SaveService() => _services.Get<ISaveService>();

        private string RequireKey()
        {
            if (string.IsNullOrWhiteSpace(_key))
            {
                throw new InvalidOperationException("Save key is empty.");
            }

            return _key;
        }

        private static string NormalizeKey(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return string.Empty;
            }

            char[] buffer = new char[value.Length];
            int count = 0;

            for (int index = 0; index < value.Length; index++)
            {
                char character = value[index];
                if (char.IsLetterOrDigit(character) || character == '-' || character == '_')
                {
                    buffer[count++] = character;
                }
            }

            return new string(buffer, 0, count);
        }
    }

    internal sealed class AudioDebugPageProvider : IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private string _audioKey = string.Empty;

        public string Id => "audio";
        public string DisplayName => "Audio";
        public int Order => 30;

        public AudioDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
        }

        public DebugPage CreatePage()
        {
            DebugPageBuilder builder =
                new DebugPageBuilder(Id, DisplayName)
                    .Header("Audio Service")
                    .Value("Available", () => (_services.TryGet<IAudioService>() != null).ToString())
                    .TextField("Addressable Key", () => _audioKey, value => _audioKey = value.Trim());

            foreach (AudioChannel channel in Enum.GetValues(typeof(AudioChannel)))
            {
                AudioChannel capturedChannel = channel;
                builder
                    .Slider(
                        $"{channel} Volume",
                        0f,
                        1f,
                        () => AudioServiceOrNull()?.GetVolume(capturedChannel) ?? 0f,
                        value => AudioServiceOrNull()?.SetVolume(capturedChannel, value))
                    .Toggle(
                        $"{channel} Muted",
                        () => AudioServiceOrNull()?.IsMuted(capturedChannel) ?? false,
                        (value, token) =>
                        {
                            AudioService().SetMuted(capturedChannel, value);
                            return Task.CompletedTask;
                        });
            }

            return builder
                .Button(
                    "Play Music",
                    token => AudioService().PlayMusicAsync(RequireAudioKey(), cancellationToken: token))
                .Button(
                    "Play SFX",
                    token => AudioService().PlaySfxAsync(RequireAudioKey(), cancellationToken: token))
                .Button(
                    "Stop Music",
                    token => AudioService().StopMusicAsync(0.25f, token))
                .Build();
        }

        private IAudioService AudioService() => _services.Get<IAudioService>();
        private IAudioService AudioServiceOrNull() => _services.TryGet<IAudioService>();

        private string RequireAudioKey()
        {
            if (string.IsNullOrWhiteSpace(_audioKey))
            {
                throw new InvalidOperationException("Audio key is empty.");
            }

            return _audioKey.Trim();
        }
    }

    internal sealed class ResourceDebugPageProvider : IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;
        private readonly List<IResourceHandle> _handles = new List<IResourceHandle>();
        private readonly List<GameObject> _instances = new List<GameObject>();
        private string _key = string.Empty;
        private string _result = "Not executed";

        public string Id => "resource";
        public string DisplayName => "Resources";
        public int Order => 40;

        public ResourceDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
        }

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .Header("Addressables")
                .TextField("Key", () => _key, value => _key = value.Trim())
                .Value("Result", () => _result)
                .Value("Held Handles", () => _handles.Count.ToString())
                .Value("Instances", () => _instances.Count.ToString())
                .Button("Load Object", LoadAsync)
                .Button("Instantiate Prefab", InstantiateAsync)
                .Button("Release Handles", ReleaseHandlesAsync, true)
                .Button("Release Instances", ReleaseInstancesAsync, true)
                .Build();
        }

        private async Task LoadAsync(CancellationToken token)
        {
            IResourceHandle<UnityEngine.Object> handle =
                await _services.Get<IResourceService>()
                    .LoadAsync<UnityEngine.Object>(RequireKey(), token);

            _handles.Add(handle);
            _result = $"Loaded {handle.Value?.name ?? handle.Key}";
        }

        private async Task InstantiateAsync(CancellationToken token)
        {
            GameObject instance =
                await _services.Get<IUnityResourceService>()
                    .InstantiateAsync(RequireKey(), cancellationToken: token);

            _instances.Add(instance);
            _result = $"Instantiated {instance.name}";
        }

        private Task ReleaseHandlesAsync(CancellationToken token)
        {
            for (int index = _handles.Count - 1; index >= 0; index--)
            {
                _handles[index]?.Release();
            }

            _handles.Clear();
            _result = "Handles released";
            return Task.CompletedTask;
        }

        private Task ReleaseInstancesAsync(CancellationToken token)
        {
            IUnityResourceService service = _services.Get<IUnityResourceService>();

            for (int index = _instances.Count - 1; index >= 0; index--)
            {
                if (_instances[index] != null)
                {
                    service.ReleaseInstance(_instances[index]);
                }
            }

            _instances.Clear();
            _result = "Instances released";
            return Task.CompletedTask;
        }

        private string RequireKey()
        {
            if (string.IsNullOrWhiteSpace(_key))
            {
                throw new InvalidOperationException("Resource key is empty.");
            }

            return _key.Trim();
        }
    }

    internal sealed class InputDebugPageProvider : IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;

        public string Id => "input";
        public string DisplayName => "Input";
        public int Order => 50;

        public InputDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
        }

        public DebugPage CreatePage()
        {
            DebugPageBuilder builder = new DebugPageBuilder(Id, DisplayName)
                .Header("Input Service")
                .Value("Available", () => (_services.TryGet<IInputService>() != null).ToString())
                .Value("Map Count", () => (_services.TryGet<IInputService>()?.Maps.Count ?? 0).ToString())
                .Button(
                    "Disable All Maps",
                    token =>
                    {
                        _services.Get<IInputService>().DisableAll();
                        return Task.CompletedTask;
                    },
                    true);

            IInputService inputService = _services.TryGet<IInputService>();

            if (inputService != null)
            {
                for (int index = 0; index < inputService.Maps.Count; index++)
                {
                    IInputMap map = inputService.Maps[index];
                    IInputMap capturedMap = map;

                    builder
                        .Header(map.Id)
                        .Toggle(
                            "Enabled",
                            () => capturedMap.IsEnabled,
                            (value, token) =>
                            {
                                if (value) capturedMap.Enable();
                                else capturedMap.Disable();
                                return Task.CompletedTask;
                            })
                        .Value("Actions", () => capturedMap.Actions.Count.ToString());
                }
            }

            return builder.Build();
        }
    }

    internal sealed class LoggingDebugPageProvider : IDebugPageProvider
    {
        private readonly DebugServiceAccessor _services;

        public string Id => "logging";
        public string DisplayName => "Logs";
        public int Order => 60;

        public LoggingDebugPageProvider(IServiceProvider services)
        {
            _services = new DebugServiceAccessor(services);
        }

        public DebugPage CreatePage()
        {
            DebugPageBuilder builder = new DebugPageBuilder(Id, DisplayName)
                .Header("Logging")
                .Value(
                    "ILogger Available",
                    () => (_services.TryGet<UnityArchitect.Systems.Logging.ILogger>() != null)
                        .ToString());

            foreach (LogLevel level in Enum.GetValues(typeof(LogLevel)))
            {
                LogLevel capturedLevel = level;
                builder.Button(
                    $"Emit {level}",
                    token =>
                    {
                        UnityArchitect.Systems.Logging.ILogger logger =
                            _services.TryGet<UnityArchitect.Systems.Logging.ILogger>();
                        string message = $"Debug Hub {capturedLevel} probe at {DateTime.Now:T}";

                        if (logger != null) logger.Log(capturedLevel, message);
                        else Debug.Log($"[{capturedLevel}] {message}");

                        return Task.CompletedTask;
                    });
            }

            return builder.Build();
        }
    }
}
