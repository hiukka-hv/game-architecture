using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Game.Gameplay;
using Game.Mission;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Lifecycle;
using UnityArchitect.Platforms.Unity.Pooling;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Scheduling;
using UnityArchitect.Systems.Threading;
using UnityArchitect.Systems.Time;
using InputVector2 = System.Numerics.Vector2;

namespace Game.Tests.Mission
{
    public sealed class MissionRuntimeIntegrationTests
    {
        private readonly List<GameObject> _ownedObjects =
            new List<GameObject>();
        private MissionConfig _config;
        private MissionSnapshotEventChannel _channel;
        private GameplayInputReader _input;
        private MissionSession _session;

        [TearDown]
        public async Task TearDown()
        {
            if (_session != null)
            {
                await _session.StopAsync();
            }

            _input?.Dispose();
            for (int index = _ownedObjects.Count - 1; index >= 0; index--)
            {
                if (_ownedObjects[index] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_ownedObjects[index]);
                }
            }

            if (_channel != null)
            {
                UnityEngine.Object.DestroyImmediate(_channel);
            }

            if (_config != null)
            {
                UnityEngine.Object.DestroyImmediate(_config);
            }
        }

        [Test]
        public async Task Mission_WhenEnergyIsCollected_RespawnsAndCompletes()
        {
            CreateConfig(targetEnergy: 2, durationSeconds: 10f);
            RecordingLifecycle lifecycle = new RecordingLifecycle();
            RecordingGameClock clock = new RecordingGameClock
            {
                DeltaTime = 0.1f
            };
            RecordingScheduler scheduler = new RecordingScheduler();
            RecordingPool pool = new RecordingPool(_ownedObjects);
            RecordingDispatcher dispatcher = new RecordingDispatcher();
            GameplaySceneContext context = CreateSceneContext();
            GameplayPlayerMotor player = CreatePlayer(lifecycle, clock, context);
            _channel =
                ScriptableObject.CreateInstance<MissionSnapshotEventChannel>();
            List<MissionSnapshot> snapshots = new List<MissionSnapshot>();
            using (_channel.Subscribe(snapshots.Add))
            {
                MissionSessionFactory factory = new MissionSessionFactory(
                    _config,
                    _channel,
                    pool,
                    lifecycle,
                    scheduler,
                    clock,
                    dispatcher);
                _session = await factory.CreateAsync(
                    context,
                    player,
                    _input);
                await _session.StartAsync();

                Assert.That(dispatcher.InvokeCount, Is.EqualTo(1));
                Assert.That(pool.ActiveCount, Is.EqualTo(1));

                lifecycle.RaiseUpdated();
                Assert.That(_session.CurrentSnapshot.CollectedEnergy, Is.EqualTo(1));
                Assert.That(scheduler.ScheduledCount, Is.EqualTo(1));
                Assert.That(pool.ActiveCount, Is.Zero);

                scheduler.TriggerLatest();
                Assert.That(pool.ActiveCount, Is.EqualTo(1));
                lifecycle.RaiseUpdated();

                MissionSnapshot result = _session.CurrentSnapshot;
                Assert.That(result.IsCompleted, Is.True);
                Assert.That(result.IsSuccessful, Is.True);
                Assert.That(result.CollectedEnergy, Is.EqualTo(2));
                Assert.That(_input.Movement, Is.EqualTo(Vector2.zero));
                Assert.That(snapshots.Count, Is.GreaterThanOrEqualTo(4));

                await _session.StopAsync();
                await _session.StopAsync();
                Assert.That(pool.ClearInactiveCount, Is.Zero);
            }
        }

