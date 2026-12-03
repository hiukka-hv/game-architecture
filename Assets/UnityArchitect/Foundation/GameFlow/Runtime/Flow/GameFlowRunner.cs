using System;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Unity.Profiling;
using UnityEngine;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Bootstrap;

namespace UnityArchitect.GameFlow
{
    [DisallowMultipleComponent]
    public sealed class GameFlowRunner :
        MonoBehaviour,
        IUnityApplicationStartConsumer
    {
        private IGameFlow _gameFlow;
        private bool _initialized;
        private Task _startupTask;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        private GameFlowDiagnostics _diagnostics;
        private ProfilerRecorder _mainThreadRecorder;
        private ProfilerRecorder _gcAllocatedRecorder;
        private bool _ownsMainThreadRecorder;
        private bool _ownsGcAllocatedRecorder;
        private bool _isSamplingPerformance;
        private bool _performanceStopRequested;
#endif

        public void Initialize(IServiceProvider serviceProvider)
        {
            if (serviceProvider == null)
            {
                throw new ArgumentNullException(nameof(serviceProvider));
            }

            if (_initialized)
            {
                return;
            }

            IGameFlow gameFlow =
                serviceProvider
                    .GetRequiredService<IGameFlow>();

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            GameFlowDiagnostics diagnostics = serviceProvider
                .GetRequiredService<GameFlowDiagnostics>();
#endif

            _gameFlow = gameFlow;

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            _diagnostics = diagnostics;
#endif

            _initialized = true;
        }

        public UniTask StartApplicationAsync(CancellationToken cancellationToken = default)
        {
            if (!_initialized)
            {
                throw new InvalidOperationException("Game flow runner must be initialized before startup.");
            }

            if (_startupTask == null)
            {
                TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
                _startupTask = completion.Task;

                // Publish before invoking the flow; the owner waits for execution to settle.
                CompleteStartupAsync(completion, cancellationToken).Forget(Debug.LogException);
                return AwaitStartupAsync(_startupTask);
            }

            return AwaitStartupAsync(_startupTask).AttachExternalCancellation(cancellationToken);
        }

        private async UniTask CompleteStartupAsync(TaskCompletionSource<bool> completion, CancellationToken cancellationToken)
        {
            try
            {
                await RunGameFlowAsync(cancellationToken);
                completion.TrySetResult(true);
            }
            catch (OperationCanceledException exception)
            {
                completion.TrySetCanceled(exception.CancellationToken);
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        }

        private static async UniTask AwaitStartupAsync(Task startupTask)
        {
            await startupTask;
        }

        private async UniTask RunGameFlowAsync(CancellationToken cancellationToken)
        {
            BeginPerformanceSampling();

            try
            {
                await _gameFlow.RunAsync(cancellationToken);
            }
            finally
            {
                RequestEndPerformanceSampling();
            }
        }

        private void LateUpdate()
        {
            CapturePerformanceFrame();

#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_performanceStopRequested)
            {
                EndPerformanceSampling();
            }
#endif
        }

        private void OnDestroy()
        {
            EndPerformanceSampling();
        }

        private void OnEnable()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (_startupTask != null &&
                !_startupTask.IsCompleted)
            {
                BeginPerformanceSampling();
            }
#endif
        }

        private void OnDisable()
        {
            EndPerformanceSampling();
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        private void BeginPerformanceSampling()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            EndPerformanceSampling();

            if (_diagnostics == null)
            {
                return;
            }

            if (!isActiveAndEnabled)
            {
                return;
            }

            _mainThreadRecorder = TryStartRecorder(ProfilerCategory.Internal, "Main Thread", out _ownsMainThreadRecorder);
            _gcAllocatedRecorder = TryStartRecorder(ProfilerCategory.Memory, "GC Allocated In Frame", out _ownsGcAllocatedRecorder);

            _performanceStopRequested = false;
            _isSamplingPerformance = true;
#endif
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        private void RequestEndPerformanceSampling()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            _performanceStopRequested = true;
#endif
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        private void CapturePerformanceFrame()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (!_isSamplingPerformance)
            {
                return;
            }

            GameFlowDiagnostics diagnostics = _diagnostics;
            if (diagnostics == null)
            {
                EndPerformanceSampling();
                return;
            }

            try
            {
                bool hasMainThreadSample = _ownsMainThreadRecorder && _mainThreadRecorder.Valid && _mainThreadRecorder.Count > 0;
                bool hasGcSample = _ownsGcAllocatedRecorder && _gcAllocatedRecorder.Valid && _gcAllocatedRecorder.Count > 0;
                diagnostics.SetTargetFrameRate(ResolveTargetFrameRate());
                diagnostics.RecordPerformanceFrame(
                    hasMainThreadSample,
                    hasMainThreadSample ? _mainThreadRecorder.LastValue : 0L,
                    hasGcSample,
                    hasGcSample ? _gcAllocatedRecorder.LastValue : 0L);
            }
            catch (Exception)
            {
                EndPerformanceSampling();
            }
#endif
        }

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        [System.Diagnostics.Conditional("DEVELOPMENT_BUILD")]
        private void EndPerformanceSampling()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            _performanceStopRequested = false;

            _isSamplingPerformance = false;
            DisposeRecorder(ref _mainThreadRecorder, ref _ownsMainThreadRecorder);
            DisposeRecorder(ref _gcAllocatedRecorder, ref _ownsGcAllocatedRecorder);
#endif
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // Mobile ignores vSyncCount and runs at 30 FPS without a target; on desktop vSync overrides the target.
        private static double ResolveTargetFrameRate()
        {
            double refreshRate = Screen.currentResolution.refreshRateRatio.value;
            bool isMobile = UnityEngine.Application.isMobilePlatform;

            if (!isMobile && QualitySettings.vSyncCount > 0 && refreshRate > 0d)
            {
                return refreshRate / QualitySettings.vSyncCount;
            }

            if (UnityEngine.Application.targetFrameRate > 0)
            {
                return UnityEngine.Application.targetFrameRate;
            }

            if (isMobile)
            {
                return 30d;
            }

            return refreshRate > 0d ? refreshRate : 60d;
        }

        private static ProfilerRecorder TryStartRecorder(ProfilerCategory category, string counterName, out bool owned)
        {
            owned = false;
            try
            {
                ProfilerRecorder recorder = ProfilerRecorder.StartNew(category, counterName, 1);
                owned = true;
                return recorder;
            }
            catch (Exception)
            {
                // Profiling is optional; an unavailable counter cannot prevent startup.
                return default;
            }
        }

        private static void DisposeRecorder(ref ProfilerRecorder recorder, ref bool owned)
        {
            if (!owned)
            {
                return;
            }

            ProfilerRecorder released = recorder;
            recorder = default;
            owned = false;
            try
            {
                released.Dispose();
            }
            catch (Exception)
            {
                // Release the other recorder even when this native handle fails.
            }
        }
#endif
    }
}
