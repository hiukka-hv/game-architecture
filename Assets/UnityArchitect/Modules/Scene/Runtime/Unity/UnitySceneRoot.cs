using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;
using UnityEngine.Serialization;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Lifecycle;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using Stopwatch = System.Diagnostics.Stopwatch;
#endif

namespace UnityArchitect.Platforms.Unity.Scene
{
    [DisallowMultipleComponent]
    public sealed class UnitySceneRoot :
        MonoBehaviour,
        ISceneRoot
    {
        [FormerlySerializedAs("viewRoots")]
        [SerializeField]
        private MonoBehaviour[] lifecycleParticipants =
            Array.Empty<MonoBehaviour>();

        private UnitySceneServiceScope _serviceScope;
        private readonly List<Exception> _terminalShutdownFailures =
            new List<Exception>();
        private bool _initialized;
        private bool _entered;
        private bool _participantsShutdown;
        private bool _disposed;

        public bool IsInitialized =>
            _initialized;

        public bool IsEntered =>
            _entered;

        internal bool HasPendingCleanup =>
            _serviceScope != null &&
            _serviceScope.HasPendingCleanup;

        public async UniTask InitializeAsync(
            IServiceProvider serviceProvider,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();

            if (_participantsShutdown)
            {
                throw new InvalidOperationException(
                    $"Scene root '{name}' cannot initialize after cleanup began.");
            }

            if (_initialized)
            {
                return;
            }

            if (serviceProvider == null)
            {
                throw new ArgumentNullException(
                    nameof(serviceProvider));
            }

            _serviceScope = DiscoverServiceScope();

            ValidateConfiguration(_serviceScope);

            int initializedParticipantCount = 0;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Stopwatch timing = Stopwatch.StartNew();
            string stage = "create-provider";
            long providerMs = 0;
            long presentersMs = 0;
            long failedAtMs = 0;
            bool completed = false;
#endif

            try
            {
                IServiceProvider sceneProvider =
                    await CreateSceneProviderAsync(
                        serviceProvider,
                        _serviceScope,
                        cancellationToken);
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                providerMs = timing.ElapsedMilliseconds;
                stage = "initialize-participants";
#endif

                for (int index = 0;
                     index < lifecycleParticipants.Length;
                     index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    initializedParticipantCount++;

                    GetLifecycleParticipant(index).Initialize(
                        sceneProvider);
                }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                presentersMs = timing.ElapsedMilliseconds - providerMs;
                stage = "last-frame-and-canvas";
#endif

                await UniTask.Yield(
                    PlayerLoopTiming.LastPostLateUpdate,
                    cancellationToken);

                Canvas.ForceUpdateCanvases();

                _initialized = true;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                completed = true;
#endif
            }
            catch (Exception initializationException)
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                failedAtMs = timing.ElapsedMilliseconds;
#endif
                List<Exception> cleanupExceptions = null;

                DisposeParticipantRange(
                    initializedParticipantCount,
                    ref cleanupExceptions);

                try
                {
                    await ReleaseServiceScopeAsync(
                        CancellationToken.None);
                }
                catch (Exception exception)
                {
                    AddException(
                        ref cleanupExceptions,
                        exception);
                }

                if (cleanupExceptions != null)
                {
                    _disposed = !HasPendingCleanup;
                    throw new AggregateException(
                        $"Scene root '{name}' failed during initialization " +
                        "and cleanup.",
                        PrependException(
                            initializationException,
                            cleanupExceptions));
                }

                _disposed = !HasPendingCleanup;
                throw;
            }
            finally
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                Debug.Log($"[SceneTiming] sceneRoot name={name} stage={stage} " +
                          $"completed={completed} providerMs={providerMs} " +
                          $"presentersMs={presentersMs} failedAtMs={failedAtMs} " +
                          $"totalMs={timing.ElapsedMilliseconds}");
#endif
            }
        }

        public UniTask EnterAsync(
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            cancellationToken.ThrowIfCancellationRequested();

            if (!_initialized)
            {
                throw new InvalidOperationException(
                    $"Scene root '{name}' must be initialized before entering.");
            }

            if (_entered)
            {
                return UniTask.CompletedTask;
            }

            int enteredParticipantCount = 0;

            try
            {
                for (int index = 0;
                     index < lifecycleParticipants.Length;
                     index++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    enteredParticipantCount++;
                    GetLifecycleParticipant(index).Enter();
                }

                _entered = true;
                return UniTask.CompletedTask;
            }
            catch (Exception enterException)
            {
                List<Exception> rollbackExceptions = null;

                for (int index = enteredParticipantCount - 1;
                     index >= 0;
                     index--)
                {
                    try
                    {
                        GetLifecycleParticipant(index).Exit();
                    }
                    catch (Exception exception)
                    {
                        AddException(
                            ref rollbackExceptions,
                            exception);
                    }
                }

                if (rollbackExceptions != null)
                {
                    throw new AggregateException(
                        $"Scene root '{name}' failed while entering and " +
                        "rolling back lifecycle participants.",
                        PrependException(
                            enterException,
                            rollbackExceptions));
                }

                throw;
            }
        }

        public UniTask ExitAsync(
            CancellationToken cancellationToken = default)
        {
            if (_disposed || !_entered)
            {
                return UniTask.CompletedTask;
            }

            cancellationToken.ThrowIfCancellationRequested();

            List<Exception> exceptions = null;

            for (int index = lifecycleParticipants.Length - 1;
                 index >= 0;
                 index--)
            {
                try
                {
                    GetLifecycleParticipant(index).Exit();
                }
                catch (Exception exception)
                {
                    AddException(
                        ref exceptions,
                        exception);
                }
            }

            _entered = false;

            if (exceptions != null)
            {
                throw new AggregateException(
                    $"One or more lifecycle participants in scene root " +
                    $"'{name}' failed while exiting.",
                    exceptions);
            }

            return UniTask.CompletedTask;
        }

        public async UniTask ShutdownAsync(
            CancellationToken cancellationToken = default)
        {
            if (_disposed)
            {
                return;
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (!_participantsShutdown)
            {
                try
                {
                    await ExitAsync(CancellationToken.None);
                }
                catch (Exception exception)
                {
                    _terminalShutdownFailures.Add(exception);
                }

                _participantsShutdown = true;

                for (int index = lifecycleParticipants.Length - 1;
                     index >= 0;
                     index--)
                {
                    try
                    {
                        GetLifecycleParticipant(index).Dispose();
                    }
                    catch (Exception exception)
                    {
                        _terminalShutdownFailures.Add(exception);
                    }
                }
            }

            Exception scopeFailure = null;
            try
            {
                await ReleaseServiceScopeAsync(
                    CancellationToken.None);
            }
            catch (Exception exception)
            {
                scopeFailure = exception;
            }

            _initialized = false;
            _entered = false;
            bool pending = HasPendingCleanup;
            _disposed = !pending;

            List<Exception> exceptions =
                _terminalShutdownFailures.Count > 0
                    ? new List<Exception>(_terminalShutdownFailures)
                    : null;

            if (scopeFailure != null)
            {
                AddException(ref exceptions, scopeFailure);
            }
            else if (pending)
            {
                AddException(
                    ref exceptions,
                    new InvalidOperationException(
                        $"Scene root '{name}' still owns service cleanup."));
            }

            if (exceptions != null)
            {
                throw new AggregateException(
                    $"One or more objects in scene root '{name}' " +
                    "failed during shutdown.",
                    exceptions);
            }

        }

        private static async UniTask<IServiceProvider>
            CreateSceneProviderAsync(
            IServiceProvider applicationProvider,
            UnitySceneServiceScope serviceScope,
            CancellationToken cancellationToken)
        {
            UnitySceneServiceRegistry registry =
                applicationProvider.GetRequiredService<
                    UnitySceneServiceRegistry>();

            IServiceProvider parentProvider =
                registry.CreateParentProvider(
                    applicationProvider);

            if (serviceScope == null)
            {
                return parentProvider;
            }

            return await serviceScope.InitializeAsync(
                parentProvider,
                registry,
                cancellationToken);
        }

        private UnitySceneServiceScope DiscoverServiceScope()
        {
            UnitySceneServiceScope[] scopes =
                transform.GetComponentsInChildren<
                    UnitySceneServiceScope>(
                        true);

            if (scopes.Length > 1)
            {
                throw new InvalidOperationException(
                    $"Scene root '{name}' contains more than one " +
                    $"{nameof(UnitySceneServiceScope)}.");
            }

            return scopes.Length == 1
                ? scopes[0]
                : null;
        }

        private void DisposeParticipantRange(
            int count,
            ref List<Exception> exceptions)
        {
            _participantsShutdown = true;
            for (int index = count - 1;
                 index >= 0;
                 index--)
            {
                try
                {
                    GetLifecycleParticipant(index).Dispose();
                }
                catch (Exception exception)
                {
                    AddException(
                        ref exceptions,
                        exception);
                }
            }

            _initialized = false;
        }

        private async UniTask ReleaseServiceScopeAsync(
            CancellationToken cancellationToken)
        {
            UnitySceneServiceScope scope =
                _serviceScope;

            if (scope != null)
            {
                try
                {
                    await scope.ShutdownAsync(cancellationToken);
                }
                finally
                {
                    if (!scope.HasPendingCleanup)
                    {
                        _serviceScope = null;
                    }
                }
            }
        }

        private void ValidateConfiguration(
            UnitySceneServiceScope serviceScope)
        {
            if (lifecycleParticipants == null)
            {
                throw new InvalidOperationException(
                    $"Scene root '{name}' lifecycle participant " +
                    "collection is null.");
            }

            ValidateServiceInstallers(serviceScope);

            HashSet<MonoBehaviour> uniqueParticipants =
                new HashSet<MonoBehaviour>();

            for (int index = 0;
                 index < lifecycleParticipants.Length;
                 index++)
            {
                MonoBehaviour participant =
                    lifecycleParticipants[index];

                if (participant == null)
                {
                    throw new InvalidOperationException(
                        $"Scene root '{name}' contains a null " +
                        $"lifecycle participant at index {index}.");
                }

                if (!(participant is IScopeLifecycleParticipant))
                {
                    throw new InvalidOperationException(
                        $"Scene root '{name}' lifecycle participant " +
                        $"'{participant.GetType().FullName}' must implement " +
                        $"{nameof(IScopeLifecycleParticipant)}.");
                }

                if (!uniqueParticipants.Add(participant))
                {
                    throw new InvalidOperationException(
                        $"Scene root '{name}' contains lifecycle participant " +
                        $"'{participant.name}' more than once.");
                }

                if (!participant.transform.IsChildOf(transform) &&
                    participant.gameObject != gameObject)
                {
                    throw new InvalidOperationException(
                        $"Lifecycle participant '{participant.name}' does " +
                        "not belong " +
                        $"to scene root '{name}'.");
                }
            }
        }

        private IScopeLifecycleParticipant GetLifecycleParticipant(
            int index)
        {
            return (IScopeLifecycleParticipant)
                lifecycleParticipants[index];
        }

        private void ValidateServiceInstallers(
            UnitySceneServiceScope serviceScope)
        {
            UnitySceneServiceInstaller[] installers =
                transform.GetComponentsInChildren<
                    UnitySceneServiceInstaller>(
                        true);

            if (installers.Length == 0)
            {
                return;
            }

            if (serviceScope == null)
            {
                throw new InvalidOperationException(
                    $"Scene root '{name}' contains service installers but " +
                    "does not contain a scene service scope.");
            }

            for (int index = 0;
                 index < installers.Length;
                 index++)
            {
                Transform installerTransform =
                    installers[index].transform;

                if (installerTransform != serviceScope.transform &&
                    !installerTransform.IsChildOf(
                        serviceScope.transform))
                {
                    throw new InvalidOperationException(
                        $"Scene service installer '{installers[index].GetType().FullName}' " +
                        $"must be placed under service scope '{serviceScope.name}'.");
                }
            }
        }

        private static void AddException(
            ref List<Exception> exceptions,
            Exception exception)
        {
            if (exceptions == null)
            {
                exceptions = new List<Exception>();
            }

            exceptions.Add(exception);
        }

        private static List<Exception> PrependException(
            Exception primaryException,
            List<Exception> secondaryExceptions)
        {
            List<Exception> result =
                new List<Exception>(
                    secondaryExceptions.Count + 1)
                {
                    primaryException
                };

            result.AddRange(secondaryExceptions);
            return result;
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
            {
                throw new ObjectDisposedException(name);
            }
        }
    }
}