        [Test]
        public async Task Mission_WhenFocusAndManualPauseChange_OwnsPauseHandles()
        {
            CreateConfig(targetEnergy: 2, durationSeconds: 1f);
            RecordingLifecycle lifecycle = new RecordingLifecycle();
            RecordingGameClock clock = new RecordingGameClock
            {
                DeltaTime = 1f
            };
            RecordingPool pool = new RecordingPool(_ownedObjects);
            GameplaySceneContext context = CreateSceneContext();
            GameplayPlayerMotor player = CreatePlayer(lifecycle, clock, context);
            _channel =
                ScriptableObject.CreateInstance<MissionSnapshotEventChannel>();
            _session = new MissionSession(
                _config,
                _channel,
                pool,
                lifecycle,
                new RecordingScheduler(),
                clock,
                context,
                player,
                _input,
                new[] { new Vector2(500f, 500f) });
            await _session.StartAsync();

            MissionSessionFactory factory = new MissionSessionFactory(
                _config,
                _channel,
                pool,
                lifecycle,
                new RecordingScheduler(),
                clock,
                new RecordingDispatcher());
            factory.SetActive(_session);

            lifecycle.RaiseFocusChanged(false);
            Assert.That(clock.ActivePauseCount, Is.EqualTo(1));
            lifecycle.RaiseUpdated();
            Assert.That(_session.CurrentSnapshot.RemainingSeconds, Is.EqualTo(1f));

            _session.SetPaused(true);
            Assert.That(clock.ActivePauseCount, Is.EqualTo(2));
            lifecycle.RaiseFocusChanged(true);
            Assert.That(clock.ActivePauseCount, Is.EqualTo(1));
            _session.SetPaused(false);
            Assert.That(clock.ActivePauseCount, Is.Zero);

            lifecycle.RaiseUpdated();
            Assert.That(_session.CurrentSnapshot.IsCompleted, Is.True);
            Assert.That(_session.CurrentSnapshot.IsSuccessful, Is.False);

            await _session.StopAsync();
            Assert.That(factory.TrySetPaused(true), Is.False);
        }

