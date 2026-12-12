using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using Cysharp.Threading.Tasks;
using Game.Settings;
using NUnit.Framework;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Save;
using UnityEditor;
using UnityEngine;

namespace Game.Tests.Persistent.Settings
{
    /// <summary>Settings changes still inside the save debounce are written when the app goes to background.</summary>
    public sealed class GameSettingsBackgroundSaveTests
    {
        private GameSettingsDefaults _defaults;

        [TearDown]
        public void TearDown()
        {
            if (_defaults != null)
            {
                UnityEngine.Object.DestroyImmediate(_defaults);
                _defaults = null;
            }
        }

        [Test]
        public async Task Background_WithPendingChange_SavesWithoutWaitingForDebounce()
        {
            GameSettings settings = CreateSettings();
            CountingSave save = new CountingSave();
            FakeLifecycle lifecycle = new FakeLifecycle();
            GameSettingsPersistence owner = Create(settings, save, lifecycle);
            try
            {
                await owner.InitializeAsync();
                await owner.LoadAsync("settings");
                settings.SetMasterVolume(0.3f);

                lifecycle.SetPaused(true);

                Assert.That(save.SaveCount, Is.EqualTo(1));
                Assert.That(owner.IsDirty, Is.False);
            }
            finally
            {
                owner.Dispose();
            }
        }

        [Test]
        public async Task Background_WithoutChanges_DoesNotSave()
        {
            CountingSave save = new CountingSave();
            FakeLifecycle lifecycle = new FakeLifecycle();
            GameSettingsPersistence owner = Create(CreateSettings(), save, lifecycle);
            try
            {
                await owner.InitializeAsync();
                await owner.LoadAsync("settings");

                lifecycle.SetPaused(true);
                lifecycle.SetPaused(false);

                Assert.That(save.SaveCount, Is.Zero);
            }
            finally
            {
                owner.Dispose();
            }
        }

        [Test]
        public async Task Shutdown_StopsObservingBackground()
        {
            FakeLifecycle lifecycle = new FakeLifecycle();
            GameSettingsPersistence owner = Create(CreateSettings(), new CountingSave(), lifecycle);

            await owner.InitializeAsync();
            Assert.That(lifecycle.PauseSubscribers, Is.EqualTo(1));

            await owner.ShutdownAsync();
            owner.Dispose();

            Assert.That(lifecycle.PauseSubscribers, Is.Zero);
        }

        [Test]
        public async Task Shutdown_WhenBackgroundFlushIsPending_WaitsAndDoesNotScheduleAnotherSave()
        {
            GameSettings settings = CreateSettings();
            CountingSave save = new CountingSave { Gate = new TaskCompletionSource<bool>() };
            FakeLifecycle lifecycle = new FakeLifecycle();
            GameSettingsPersistence owner = Create(settings, save, lifecycle);
            try
            {
                await owner.InitializeAsync();
                await owner.LoadAsync("settings");
                settings.SetMasterVolume(0.3f);
                lifecycle.SetPaused(true);
                Task shutdown = owner.ShutdownAsync().AsTask();
                try
                {
                    Assert.That(shutdown.IsCompleted, Is.False);
                    Assert.That(lifecycle.PauseSubscribers, Is.Zero);
                    lifecycle.SetPaused(true);
                }
                finally
                {
                    save.Gate.TrySetResult(true);
                    await shutdown;
                }

                Assert.That(save.SaveCount, Is.EqualTo(1));
                Assert.That(owner.IsDirty, Is.False);
            }
            finally
            {
                save.Gate.TrySetResult(true);
                owner.Dispose();
            }
        }

        private static GameSettingsPersistence Create(
            GameSettings settings, IVersionedSaveService save, IUnityLifecycle lifecycle)
        {
            return new GameSettingsPersistence(
                settings, save, new NullLog(), config: new GameSettingsPersistenceConfig(30d), lifecycle: lifecycle);
        }

        private GameSettings CreateSettings()
        {
            _defaults = ScriptableObject.CreateInstance<GameSettingsDefaults>();
            SerializedObject serialized = new SerializedObject(_defaults);
            serialized.FindProperty("masterVolume").floatValue = 1f;
            serialized.FindProperty("musicVolume").floatValue = 1f;
            serialized.FindProperty("soundVolume").floatValue = 1f;
            serialized.FindProperty("vibrationEnabled").boolValue = true;
            serialized.FindProperty("qualityPresetId").stringValue = "medium";
            serialized.FindProperty("languageCode").stringValue = "en";
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return new GameSettings(_defaults);
        }

        private sealed class CountingSave : IVersionedSaveService
        {
            public int SaveCount { get; private set; }
            public TaskCompletionSource<bool> Gate { get; set; }

            public async Task SaveAsync<TValue>(
                string key, TValue value, int schemaVersion, CancellationToken cancellationToken = default)
            {
                if (Gate != null)
                {
                    await Gate.Task;
                }
                SaveCount++;
            }

            public Task<VersionedSaveLoadResult<TValue>> TryLoadAsync<TValue>(
                string key, int targetSchemaVersion, CancellationToken cancellationToken = default)
            {
                return Task.FromResult((VersionedSaveLoadResult<TValue>)Activator.CreateInstance(
                    typeof(VersionedSaveLoadResult<TValue>),
                    BindingFlags.Instance | BindingFlags.NonPublic,
                    null,
                    new object[]
                    {
                        VersionedSaveLoadStatus.NotFound, default(TValue), 0, targetSchemaVersion, null
                    },
                    null));
            }
        }

        private sealed class FakeLifecycle : IUnityLifecycle
        {
            private Action<bool> _pauseChanged;

            public int PauseSubscribers => _pauseChanged?.GetInvocationList().Length ?? 0;
            public bool HasFocus => true;
            public bool IsPaused { get; private set; }
            public bool IsQuitting => false;

            public event Action<bool> PauseChanged
            {
                add => _pauseChanged += value;
                remove => _pauseChanged -= value;
            }

            public event Action Updated { add { } remove { } }
            public event Action LateUpdated { add { } remove { } }
            public event Action FixedUpdated { add { } remove { } }
            public event Action<bool> FocusChanged { add { } remove { } }
            public event Action LowMemory { add { } remove { } }
            public event Action Quitting { add { } remove { } }

            public void SetPaused(bool paused)
            {
                IsPaused = paused;
                _pauseChanged?.Invoke(paused);
            }
        }

        private sealed class NullLog : ILogService
        {
            public ILogService ForSource(string source) => this;
            public bool IsEnabled(LogLevel level) => true;
            public void Log(LogLevel level, string message) { }
            public void Log(LogLevel level, string message, Exception exception) { }
        }
    }
}