        [Test]
        public async Task Mission_WhenOrbViewIsDestroyed_StillReleasesPoolOwnership()
        {
            CreateConfig(targetEnergy: 2, durationSeconds: 10f);
            RecordingLifecycle lifecycle = new RecordingLifecycle();
            RecordingGameClock clock = new RecordingGameClock
            {
                DeltaTime = 0.1f
            };
            RecordingPool pool = new RecordingPool(_ownedObjects);
            GameplaySceneContext context = CreateSceneContext();
            GameplayPlayerMotor player = CreatePlayer(lifecycle, clock, context);
            _channel =
                ScriptableObject.CreateInstance<MissionSnapshotEventChannel>();
            _session = new MissionSession(
                _config,
                _channel,
                pool,
                lifecycle,
                new RecordingScheduler(),
                clock,
                context,
                player,
                _input,
                new[] { new Vector2(500f, 500f) });
            await _session.StartAsync();

            GameObject orb = pool.ActiveInstance;
            Assert.That(orb, Is.Not.Null);
            UnityEngine.Object.DestroyImmediate(orb);
            Assert.That(orb == null, Is.True);

            await _session.StopAsync();

            Assert.That(pool.ActiveCount, Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task StopAsync_WhenReturnFails_AttemptsEveryOrbAndRetainsFailure(bool queueReturns)
        {
            CreateConfig(targetEnergy: 3, durationSeconds: 10f);
            SetField(_config, "activeOrbCount", 2);
            RecordingLifecycle lifecycle = new RecordingLifecycle();
            RecordingGameClock clock = new RecordingGameClock();
            RecordingPool pool = new RecordingPool(_ownedObjects);
            GameplaySceneContext context = CreateSceneContext();
            GameplayPlayerMotor player = CreatePlayer(lifecycle, clock, context);
            _channel = ScriptableObject.CreateInstance<MissionSnapshotEventChannel>();
            _session = new MissionSession(
                _config, _channel, pool, lifecycle, new RecordingScheduler(), clock,
                context, player, _input,
                new[] { new Vector2(500f, 500f), new Vector2(-500f, -500f) });
            await _session.StartAsync();
            lifecycle.RaiseFocusChanged(false);
            lifecycle.RaisePauseChanged(true);
            _session.SetPaused(true);
            Assert.That(clock.ActivePauseCount, Is.EqualTo(3));
            pool.QueueReturns = queueReturns;
            pool.FailReturnAttempt = 1;

            Task stop = _session.StopAsync();
            await AsyncAssert.ThrowsAsync<AggregateException>(async () => await stop.ConfigureAwait(false));
            Assert.That(_session.StopAsync(), Is.SameAs(stop));
            await AsyncAssert.ThrowsAsync<AggregateException>(async () => await _session.StopAsync().ConfigureAwait(false));
            Assert.That(pool.ReturnAttempts, Is.EqualTo(2));
            Assert.That(pool.ActiveCount, Is.Zero);
            Assert.That(clock.ActivePauseCount, Is.Zero);
            Assert.That(_session.IsStopped, Is.True);
            lifecycle.RaiseFocusChanged(false);
            lifecycle.RaisePauseChanged(true);
            Assert.That(clock.ActivePauseCount, Is.Zero);
            _session = null;
        }

        [Test]
        public async Task StopAsync_WhenReturnIsPending_SharesCompletionWithoutDuplicateReturns()
        {
            CreateConfig(targetEnergy: 3, durationSeconds: 10f);
            RecordingLifecycle lifecycle = new RecordingLifecycle();
            RecordingGameClock clock = new RecordingGameClock();
            RecordingPool pool = new RecordingPool(_ownedObjects)
            {
                QueueReturns = true,
                ReturnGate = new TaskCompletionSource<bool>()
            };
            GameplaySceneContext context = CreateSceneContext();
            GameplayPlayerMotor player = CreatePlayer(lifecycle, clock, context);
            _channel = ScriptableObject.CreateInstance<MissionSnapshotEventChannel>();
            _session = new MissionSession(
                _config, _channel, pool, lifecycle, new RecordingScheduler(), clock,
                context, player, _input, new[] { new Vector2(500f, 500f) });
            await _session.StartAsync();

            Task first = _session.StopAsync();
            Task second = _session.StopAsync();
            Assert.That(first, Is.SameAs(second));
            Assert.That(first.IsCompleted, Is.False);
            pool.ReturnGate.SetResult(true);
            await Task.WhenAll(first, second);
            Assert.That(pool.ReturnAttempts, Is.EqualTo(1));
            Assert.That(pool.ActiveCount, Is.Zero);
        }

        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public async Task StartAsync_WhenRentedOrbIsInvalid_ReturnsOwnership(
            bool missingView,
            bool queueReturns)
        {
            CreateConfig(targetEnergy: 2, durationSeconds: 10f);
            RecordingLifecycle lifecycle = new RecordingLifecycle();
            RecordingGameClock clock = new RecordingGameClock();
            RecordingPool pool = new RecordingPool(_ownedObjects)
            {
                QueueReturns = queueReturns,
                OmitOrbView = missingView,
                OmitOrbBody = !missingView
            };
            GameplaySceneContext context = CreateSceneContext();
            GameplayPlayerMotor player = CreatePlayer(lifecycle, clock, context);
            _channel = ScriptableObject.CreateInstance<MissionSnapshotEventChannel>();
            _session = new MissionSession(
                _config, _channel, pool, lifecycle, new RecordingScheduler(), clock,
                context, player, _input,
                new[] { new Vector2(500f, 500f) });

            Exception failure = null;
            try
            {
                await _session.StartAsync();
            }
            catch (InvalidOperationException exception)
            {
                failure = exception;
            }

            Assert.That(failure, Is.Not.Null);
            Assert.That(pool.ActiveCount, Is.Zero);
            Assert.That(pool.ReturnAttempts, Is.EqualTo(1));
            await _session.StopAsync();
            Assert.That(pool.ReturnAttempts, Is.EqualTo(1));
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task StopAsync_WhenPreloadIsPending_WaitsAndPreventsSpawn(bool cancelCaller)
        {
            CreateConfig(3, 10f);
            RecordingLifecycle lifecycle = new RecordingLifecycle();
            RecordingGameClock clock = new RecordingGameClock();
            RecordingPool pool = new RecordingPool(_ownedObjects) { PreloadGate = new TaskCompletionSource<bool>() };
            GameplaySceneContext context = CreateSceneContext();
            GameplayPlayerMotor player = CreatePlayer(lifecycle, clock, context);
            _channel = ScriptableObject.CreateInstance<MissionSnapshotEventChannel>();
            _session = new MissionSession(_config, _channel, pool, lifecycle, new RecordingScheduler(), clock,
                context, player, _input, new[] { new Vector2(500f, 500f) });
            using (CancellationTokenSource caller = new CancellationTokenSource())
            {
                Task startup = _session.StartAsync(caller.Token);
                Task stop = _session.StopAsync();
                try
                {
                    Assert.That(stop.IsCompleted, Is.False);
                    Assert.That(_session.IsStopped, Is.True);
                    Assert.That(_session.TrySetPaused(true), Is.False);
                    Assert.That(_session.StopAsync(), Is.SameAs(stop));
                    if (cancelCaller)
                    {
                        caller.Cancel();
                    }
                }
                finally
                {
                    pool.PreloadGate.TrySetResult(true);
                    try { await startup; }
                    catch (OperationCanceledException) when (cancelCaller) { }
                    catch (ObjectDisposedException) when (!cancelCaller) { }
                    await stop;
                }
                Assert.That(startup.IsCompletedSuccessfully, Is.False);
                Assert.That(pool.ActiveCount, Is.Zero);
                Assert.That(pool.ReturnAttempts, Is.Zero);
            }
        }

        [Test]
        public async Task StopAsync_WhenReturnReenters_SharesPublishedCompletion()
        {
            CreateConfig(3, 10f);
            RecordingLifecycle lifecycle = new RecordingLifecycle();
            RecordingGameClock clock = new RecordingGameClock();
            RecordingPool pool = new RecordingPool(_ownedObjects);
            GameplaySceneContext context = CreateSceneContext();
            GameplayPlayerMotor player = CreatePlayer(lifecycle, clock, context);
            _channel = ScriptableObject.CreateInstance<MissionSnapshotEventChannel>();
            _session = new MissionSession(_config, _channel, pool, lifecycle, new RecordingScheduler(), clock,
                context, player, _input, new[] { new Vector2(500f, 500f) });
            await _session.StartAsync();
            Task nested = null;
            pool.OnReturn = () => nested = _session.StopAsync();
            Task stop = _session.StopAsync();
            await stop;
            Assert.That(nested, Is.SameAs(stop));
            Assert.That(pool.ReturnAttempts, Is.EqualTo(1));
        }

        [Test]
        public async Task StopAsync_WhenStartupSnapshotRequestsStop_DoesNotRetainOrbs()
        {
            CreateConfig(3, 10f);
            RecordingLifecycle lifecycle = new RecordingLifecycle();
            RecordingGameClock clock = new RecordingGameClock();
            RecordingPool pool = new RecordingPool(_ownedObjects);
            GameplaySceneContext context = CreateSceneContext();
            GameplayPlayerMotor player = CreatePlayer(lifecycle, clock, context);
            _channel = ScriptableObject.CreateInstance<MissionSnapshotEventChannel>();
            _session = new MissionSession(_config, _channel, pool, lifecycle, new RecordingScheduler(), clock,
                context, player, _input, new[] { new Vector2(500f, 500f) });
            Task stop = null;
            using (_channel.Subscribe(_ => stop = _session.StopAsync()))
            {
                await AsyncAssert.ThrowsAsync<ObjectDisposedException>(() => _session.StartAsync());
                Assert.That(stop, Is.Not.Null);
                await stop;
                Assert.That(pool.ActiveCount, Is.Zero);
                Assert.That(pool.ReturnAttempts, Is.EqualTo(1));
            }
        }

        [Test]
        public async Task Factory_WhenSessionStops_RejectsStaleSnapshotAndActivation()
        {
            CreateConfig(3, 10f);
            RecordingLifecycle lifecycle = new RecordingLifecycle();
            RecordingGameClock clock = new RecordingGameClock();
            RecordingPool pool = new RecordingPool(_ownedObjects);
            RecordingScheduler scheduler = new RecordingScheduler();
            GameplaySceneContext context = CreateSceneContext();
            GameplayPlayerMotor player = CreatePlayer(lifecycle, clock, context);
            _channel = ScriptableObject.CreateInstance<MissionSnapshotEventChannel>();
            MissionSessionFactory factory = new MissionSessionFactory(_config, _channel, pool, lifecycle, scheduler, clock, new RecordingDispatcher());
            _session = await factory.CreateAsync(context, player, _input);
            await _session.StartAsync();
            factory.SetActive(_session);
            Assert.That(factory.TryGetActiveSession(out MissionSession owner), Is.True);
            Assert.That(owner, Is.SameAs(_session));
            Assert.That(factory.TryGetSnapshot(out _), Is.True);
            await _session.StopAsync();
            Assert.That(factory.TryGetSnapshot(out _), Is.False);
            Assert.That(factory.TrySetPaused(true), Is.False);
            Assert.Throws<InvalidOperationException>(() => factory.SetActive(_session));
        }

        private void CreateConfig(int targetEnergy, float durationSeconds)
        {
            _config = ScriptableObject.CreateInstance<MissionConfig>();
            SetField(_config, "targetEnergy", targetEnergy);
            SetField(_config, "durationSeconds", durationSeconds);
            SetField(
                _config,
                "lowTimeWarningSeconds",
                durationSeconds * 0.5f);
            SetField(_config, "energyOrbAddress", "gameplay/orbs/test");
            SetField(_config, "activeOrbCount", 1);
            SetField(_config, "maximumRetainedOrbs", 2);
            SetField(_config, "respawnDelaySeconds", 0f);
            SetField(_config, "collectionRadius", 64f);
            SetField(_config, "spawnRadius", 1f);
            Assert.DoesNotThrow(_config.Validate);
        }

        private GameplaySceneContext CreateSceneContext()
        {
            GameObject rootObject = Own(
                new GameObject(
                    "GameplayRoot",
                    typeof(RectTransform),
                    typeof(GameplaySceneContext)));
            RectTransform root = (RectTransform)rootObject.transform;
            root.sizeDelta = new Vector2(1000f, 1000f);
            RectTransform playerRoot = CreateRoot("PlayerRoot", root);
            RectTransform runtimeRoot = CreateRoot("RuntimeEntities", root);
            GameplaySceneContext context =
                rootObject.GetComponent<GameplaySceneContext>();
            SetField(context, "levelRoot", root);
            SetField(context, "playerRoot", playerRoot);
            SetField(context, "runtimeEntitiesRoot", runtimeRoot);
            SetField(context, "movementBounds", root);
            SetField(context, "modeHudRoot", CreateRoot("ModeHudRoot", root));
            return context;
        }

        private GameplayPlayerMotor CreatePlayer(
            RecordingLifecycle lifecycle,
            RecordingGameClock clock,
            GameplaySceneContext context)
        {
            RecordingValueAction action = new RecordingValueAction("Move");
            _input = new GameplayInputReader(
                new RecordingInputService(action),
                "Gameplay",
                "Move");
            GameObject playerObject = Own(
                new GameObject(
                    "Player",
                    typeof(RectTransform),
                    typeof(GameplayPlayerMotor)));
            RectTransform body = (RectTransform)playerObject.transform;
            body.sizeDelta = new Vector2(20f, 20f);
            body.SetParent(context.PlayerRoot, false);
            GameplayPlayerMotor player =
                playerObject.GetComponent<GameplayPlayerMotor>();
            SetField(player, "body", body);
            player.Initialize(_input, lifecycle, clock, context.MovementBounds, 100f);
            player.ResetPosition();
            return player;
        }

        private RectTransform CreateRoot(string name, Transform parent)
        {
            GameObject value = Own(new GameObject(name, typeof(RectTransform)));
            value.transform.SetParent(parent, false);
            return (RectTransform)value.transform;
        }

        private GameObject Own(GameObject value)
        {
            _ownedObjects.Add(value);
            return value;
        }

        private static void SetField(
            object target,
            string fieldName,
            object value)
        {
            FieldInfo field = target.GetType().GetField(
                fieldName,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            field.SetValue(target, value);
        }

        private sealed class RecordingLifecycle : IUnityLifecycle
        {
            public bool HasFocus { get; private set; } = true;
            public bool IsPaused { get; private set; }
            public bool IsQuitting { get; private set; }

            public event Action Updated;
            public event Action<bool> FocusChanged;
            public event Action<bool> PauseChanged;
            public event Action Quitting;
            public event Action LateUpdated { add { } remove { } }
            public event Action FixedUpdated { add { } remove { } }
            public event Action LowMemory { add { } remove { } }

            public void RaiseUpdated() => Updated?.Invoke();

            public void RaiseFocusChanged(bool hasFocus)
            {
                HasFocus = hasFocus;
                FocusChanged?.Invoke(hasFocus);
            }

            public void RaisePauseChanged(bool isPaused)
            {
                IsPaused = isPaused;
                PauseChanged?.Invoke(isPaused);
            }

            public void RaiseQuitting()
            {
                IsQuitting = true;
                Quitting?.Invoke();
            }
        }

        private sealed class RecordingGameClock : IGameClock
        {
            private int _activePauseCount;

            public float DeltaTime { get; set; }
            public float UnscaledDeltaTime => DeltaTime;
            public float FixedDeltaTime => DeltaTime;
            public float TimeScale => IsPaused ? 0f : 1f;
            public float DesiredTimeScale => 1f;
            public bool IsPaused => _activePauseCount > 0;
            public int ActivePauseCount => _activePauseCount;

            public event Action<float> TimeScaleChanged
            {
                add { }
                remove { }
            }

            public void SetTimeScale(float value)
            {
            }

            public IGamePauseHandle AcquirePause()
            {
                _activePauseCount++;
                return new PauseHandle(() => _activePauseCount--);
            }
        }

        private sealed class PauseHandle : IGamePauseHandle
        {
            private Action _release;

            public bool IsActive => _release != null;

            public PauseHandle(Action release)
            {
                _release = release;
            }

            public void Dispose()
            {
                Action release = _release;
                _release = null;
                release?.Invoke();
            }
        }

        private sealed class RecordingScheduler : IScheduler
        {
            private readonly List<ScheduledTask> _tasks =
                new List<ScheduledTask>();

            public int ScheduledCount =>
                _tasks.FindAll(task => task.IsActive).Count;

            public IScheduledTask Schedule(
                TimeSpan delay,
                Action action,
                ScheduleTimeMode timeMode = ScheduleTimeMode.Unscaled)
            {
                ScheduledTask task = new ScheduledTask(action);
                _tasks.Add(task);
                return task;
            }

            public IScheduledTask ScheduleRepeating(
                TimeSpan initialDelay,
                TimeSpan interval,
                Action action,
                ScheduleTimeMode timeMode = ScheduleTimeMode.Unscaled,
                ScheduledCallbackFailurePolicy failurePolicy =
                    ScheduledCallbackFailurePolicy.CancelTask)
            {
                throw new NotSupportedException();
            }

            public void TriggerLatest()
            {
                _tasks[_tasks.Count - 1].Trigger();
            }
        }

        private sealed class ScheduledTask : IScheduledTask
        {
            private Action _action;

            public bool IsActive => _action != null;

            public ScheduledTask(Action action)
            {
                _action = action;
            }

            public void Trigger()
            {
                Action action = _action;
                _action = null;
                action?.Invoke();
            }

            public void Dispose()
            {
                _action = null;
            }
        }

        private sealed class RecordingDispatcher : IMainThreadDispatcher
        {
            public bool IsMainThread => true;
            public int InvokeCount { get; private set; }

            public bool TryPost(Action action)
            {
                action();
                return true;
            }

            public void Post(Action action) => action();

            public Task InvokeAsync(
                Action action,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                InvokeCount++;
                action();
                return Task.CompletedTask;
            }

            public Task<TResult> InvokeAsync<TResult>(
                Func<TResult> function,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                InvokeCount++;
                return Task.FromResult(function());
            }
        }

        private sealed class RecordingPool : IUnityGameObjectPoolService
        {
            private readonly List<GameObject> _owners;
            private readonly Queue<GameObject> _inactive =
                new Queue<GameObject>();
            private readonly HashSet<GameObject> _active =
                new HashSet<GameObject>();

            public int PoolCount => InstanceCount > 0 ? 1 : 0;
            public int InstanceCount => _inactive.Count + _active.Count;
            public int ActiveCount => _active.Count;
            public int ClearInactiveCount { get; private set; }
            public bool QueueReturns { get; set; }
            public bool OmitOrbView { get; set; }
            public bool OmitOrbBody { get; set; }
            public int FailReturnAttempt { get; set; }
            public int ReturnAttempts { get; private set; }
            public TaskCompletionSource<bool> ReturnGate { get; set; }
            public TaskCompletionSource<bool> PreloadGate { get; set; }
            public Action OnReturn { get; set; }

            public GameObject ActiveInstance
            {
                get
                {
                    foreach (GameObject instance in _active)
                    {
                        return instance;
                    }

                    return null;
                }
            }

            public RecordingPool(List<GameObject> owners)
            {
                _owners = owners;
            }

            public async Task PreloadAsync(
                string key,
                int count,
                int maximumRetained = 32,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (PreloadGate != null)
                {
                    await PreloadGate.Task;
                }
                while (InstanceCount < count)
                {
                    GameObject orb = new GameObject(
                        "EnergyOrb",
                        typeof(RectTransform),
                        typeof(EnergyOrbView));
                    if (OmitOrbView)
                    {
                        UnityEngine.Object.DestroyImmediate(orb.GetComponent<EnergyOrbView>());
                    }
                    else if (!OmitOrbBody)
                    {
                        SetField(
                            orb.GetComponent<EnergyOrbView>(),
                            "body",
                            orb.transform);
                    }
                    orb.SetActive(false);
                    _owners.Add(orb);
                    _inactive.Enqueue(orb);
                }

            }

            public Task<GameObject> RentAsync(
                string key,
                Transform parent = null,
                int maximumRetained = 32,
                CancellationToken cancellationToken = default) =>
                Rent(key, parent, true, cancellationToken);

            public Task<GameObject> RentInactiveAsync(
                string key,
                Transform parent = null,
                int maximumRetained = 32,
                CancellationToken cancellationToken = default) =>
                Rent(key, parent, false, cancellationToken);

            public bool TryRent(
                string key,
                out GameObject instance,
                Transform parent = null,
                int maximumRetained = 32,
                bool activateOnRent = true)
            {
                if (_inactive.Count == 0)
                {
                    instance = null;
                    return false;
                }

                instance = _inactive.Dequeue();
                _active.Add(instance);
                instance.transform.SetParent(parent, false);
                instance.SetActive(activateOnRent);
                return true;
            }

            public bool TryReturn(GameObject instance)
            {
                return !QueueReturns && ReturnOwned(instance);
            }

            private bool ReturnOwned(GameObject instance)
            {
                ReturnAttempts++;
                OnReturn?.Invoke();
                if (!_active.Remove(instance))
                {
                    return false;
                }

                if (instance == null)
                {
                    return true;
                }

                instance.SetActive(false);
                instance.transform.SetParent(null, false);
                _inactive.Enqueue(instance);
                if (ReturnAttempts == FailReturnAttempt)
                {
                    throw new InvalidOperationException("return failed after committing ownership");
                }
                return true;
            }

            public async Task ReturnAsync(
                GameObject instance,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (ReturnGate != null)
                {
                    await ReturnGate.Task;
                }
                if (!ReturnOwned(instance))
                {
                    throw new InvalidOperationException();
                }
            }

            public Task ClearInactiveAsync(
                string key,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ClearInactiveCount++;
                while (_inactive.Count > 0)
                {
                    GameObject orb = _inactive.Dequeue();
                    _owners.Remove(orb);
                    UnityEngine.Object.DestroyImmediate(orb);
                }

                return Task.CompletedTask;
            }

            public Task ReleaseAllAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                while (_inactive.Count > 0)
                {
                    UnityEngine.Object.DestroyImmediate(_inactive.Dequeue());
                }

                foreach (GameObject orb in _active)
                {
                    UnityEngine.Object.DestroyImmediate(orb);
                }

                _active.Clear();
                return Task.CompletedTask;
            }

            private Task<GameObject> Rent(
                string key,
                Transform parent,
                bool activate,
                CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!TryRent(key, out GameObject result, parent, 32, activate))
                {
                    throw new InvalidOperationException();
                }

                return Task.FromResult(result);
            }
        }

        private sealed class RecordingInputService : IInputService
        {
            private readonly RecordingInputMap _map;

            public IReadOnlyList<IInputMap> Maps => new[] { _map };
            public bool IsSuspended => false;

            public RecordingInputService(RecordingValueAction action)
            {
                _map = new RecordingInputMap(action);
            }

            public bool ContainsMap(string mapId) => mapId == _map.Id;
            public bool TryGetMap(string mapId, out IInputMap map)
            {
                map = ContainsMap(mapId) ? _map : null;
                return map != null;
            }

            public IInputMap GetMap(string mapId) =>
                TryGetMap(mapId, out IInputMap map)
                    ? map
                    : throw new InvalidOperationException();

            public IInputMapHandle AcquireMap(string mapId) =>
                throw new NotSupportedException();
            public IInputSuspensionHandle AcquireSuspension() =>
                throw new NotSupportedException();
            public void EnableMap(string mapId) => GetMap(mapId).Enable();
            public void DisableMap(string mapId) => GetMap(mapId).Disable();
            public void DisableAll() => _map.Disable();
        }

        private sealed class RecordingInputMap : IInputMap
        {
            private readonly RecordingValueAction _action;

            public string Id => "Gameplay";
            public bool IsEnabled { get; private set; }
            public IReadOnlyList<IInputAction> Actions => new[] { _action };

            public RecordingInputMap(RecordingValueAction action)
            {
                _action = action;
            }

            public void Enable() => IsEnabled = true;
            public void Disable() => IsEnabled = false;
            public bool ContainsAction(string actionId) => actionId == _action.Id;
            public bool TryGetAction(string actionId, out IInputAction action)
            {
                action = ContainsAction(actionId) ? _action : null;
                return action != null;
            }

            public IInputAction GetAction(string actionId) =>
                TryGetAction(actionId, out IInputAction action)
                    ? action
                    : throw new InvalidOperationException();

            public bool TryGetValueAction<TValue>(
                string actionId,
                out IInputValueAction<TValue> action)
            {
                action = ContainsAction(actionId) &&
                         typeof(TValue) == typeof(InputVector2)
                    ? (IInputValueAction<TValue>)(object)_action
                    : null;
                return action != null;
            }

            public IInputValueAction<TValue> GetValueAction<TValue>(
                string actionId) =>
                TryGetValueAction(
                    actionId,
                    out IInputValueAction<TValue> action)
                    ? action
                    : throw new InvalidOperationException();
        }

        private sealed class RecordingValueAction :
            IInputValueAction<InputVector2>
        {
            public string Id { get; }
            public bool IsEnabled => true;
            public InputActionPhase Phase => InputActionPhase.Waiting;
            public InputVector2 Value { get; private set; }

            public event Action Started { add { } remove { } }
            public event Action Performed { add { } remove { } }
            public event Action Canceled { add { } remove { } }
            public event Action<InputVector2> ValueChanged
            {
                add { }
                remove { }
            }

            public RecordingValueAction(string id)
            {
                Id = id;
            }
        }
    }
}
