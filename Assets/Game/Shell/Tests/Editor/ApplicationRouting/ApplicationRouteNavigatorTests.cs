using Game.Tests.Samples;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using Game.Loading;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Platforms.Unity.Transition;
using UnityArchitect.Systems.Input;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Scene;
using UnityArchitect.Systems.Time;
using UnityArchitect.Systems.UINavigation;

namespace Game.Tests.ApplicationRouting
{
    public sealed class ApplicationRouteNavigatorTests
    {
        private const string TransitionConfigPath =
            "Assets/Game/Shell/Shared/Configs/TransitionConfig.asset";
        private const string NavigationLoadingScenePath =
            "Assets/Game/Shell/Loading/Configs/NavigationLoadingScene.asset";

        private readonly List<UnityEngine.Object> _temporaryAssets =
            new List<UnityEngine.Object>();
        private ApplicationRouteNavigator _navigator;
        private RecordingLoadingFlow _loadingFlow;
        private RecordingTransitionService _transitionService;
        private RecordingGameClock _gameClock;
        private RecordingAssetMemory _assetMemory;
        private RecordingLogService _logService;
        private IUIPopupService _popups;
        private readonly List<IApplicationRouteContentLoader> _contentLoaders =
            new List<IApplicationRouteContentLoader>();

        [TearDown]
        public async Task TearDown()
        {
            if (_navigator != null)
            {
                await _navigator.ShutdownAsync();
                _navigator.Dispose();
                _navigator = null;
            }

            _transitionService = null;
            _popups = null;

            for (int index = _temporaryAssets.Count - 1;
                 index >= 0;
                 index--)
            {
                UnityEngine.Object.DestroyImmediate(
                    _temporaryAssets[index]);
            }

            _temporaryAssets.Clear();
            _contentLoaders.Clear();
        }

        [Test]
        public async Task Startup_EntersConfiguredInitialRoute()
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes =
                new RecordingSceneService(config.StartupLoadingScene.Id);
            _navigator = CreateNavigator(config, scenes);

            await _navigator.LoadInitialRouteAsync(null);
            await _navigator.PrepareInitialRouteAsync();
            await _navigator.EnterInitialRouteAsync();

            Assert.That(
                _navigator.CurrentRoute,
                Is.SameAs(config.InitialRoute));
            Assert.That(
                scenes.ActiveSceneId,
                Is.EqualTo(config.InitialRoute.Scene.Id));
            Assert.That(
                scenes.IsLoaded(config.StartupLoadingScene.Id),
                Is.False);
        }

        [Test]
        public async Task Startup_WhenInitialRouteEntryFails_KeepsCoverAndAllowsRetry()
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes =
                new RecordingSceneService(config.StartupLoadingScene.Id);
            _navigator = CreateNavigator(config, scenes);

            await _navigator.LoadInitialRouteAsync(null);
            await _navigator.PrepareInitialRouteAsync();
            scenes.SetActiveFailureSceneId = config.InitialRoute.Scene.Id;

            InvalidOperationException failure = null;
            try
            {
                await _navigator.EnterInitialRouteAsync();
            }
            catch (InvalidOperationException exception)
            {
                failure = exception;
            }

            Assert.That(failure, Is.Not.Null);
            Assert.That(_navigator.CurrentRoute, Is.Null);
            Assert.That(_transitionService.IsCovered, Is.True);
            Assert.That(_transitionService.SetRevealedImmediateCount, Is.Zero);
            Assert.That(
                scenes.IsLoaded(config.StartupLoadingScene.Id),
                Is.True);

            scenes.SetActiveFailureSceneId = null;
            await _navigator.EnterInitialRouteAsync();

            Assert.That(_navigator.CurrentRoute, Is.SameAs(config.InitialRoute));
            Assert.That(_transitionService.IsCovered, Is.False);
            Assert.That(
                scenes.IsLoaded(config.StartupLoadingScene.Id),
                Is.False);
        }

        [Test]
        public async Task Startup_WhenPreCancelled_DoesNotAdmitLoad()
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            _navigator = CreateNavigator(config, scenes);
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                source.Cancel();
                await AsyncAssert.CatchAsync<OperationCanceledException>(() => _navigator.LoadInitialRouteAsync(null, source.Token).AsTask());
                Assert.That(scenes.WasLoadRequested(config.InitialRoute.Scene.Id), Is.False);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Startup_WhenLoadFails_PreservesOnlyRetainedOwnership(bool retainScene)
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            InvalidOperationException failure = new InvalidOperationException("load failure");
            scenes.LoadFailure = failure;
            scenes.RetainFailedLoad = retainScene;
            _navigator = CreateNavigator(config, scenes);

            Assert.That(await AsyncAssert.ThrowsAsync<InvalidOperationException>(
                () => _navigator.LoadInitialRouteAsync(null).AsTask()), Is.SameAs(failure));
            scenes.LoadFailure = null;
            if (retainScene)
            {
                await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => _navigator.LoadInitialRouteAsync(null).AsTask());
                await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => _navigator.PrepareInitialRouteAsync().AsTask());
                Assert.That(scenes.LoadCount, Is.EqualTo(1));
                Assert.That(scenes.IsLoaded(config.InitialRoute.Scene.Id), Is.True);
            }
            else
            {
                await _navigator.LoadInitialRouteAsync(null);
                Assert.That(scenes.LoadCount, Is.EqualTo(2));
            }
        }

        [Test]
        public async Task Startup_WhenAppliesToCancels_DoesNotAdmitContributor()
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            RecordingContributor contributor = new RecordingContributor(config.InitialRoute);
            _navigator = CreateNavigator(config, scenes, contributor);
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                contributor.OnAppliesTo = source.Cancel;
                await _navigator.LoadInitialRouteAsync(null);
                await AsyncAssert.CatchAsync<OperationCanceledException>(() => _navigator.PrepareInitialRouteAsync(source.Token).AsTask());
                Assert.That(contributor.PrepareCount, Is.Zero);
                Assert.That(scenes.IsLoaded(config.InitialRoute.Scene.Id), Is.False);
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Startup_WhenContributorReturnsAfterCancellation_ReleasesLeaseBeforeNextAdmission(bool hasNext)
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            RecordingContributor contributor = new RecordingContributor(config.InitialRoute);
            RecordingContributor next = new RecordingContributor(config.InitialRoute);
            _navigator = CreateNavigator(config, scenes, hasNext ? new[] { contributor, next } : new[] { contributor });
            UniTaskCompletionSource<IApplicationRouteLease> completion = new UniTaskCompletionSource<IApplicationRouteLease>();
            RecordingLease lease = new RecordingLease();
            contributor.PrepareOverride = token => completion.Task;
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                await _navigator.LoadInitialRouteAsync(null);
                Task run = _navigator.PrepareInitialRouteAsync(source.Token).AsTask();
                try
                {
                    Assert.That(contributor.PrepareCount, Is.EqualTo(1));
                    source.Cancel();
                    Assert.That(run.IsCompleted, Is.False);
                    completion.TrySetResult(lease);
                    await AsyncAssert.CatchAsync<OperationCanceledException>(() => run);
                    Assert.That(lease.ReleaseCount, Is.EqualTo(1));
                    Assert.That(next.PrepareCount, Is.Zero);
                    Assert.That(scenes.IsLoaded(config.InitialRoute.Scene.Id), Is.False);
                }
                finally
                {
                    completion.TrySetResult(lease);
                    await ObserveStartupCompletionAsync(run);
                }
            }
        }

        [Test]
        public async Task Startup_WhenPrepareFails_RollsBackInReverseOrderAndAllowsRetry()
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            List<int> order = new List<int>();
            RecordingLease firstLease = new RecordingLease { OnRelease = () => order.Add(1) };
            RecordingLease secondLease = new RecordingLease { OnRelease = () => order.Add(2) };
            RecordingContributor first = new RecordingContributor(config.InitialRoute) { LeaseOverride = firstLease };
            RecordingContributor second = new RecordingContributor(config.InitialRoute) { LeaseOverride = secondLease };
            InvalidOperationException failure = new InvalidOperationException("prepare failure");
            RecordingContributor last = new RecordingContributor(config.InitialRoute) { PrepareException = failure };
            _navigator = CreateNavigator(config, scenes, first, second, last);

            await _navigator.LoadInitialRouteAsync(null);
            Assert.That(await AsyncAssert.ThrowsAsync<InvalidOperationException>(
                () => _navigator.PrepareInitialRouteAsync().AsTask()), Is.SameAs(failure));
            Assert.That(order, Is.EqualTo(new[] { 2, 1 }));
            Assert.That(scenes.IsLoaded(config.InitialRoute.Scene.Id), Is.False);

            first.LeaseOverride = null;
            second.LeaseOverride = null;
            last.PrepareException = null;
            await _navigator.PrepareInitialRouteAsync();
            await _navigator.EnterInitialRouteAsync();
            Assert.That(_navigator.CurrentRoute, Is.SameAs(config.InitialRoute));
            Assert.That(first.PrepareCount, Is.EqualTo(2));
        }

        [Test]
        public async Task Startup_WhenPrepareRollbackUnloadFails_PreservesPrimaryAndBlocksRetry()
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            InvalidOperationException primary = new InvalidOperationException("prepare failure");
            RecordingContributor contributor = new RecordingContributor(config.InitialRoute) { PrepareException = primary };
            _navigator = CreateNavigator(config, scenes, contributor);
            await _navigator.LoadInitialRouteAsync(null);
            scenes.UnloadFailureSceneId = config.InitialRoute.Scene.Id;

            AggregateException failure = await AsyncAssert.ThrowsAsync<AggregateException>(() => _navigator.PrepareInitialRouteAsync().AsTask());
            Assert.That(failure.InnerExceptions[0], Is.SameAs(primary));
            Assert.That(failure.InnerExceptions.Count, Is.EqualTo(2));
            await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => _navigator.PrepareInitialRouteAsync().AsTask());
            Assert.That(scenes.IsLoaded(config.InitialRoute.Scene.Id), Is.True);
            Assert.That(contributor.PrepareCount, Is.EqualTo(1));
            await AsyncAssert.ThrowsAsync<AggregateException>(() => _navigator.ShutdownAsync());
            _navigator.Dispose();
            _navigator = null;
        }

        [Test]
        public async Task Startup_WhenPreparedSceneLosesReadiness_DoesNotActivate()
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            _navigator = CreateNavigator(config, scenes);
            await _navigator.PrepareInitialRouteAsync();
            scenes.InvalidateReadiness(config.InitialRoute.Scene.Id);

            await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => _navigator.EnterInitialRouteAsync().AsTask());
            Assert.That(_navigator.CurrentRoute, Is.Null);
            Assert.That(scenes.SetActiveCount, Is.Zero);
            Assert.That(_transitionService.IsCovered, Is.True);
            Assert.That(scenes.IsLoaded(config.StartupLoadingScene.Id), Is.True);
        }

        [TestCase(false, false, true)]
        [TestCase(true, false, true)]
        [TestCase(true, true, false)]
        public async Task Startup_WhenLoadingOwnerIsNotReady_DoesNotActivate(bool loaded, bool initialized, bool entered)
        {
            ApplicationRoutingConfig config = LoadConfig();
            string loadingSceneId = config.StartupLoadingScene.Id;
            RecordingSceneService scenes = new RecordingSceneService(loadingSceneId);
            _navigator = CreateNavigator(config, scenes);
            await _navigator.PrepareInitialRouteAsync();
            if (!loaded)
            {
                await scenes.UnloadAsync(loadingSceneId);
            }
            else if (!initialized)
            {
                scenes.InvalidateReadiness(loadingSceneId);
            }
            else if (!entered)
            {
                await scenes.PrepareAsync(config.InitialRoute.Scene.Id, true);
            }

            InvalidOperationException failure = await AsyncAssert.ThrowsAsync<InvalidOperationException>(
                () => _navigator.EnterInitialRouteAsync().AsTask());
            Assert.That(failure.Message, Does.Contain("Startup loading scene"));
            Assert.That(_navigator.CurrentRoute, Is.Null);
            Assert.That(scenes.SetActiveCount, Is.Zero);
            Assert.That(_transitionService.IsCovered, Is.True);
        }

        [Test]
        public async Task Startup_EntersUnderTheLoadingScreenThenHidesItWithoutCover()
        {
            ApplicationRoutingConfig config = LoadConfig();
            string loadingSceneId = config.StartupLoadingScene.Id;
            RecordingSceneService scenes = new RecordingSceneService(loadingSceneId);
            _navigator = CreateNavigator(config, scenes);
            await _navigator.PrepareInitialRouteAsync();
            string activeAtHide = null;
            bool loadingLoadedAtHide = false;
            _loadingFlow.OnHide = () =>
            {
                activeAtHide = scenes.ActiveSceneId;
                loadingLoadedAtHide = scenes.IsLoaded(loadingSceneId);
            };

            await _navigator.EnterInitialRouteAsync();

            Assert.That(_navigator.CurrentRoute, Is.SameAs(config.InitialRoute));
            Assert.That(activeAtHide, Is.EqualTo(config.InitialRoute.Scene.Id), "The route is entered before the fade.");
            Assert.That(loadingLoadedAtHide, Is.True, "The loading scene unloads after its fade.");
            Assert.That(scenes.IsLoaded(loadingSceneId), Is.False);
            Assert.That(_transitionService.CoverDurations, Is.Empty);
            Assert.That(_transitionService.RevealDurations, Is.Empty);
        }

        [Test]
        public async Task Startup_WhenCancelledBeforeActivation_DoesNotActivate()
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            _navigator = CreateNavigator(config, scenes);
            await _navigator.PrepareInitialRouteAsync();
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                source.Cancel();
                await AsyncAssert.CatchAsync<OperationCanceledException>(() => _navigator.EnterInitialRouteAsync(source.Token).AsTask());
                Assert.That(_navigator.CurrentRoute, Is.Null);
                Assert.That(scenes.SetActiveCount, Is.Zero);
                Assert.That(scenes.IsLoaded(config.StartupLoadingScene.Id), Is.True);
                Assert.That(_loadingFlow.HideCount, Is.Zero);
            }
        }

        [Test]
        public async Task Startup_WhenActivationCommitsAfterCancellation_SettlesHandoffAndReportsCancellation()
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            _navigator = CreateNavigator(config, scenes);
            await _navigator.PrepareInitialRouteAsync();
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                scenes.OnActivated = source.Cancel;
                await AsyncAssert.CatchAsync<OperationCanceledException>(() => _navigator.EnterInitialRouteAsync(source.Token).AsTask());
                Assert.That(_navigator.CurrentRoute, Is.SameAs(config.InitialRoute));
                Assert.That(scenes.IsLoaded(config.StartupLoadingScene.Id), Is.False);
                Assert.That(_transitionService.IsCovered, Is.False);
                await _navigator.EnterInitialRouteAsync();
                Assert.That(scenes.SetActiveCount, Is.EqualTo(1));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Startup_WhenLoadingCleanupFails_RetainsCommitAndTerminalFailure(bool returnsWithoutRelease)
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            _navigator = CreateNavigator(config, scenes);
            await _navigator.PrepareInitialRouteAsync();
            if (returnsWithoutRelease)
            {
                scenes.UnloadWithoutReleaseSceneId = config.StartupLoadingScene.Id;
            }
            else
            {
                scenes.UnloadFailureSceneId = config.StartupLoadingScene.Id;
            }

            InvalidOperationException failure = await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => _navigator.EnterInitialRouteAsync().AsTask());
            Assert.That(_navigator.CurrentRoute, Is.SameAs(config.InitialRoute));
            Assert.That(_transitionService.IsCovered, Is.True);
            Assert.That(scenes.IsLoaded(config.StartupLoadingScene.Id), Is.True);
            Assert.That(await AsyncAssert.ThrowsAsync<InvalidOperationException>(
                () => _navigator.EnterInitialRouteAsync().AsTask()), Is.SameAs(failure));
            Assert.That(scenes.SetActiveCount, Is.EqualTo(1));
            await AsyncAssert.ThrowsAsync<AggregateException>(() => _navigator.ShutdownAsync());
            _navigator.Dispose();
            _navigator = null;
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Startup_WhenRevealFails_UsesFallbackOrRetainsBothFailures(bool recoveryFails)
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            _navigator = CreateNavigator(config, scenes);
            await _navigator.PrepareInitialRouteAsync();
            InvalidOperationException revealFailure = new InvalidOperationException("reveal failure");
            InvalidOperationException recoveryFailure = new InvalidOperationException("recovery failure");
            _transitionService.RevealFailure = revealFailure;
            _transitionService.ImmediateRevealFailure = recoveryFails ? recoveryFailure : null;
            // Startup left the transition covered, so the hand-off opens it.
            _transitionService.SetCoveredImmediate();

            if (recoveryFails)
            {
                AggregateException failure = await AsyncAssert.ThrowsAsync<AggregateException>(() => _navigator.EnterInitialRouteAsync().AsTask());
                Assert.That(failure.InnerExceptions, Is.EqualTo(new[] { revealFailure, recoveryFailure }));
                Assert.That(await AsyncAssert.ThrowsAsync<AggregateException>(
                    () => _navigator.EnterInitialRouteAsync().AsTask()), Is.SameAs(failure));
                Assert.That(_transitionService.IsCovered, Is.True);
            }
            else
            {
                await _navigator.EnterInitialRouteAsync();
                await _navigator.EnterInitialRouteAsync();
                Assert.That(_transitionService.IsCovered, Is.False);
            }

            Assert.That(_navigator.CurrentRoute, Is.SameAs(config.InitialRoute));
            Assert.That(scenes.SetActiveCount, Is.EqualTo(1));
            Assert.That(_transitionService.SetRevealedImmediateCount, Is.EqualTo(1));
        }

        private static async Task ObserveStartupCompletionAsync(Task task)
        {
            try
            {
                await task;
            }
            catch (Exception)
            {
                // Assertions own the expected outcome; cleanup only awaits settlement.
            }
        }

        [TestCase(false, false, false, 0)]
        [TestCase(true, true, false, 0)]
        [TestCase(true, false, true, 1)]
        [TestCase(true, false, false, 1)]
        public async Task NavigationTiming_OptionalLoggingDoesNotChangeOutcome(bool enabled, bool throwOnGate, bool throwOnLog, int expectedLogs)
        {
            ApplicationRoutingConfig config = LoadConfig();
            ApplicationRoute target = FindRoute(config, SampleRouting.RouteId);
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            _navigator = CreateNavigator(config, scenes);
            await EnterInitialRouteAsync(_navigator);

            _logService.Enabled = enabled;
            _logService.ThrowOnGate = throwOnGate;
            _logService.ThrowOnLog = throwOnLog;
            int gateBaseline = _logService.GateCalls;
            int logBaseline = _logService.LogCalls;

            await _navigator.NavigateAsync(target);

            Assert.That(_navigator.CurrentRoute, Is.SameAs(target));
            Assert.That(scenes.ActiveSceneId, Is.EqualTo(target.Scene.Id));
            Assert.That(_logService.GateCalls - gateBaseline, Is.EqualTo(1));
            Assert.That(_logService.LogCalls - logBaseline, Is.EqualTo(expectedLogs));
            if (expectedLogs > 0)
            {
                Assert.That(_logService.LastMessage, Does.Contain("[NavigationTiming]"));
                Assert.That(_logService.LastMessage, Does.Contain("outcome=completed"));
                Assert.That(_logService.LastMessage, Does.Contain("totalMs="));
            }
        }

        [Test]
        public async Task Navigate_ReleaseOnExit_ReleasesLeaseAndScene()
        {
            ApplicationRoutingConfig config = LoadConfig();
            ApplicationRoute sampleRoute = FindRoute(config, SampleRouting.RouteId);
            RecordingSceneService scenes =
                new RecordingSceneService(config.StartupLoadingScene.Id);
            RecordingContributor contributor =
                new RecordingContributor(sampleRoute);
            _navigator = CreateNavigator(
                config,
                scenes,
                contributor);
            await EnterInitialRouteAsync(_navigator);

            await _navigator.NavigateAsync(sampleRoute);

            Assert.That(_navigator.CurrentRoute, Is.SameAs(sampleRoute));
            Assert.That(
                scenes.IsLoaded(config.InitialRoute.Scene.Id),
                Is.False);
            Assert.That(contributor.PrepareCount, Is.EqualTo(1));
            Assert.That(contributor.LastLease.ReleaseCount, Is.Zero);
            Assert.That(_assetMemory.UnloadCount, Is.EqualTo(1));
            Assert.That(_assetMemory.EveryUnloadWasCovered, Is.True);

            await _navigator.NavigateAsync(config.InitialRoute);
            Assert.That(_assetMemory.UnloadCount, Is.EqualTo(2));

            Assert.That(
                _navigator.CurrentRoute,
                Is.SameAs(config.InitialRoute));
            Assert.That(contributor.LastLease.ReleaseCount, Is.EqualTo(1));
            Assert.That(
                scenes.IsLoaded(sampleRoute.Scene.Id),
                Is.False);
        }

        [Test]
        public async Task Navigate_LoadsContentBeforeTheSceneAndReleasesItAfterTheSceneUnloads()
        {
            ApplicationRoutingConfig config = LoadConfig();
            ApplicationRoute route = FindRoute(config, SampleRouting.RouteId);
            var scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            var contributor = new RecordingContributor(route);
            var loader = new RecordingContentLoader(route);
            _contentLoaders.Add(loader);
            _navigator = CreateNavigator(config, scenes, contributor);
            await EnterInitialRouteAsync(_navigator);
            bool sceneRequestedBeforeContent = true;
            loader.OnLoad = () => sceneRequestedBeforeContent = scenes.WasLoadRequested(route.Scene.Id);

            await _navigator.NavigateAsync(route);

            Assert.That(loader.LoadCount, Is.EqualTo(1));
            Assert.That(sceneRequestedBeforeContent, Is.False, "Content loads before the scene.");
            bool sceneLoadedAtRelease = true;
            int contributorReleasesAtContentRelease = -1;
            loader.LastLease.OnRelease = () =>
            {
                sceneLoadedAtRelease = scenes.IsLoaded(route.Scene.Id);
                contributorReleasesAtContentRelease = contributor.LastLease.ReleaseCount;
            };

            await _navigator.NavigateAsync(config.InitialRoute);

            Assert.That(loader.LastLease.ReleaseCount, Is.EqualTo(1));
            Assert.That(sceneLoadedAtRelease, Is.False, "Content is released after the scene unloads.");
            Assert.That(contributorReleasesAtContentRelease, Is.EqualTo(1), "Contributor leases go first.");
        }

        [Test]
        public async Task Navigate_WhenSceneLoadFails_ReleasesLoadedContentAndAllowsRetry()
        {
            ApplicationRoutingConfig config = LoadConfig();
            ApplicationRoute route = FindRoute(config, SampleRouting.RouteId);
            var scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            var loader = new RecordingContentLoader(route);
            _contentLoaders.Add(loader);
            _navigator = CreateNavigator(config, scenes);
            await EnterInitialRouteAsync(_navigator);
            // Fail the route scene itself, not the loading scene that may load first.
            loader.OnLoad = () => scenes.LoadFailure = new InvalidOperationException("scene load failed");
            // The source was released before the target load; recovery reloads it once the failure has passed.
            scenes.OnLoadFailed = () => scenes.LoadFailure = null;

            await AsyncAssert.ThrowsAsync<InvalidOperationException>(async () => await _navigator.NavigateAsync(route));

            Assert.That(loader.LastLease.ReleaseCount, Is.EqualTo(1));
            Assert.That(_navigator.HasPendingCleanup, Is.False);
            loader.OnLoad = null;
            scenes.LoadFailure = null;
            await _navigator.NavigateAsync(route);
            Assert.That(_navigator.CurrentRoute, Is.SameAs(route));
            Assert.That(loader.LoadCount, Is.EqualTo(2));
        }

        [Test]
        public async Task Navigate_WhenSceneUnloadFailsAfterLeaseRelease_BlocksReentry()
        {
            ApplicationRoutingConfig config = LoadConfig();
            ApplicationRoute route = FindRoute(config, SampleRouting.RouteId);
            var scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            var contributor = new RecordingContributor(route);
            _navigator = CreateNavigator(config, scenes, contributor);
            await EnterInitialRouteAsync(_navigator);
            await _navigator.NavigateAsync(route);

            scenes.UnloadFailureSceneId = route.Scene.Id;
            await _navigator.NavigateAsync(config.InitialRoute);

            Assert.That(_navigator.CurrentRoute, Is.SameAs(config.InitialRoute));
            Assert.That(scenes.IsLoaded(route.Scene.Id), Is.True);
            Assert.That(contributor.LastLease.ReleaseCount, Is.EqualTo(1));
            await AsyncAssert.ThrowsAsync<InvalidOperationException>(
                async () => await _navigator.NavigateAsync(route));
            Assert.That(contributor.PrepareCount, Is.EqualTo(1));
            Assert.That(contributor.LastLease.ReleaseCount, Is.EqualTo(1));
            Assert.That(_navigator.HasPendingCleanup, Is.False,
                "SceneService owns the remaining scene cleanup.");
            await AsyncAssert.ThrowsAsync<AggregateException>(() => _navigator.ShutdownAsync());
            _navigator.Dispose();
            _navigator = null;
        }

        // In a player build a bundle (for example the Menu scene) holds its own copy of a route asset that
        // the built-in Bootstrap scene registers; navigation must resolve the copy to the registered route.
        [Test]
        public async Task Navigate_WithBundleCopyOfRegisteredRoute_UsesRegisteredRoute()
        {
            ApplicationRoutingConfig config = LoadConfig();
            ApplicationRoute sampleRoute = FindRoute(config, SampleRouting.RouteId);
            ApplicationRoute bundleCopy = UnityEngine.Object.Instantiate(sampleRoute);
            try
            {
                RecordingSceneService scenes =
                    new RecordingSceneService(config.StartupLoadingScene.Id);
                RecordingContributor contributor =
                    new RecordingContributor(sampleRoute);
                _navigator = CreateNavigator(
                    config,
                    scenes,
                    contributor);
                await EnterInitialRouteAsync(_navigator);

                Assert.That(config.Contains(bundleCopy), Is.True);
                await _navigator.NavigateAsync(bundleCopy);

                Assert.That(_navigator.CurrentRoute, Is.SameAs(sampleRoute));
                Assert.That(contributor.PrepareCount, Is.EqualTo(1));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(bundleCopy);
            }
        }

        [Test]
        public async Task Navigate_WithoutLoadingOwner_CoversTargetPreparation()
        {
            ApplicationRoutingConfig projectConfig = LoadConfig();
            ApplicationRoute sampleRoute =
                FindRoute(projectConfig, SampleRouting.RouteId);
            GameScene navigationLoadingScene =
                AssetDatabase.LoadAssetAtPath<GameScene>(
                    NavigationLoadingScenePath);
            Assert.That(navigationLoadingScene, Is.Not.Null);
            ApplicationRoutingConfig config = CreateConfig(
                projectConfig.StartupLoadingScene,
                null,
                projectConfig.InitialRoute,
                projectConfig.InitialRoute,
                sampleRoute);
            RecordingSceneService scenes =
                new RecordingSceneService(config.StartupLoadingScene.Id);
            _navigator = CreateNavigator(config, scenes);
            await EnterInitialRouteAsync(_navigator);

            await _navigator.NavigateAsync(sampleRoute);

            Assert.That(_navigator.CurrentRoute, Is.SameAs(sampleRoute));
            Assert.That(
                scenes.WasLoadRequested(navigationLoadingScene.Id),
                Is.False);
            Assert.That(_loadingFlow.WaitUntilReadyCount, Is.Zero);
            Assert.That(_loadingFlow.ShowCount, Is.Zero);
            Assert.That(_loadingFlow.ReportProgressCount, Is.Zero);
            Assert.That(
                scenes.WasPreparedWhileCovered(sampleRoute.Scene.Id),
                Is.True);
            Assert.That(_transitionService.IsCovered, Is.False);
            Assert.That(_gameClock.AcquireCount, Is.EqualTo(1));
            Assert.That(_gameClock.IsPaused, Is.False);
        }

        [Test]
        public async Task Navigate_WithCustomTiming_CoversAndRevealsWithThePairsOwnTimes()
        {
            ApplicationRoutingConfig projectConfig = LoadConfig();
            ApplicationRoute sampleRoute = FindRoute(projectConfig, SampleRouting.RouteId);
            ApplicationRoutingConfig config = CreateConfig(projectConfig.StartupLoadingScene, null,
                projectConfig.InitialRoute, projectConfig.InitialRoute, sampleRoute);
            ApplicationRoutingConfigTests.SetOverride(config, projectConfig.InitialRoute, sampleRoute, null);
            ApplicationRoutingConfigTests.SetTiming(config, 0, 0.6f, 0f);
            _navigator = CreateNavigator(config, new RecordingSceneService(config.StartupLoadingScene.Id));
            await EnterInitialRouteAsync(_navigator);
            _transitionService.CoverDurations.Clear();
            _transitionService.RevealDurations.Clear();

            await _navigator.NavigateAsync(sampleRoute);
            await _navigator.NavigateAsync(projectConfig.InitialRoute);

            Assert.That(_transitionService.CoverDurations, Is.EqualTo(new[] { 0.6f, 0.25f }));
            Assert.That(_transitionService.RevealDurations, Is.EqualTo(new[] { 0f, 0.35f }),
                "the return trip has no override and keeps the Transition Config's times");
        }

        [Test]
        public async Task Navigate_WithoutLoadingOwner_WhenPreparationFails_RestoresSource()
        {
            ApplicationRoutingConfig projectConfig = LoadConfig();
            ApplicationRoute sampleRoute =
                FindRoute(projectConfig, SampleRouting.RouteId);
            ApplicationRoutingConfig config = CreateConfig(
                projectConfig.StartupLoadingScene,
                null,
                projectConfig.InitialRoute,
                projectConfig.InitialRoute,
                sampleRoute);
            RecordingSceneService scenes =
                new RecordingSceneService(config.StartupLoadingScene.Id);
            RecordingContributor contributor =
                new RecordingContributor(sampleRoute)
                {
                    PrepareException =
                        new InvalidOperationException("failed")
                };
            _navigator = CreateNavigator(
                config,
                scenes,
                contributor);
            await EnterInitialRouteAsync(_navigator);

            await AsyncAssert.ThrowsAsync<InvalidOperationException>(async () =>
                await _navigator.NavigateAsync(sampleRoute));

            Assert.That(
                scenes.WasPreparedWhileCovered(sampleRoute.Scene.Id),
                Is.True);
            Assert.That(
                _navigator.CurrentRoute,
                Is.SameAs(config.InitialRoute));
            Assert.That(
                scenes.ActiveSceneId,
                Is.EqualTo(config.InitialRoute.Scene.Id));
            Assert.That(
                scenes.IsLoaded(sampleRoute.Scene.Id),
                Is.False);
            Assert.That(_transitionService.IsCovered, Is.False);
        }

        [Test]
        public async Task Navigate_WithLoadingOwner_UsesAndReleasesScene()
        {
            ApplicationRoutingConfig projectConfig = LoadConfig();
            ApplicationRoute sampleRoute =
                FindRoute(projectConfig, SampleRouting.RouteId);
            GameScene navigationLoadingScene =
                AssetDatabase.LoadAssetAtPath<GameScene>(
                    NavigationLoadingScenePath);
            Assert.That(navigationLoadingScene, Is.Not.Null);
            ApplicationRoutingConfig config = CreateConfig(
                projectConfig.StartupLoadingScene,
                navigationLoadingScene,
                projectConfig.InitialRoute,
                projectConfig.InitialRoute,
                sampleRoute);
            SetProgressWeights(config, 50f, 30f, 20f);
            RecordingSceneService scenes =
                new RecordingSceneService(config.StartupLoadingScene.Id);
            _navigator = CreateNavigator(config, scenes);
            await EnterInitialRouteAsync(_navigator);

            await _navigator.NavigateAsync(sampleRoute);

            Assert.That(_navigator.CurrentRoute, Is.SameAs(sampleRoute));
            Assert.That(
                scenes.WasLoadRequested(navigationLoadingScene.Id),
                Is.True);
            Assert.That(
                scenes.IsLoaded(navigationLoadingScene.Id),
                Is.False);
            Assert.That(_loadingFlow.WaitUntilReadyCount, Is.EqualTo(1));
            Assert.That(_loadingFlow.ShowCount, Is.EqualTo(1));
            Assert.That(
                _loadingFlow.ReportProgressCount,
                Is.GreaterThanOrEqualTo(3));
            Assert.That(
                _loadingFlow.ReportedProgress,
                Is.EqualTo(new[] { 0f, 0.5f, 0.8f, 1f })
                    .Within(0.0001f));
        }

        [Test]
        public async Task Navigate_WithLoadingOwner_ReleasesSourceBeforeTargetLoadsAndNeverCovers()
        {
            ApplicationRoutingConfig projectConfig = LoadConfig();
            ApplicationRoute sampleRoute = FindRoute(projectConfig, SampleRouting.RouteId);
            GameScene loadingScene = AssetDatabase.LoadAssetAtPath<GameScene>(NavigationLoadingScenePath);
            ApplicationRoutingConfig config = CreateConfig(projectConfig.StartupLoadingScene, loadingScene,
                projectConfig.InitialRoute, projectConfig.InitialRoute, sampleRoute);
            var scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            var loader = new RecordingContentLoader(sampleRoute);
            _contentLoaders.Add(loader);
            _navigator = CreateNavigator(config, scenes);
            await EnterInitialRouteAsync(_navigator);
            int coversBefore = _transitionService.CoverDurations.Count;
            int hidesBefore = _loadingFlow.HideCount;
            bool sourceLoadedAtTargetLoad = true;
            bool shownAtTargetLoad = false;
            int assetUnloadsAtTargetLoad = -1;
            loader.OnLoad = () =>
            {
                sourceLoadedAtTargetLoad = scenes.IsLoaded(config.InitialRoute.Scene.Id);
                shownAtTargetLoad = _loadingFlow.IsShown;
                assetUnloadsAtTargetLoad = _assetMemory.UnloadCount;
            };
            string activeAtHide = null;
            bool loadingLoadedAtHide = false;
            _loadingFlow.OnHide = () =>
            {
                activeAtHide = scenes.ActiveSceneId;
                loadingLoadedAtHide = scenes.IsLoaded(loadingScene.Id);
            };

            await _navigator.NavigateAsync(sampleRoute);

            Assert.That(sourceLoadedAtTargetLoad, Is.False, "The source unloads before the target loads.");
            Assert.That(assetUnloadsAtTargetLoad, Is.EqualTo(1), "Released assets unload before the target loads.");
            Assert.That(shownAtTargetLoad, Is.True, "The loading screen covers the swap.");
            Assert.That(activeAtHide, Is.EqualTo(sampleRoute.Scene.Id), "The target is entered before the fade.");
            Assert.That(loadingLoadedAtHide, Is.True, "The loading scene unloads after its fade.");
            Assert.That(scenes.IsLoaded(loadingScene.Id), Is.False);
            Assert.That(_transitionService.CoverDurations.Count, Is.EqualTo(coversBefore), "No black cover.");
            Assert.That(_loadingFlow.HideCount, Is.EqualTo(hidesBefore + 1));
            Assert.That(_assetMemory.EveryUnloadWasCovered, Is.True);
        }

        // The button that starts a navigation lives in the source screen or a popup; releasing them cancels its token.
        [TestCase(false)]
        [TestCase(true)]
        public async Task Navigate_WithLoadingOwner_WhenCallerTokenDiesWithTheSource_StillEntersTarget(bool fromPopup)
        {
            ApplicationRoutingConfig projectConfig = LoadConfig();
            ApplicationRoute sampleRoute = FindRoute(projectConfig, SampleRouting.RouteId);
            GameScene loadingScene = AssetDatabase.LoadAssetAtPath<GameScene>(NavigationLoadingScenePath);
            ApplicationRoutingConfig config = CreateConfig(projectConfig.StartupLoadingScene, loadingScene,
                projectConfig.InitialRoute, projectConfig.InitialRoute, sampleRoute);
            var scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            var sourceContributor = new RecordingContributor(config.InitialRoute);
            var popups = new RecordingPopupService { Depth = 1 };
            _popups = popups;
            _navigator = CreateNavigator(config, scenes, sourceContributor);
            await EnterInitialRouteAsync(_navigator);
            using (var caller = new CancellationTokenSource())
            {
                if (fromPopup)
                {
                    popups.OnDismissAll = caller.Cancel;
                }
                else
                {
                    sourceContributor.LastLease.OnRelease = caller.Cancel;
                }

                await _navigator.NavigateAsync(sampleRoute, caller.Token);

                Assert.That(caller.IsCancellationRequested, Is.True);
            }

            Assert.That(_navigator.CurrentRoute, Is.SameAs(sampleRoute));
            Assert.That(scenes.ActiveSceneId, Is.EqualTo(sampleRoute.Scene.Id));
            Assert.That(scenes.IsLoaded(config.InitialRoute.Scene.Id), Is.False);
            Assert.That(scenes.IsLoaded(loadingScene.Id), Is.False);
        }

        [Test]
        public async Task Navigate_WithLoadingOwner_ClosesPopupsUnderTheLoadingScreen()
        {
            ApplicationRoutingConfig projectConfig = LoadConfig();
            ApplicationRoute sampleRoute = FindRoute(projectConfig, SampleRouting.RouteId);
            GameScene loadingScene = AssetDatabase.LoadAssetAtPath<GameScene>(NavigationLoadingScenePath);
            ApplicationRoutingConfig config = CreateConfig(projectConfig.StartupLoadingScene, loadingScene,
                projectConfig.InitialRoute, projectConfig.InitialRoute, sampleRoute);
            var scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            var popups = new RecordingPopupService { Depth = 1 };
            _popups = popups;
            _navigator = CreateNavigator(config, scenes);
            await EnterInitialRouteAsync(_navigator);
            bool shownAtDismiss = false;
            bool sourceLoadedAtDismiss = false;
            popups.OnDismissAll = () =>
            {
                shownAtDismiss = _loadingFlow.IsShown;
                sourceLoadedAtDismiss = scenes.IsLoaded(config.InitialRoute.Scene.Id);
            };

            await _navigator.NavigateAsync(sampleRoute);

            Assert.That(popups.DismissAllCount, Is.EqualTo(1));
            Assert.That(popups.LastClearQueue, Is.False, "Queued popups stay for the next screen.");
            Assert.That(shownAtDismiss, Is.True);
            Assert.That(sourceLoadedAtDismiss, Is.True, "Popups close before their screen unloads.");
        }

        [Test]
        public async Task Navigate_WhenContributorFails_RestoresSourceOwner()
        {
            ApplicationRoutingConfig projectConfig = LoadConfig();
            ApplicationRoute sampleRoute =
                FindRoute(projectConfig, SampleRouting.RouteId);
            GameScene navigationLoadingScene =
                AssetDatabase.LoadAssetAtPath<GameScene>(
                    NavigationLoadingScenePath);
            Assert.That(navigationLoadingScene, Is.Not.Null);
            ApplicationRoutingConfig config = CreateConfig(
                projectConfig.StartupLoadingScene,
                navigationLoadingScene,
                projectConfig.InitialRoute,
                projectConfig.InitialRoute,
                sampleRoute);
            RecordingSceneService scenes =
                new RecordingSceneService(config.StartupLoadingScene.Id);
            RecordingContributor contributor =
                new RecordingContributor(sampleRoute)
                {
                    PrepareException =
                        new InvalidOperationException("failed")
                };
            _navigator = CreateNavigator(
                config,
                scenes,
                contributor);
            await EnterInitialRouteAsync(_navigator);

            await AsyncAssert.ThrowsAsync<InvalidOperationException>(async () =>
                await _navigator.NavigateAsync(sampleRoute));

            Assert.That(
                _navigator.CurrentRoute,
                Is.SameAs(config.InitialRoute));
            Assert.That(
                scenes.ActiveSceneId,
                Is.EqualTo(config.InitialRoute.Scene.Id));
            Assert.That(
                scenes.IsLoaded(config.InitialRoute.Scene.Id),
                Is.True);
            Assert.That(
                scenes.IsLoaded(navigationLoadingScene.Id),
                Is.False);
            Assert.That(_loadingFlow.WaitUntilReadyCount, Is.EqualTo(1));
            Assert.That(_loadingFlow.ShowCount, Is.EqualTo(1));
            Assert.That(scenes.IsLoaded(sampleRoute.Scene.Id), Is.False);
        }

        [Test]
        public async Task Navigate_WhenSourceRecoveryFails_KeepsProtectiveOwner()
        {
            ApplicationRoutingConfig projectConfig = LoadConfig();
            ApplicationRoute sampleRoute =
                FindRoute(projectConfig, SampleRouting.RouteId);
            GameScene navigationLoadingScene =
                AssetDatabase.LoadAssetAtPath<GameScene>(
                    NavigationLoadingScenePath);
            ApplicationRoutingConfig config = CreateConfig(
                projectConfig.StartupLoadingScene,
                navigationLoadingScene,
                projectConfig.InitialRoute,
                projectConfig.InitialRoute,
                sampleRoute);
            RecordingSceneService scenes =
                new RecordingSceneService(config.StartupLoadingScene.Id);
            InvalidOperationException preparationFailure =
                new InvalidOperationException("preparation failed");
            RecordingContributor contributor =
                new RecordingContributor(sampleRoute)
                {
                    PrepareException = preparationFailure
                };
            _navigator = CreateNavigator(config, scenes, contributor);
            await EnterInitialRouteAsync(_navigator);
            scenes.SetActiveFailureSceneId =
                config.InitialRoute.Scene.Id;

            AggregateException caught = null;
            try
            {
                await _navigator.NavigateAsync(sampleRoute);
            }
            catch (AggregateException exception)
            {
                caught = exception;
            }

            Assert.That(caught, Is.Not.Null);
            Assert.That(
                caught.Flatten().InnerExceptions,
                Does.Contain(preparationFailure));
            Assert.That(_navigator.CurrentRoute, Is.Null);
            Assert.That(
                scenes.IsLoaded(navigationLoadingScene.Id),
                Is.True);
            Assert.That(
                scenes.ActiveSceneId,
                Is.EqualTo(navigationLoadingScene.Id));
            Assert.That(_transitionService.IsCovered, Is.True);
            Assert.That(scenes.IsLoaded(sampleRoute.Scene.Id), Is.False);
        }

        [Test]
        public async Task Navigate_RetainedSource_KeepsSceneUntilShutdown()
        {
            ApplicationRoutingConfig projectConfig = LoadConfig();
            ApplicationRoute projectSample =
                FindRoute(projectConfig, SampleRouting.RouteId);
            ApplicationRoute retainedMenu = CreateRoute(
                "retained-menu",
                projectConfig.InitialRoute.Scene,
                "ui.loading.return_menu",
                ApplicationRouteRetention.RetainUntilShutdown);
            ApplicationRoute gameplay = CreateRoute(
                "temporary-gameplay",
                projectSample.Scene,
                "ui.loading.enter_gameplay",
                ApplicationRouteRetention.ReleaseOnExit);
            ApplicationRoutingConfig config = CreateConfig(
                projectConfig.StartupLoadingScene,
                projectConfig.NavigationLoadingScene,
                retainedMenu,
                retainedMenu,
                gameplay);
            RecordingSceneService scenes =
                new RecordingSceneService(config.StartupLoadingScene.Id);
            _navigator = CreateNavigator(config, scenes);
            await EnterInitialRouteAsync(_navigator);

            await _navigator.NavigateAsync(gameplay);

            Assert.That(_navigator.CurrentRoute, Is.SameAs(gameplay));
            Assert.That(
                scenes.IsLoaded(retainedMenu.Scene.Id),
                Is.True);
            Assert.That(_assetMemory.UnloadCount, Is.Zero);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public async Task Shutdown_WhenCompleted_RejectsEveryRoutingEntryPoint(int entryPoint)
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            _navigator = CreateNavigator(config, scenes);
            await _navigator.ShutdownAsync();

            Func<Task>[] operations =
            {
                () => _navigator.LoadInitialRouteAsync(null).AsTask(),
                () => _navigator.PrepareInitialRouteAsync().AsTask(),
                () => _navigator.EnterInitialRouteAsync().AsTask(),
                () => _navigator.NavigateAsync(config.InitialRoute).AsTask(),
                () => _navigator.RestartAsync(token => UniTask.CompletedTask, token => UniTask.CompletedTask).AsTask(),
                () => _navigator.RetryRestartAsync().AsTask()
            };

            InvalidOperationException failure = await AsyncAssert.ThrowsAsync<InvalidOperationException>(operations[entryPoint]);
            Assert.That(failure.Message, Does.Contain("shutdown has started"));
            Assert.That(scenes.LoadCount, Is.Zero);
            Assert.That(scenes.SetActiveCount, Is.Zero);
        }

        [Test]
        public async Task PrepareForShutdownAsync_WhenActiveAndQueuedWorkExists_DrainsWithoutReleasingCommittedRoute()
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            RecordingLease lease = new RecordingLease();
            RecordingContributor contributor = new RecordingContributor(config.InitialRoute) { LeaseOverride = lease };
            _navigator = CreateNavigator(config, scenes, contributor);
            await _navigator.PrepareInitialRouteAsync();
            // Startup left the transition covered, so the hand-off opens it.
            _transitionService.SetCoveredImmediate();
            _transitionService.BlockNextReveal();
            Task active = _navigator.EnterInitialRouteAsync().AsTask();
            Task queued = null;
            Task preparation = null;
            try
            {
                await _transitionService.WaitUntilRevealBlockedAsync();
                queued = _navigator.LoadInitialRouteAsync(null).AsTask();
                preparation = _navigator.PrepareForShutdownAsync();
                Assert.That(_navigator.PrepareForShutdownAsync(), Is.SameAs(preparation));
                await AsyncAssert.CatchAsync<OperationCanceledException>(() => queued);
                Assert.That(preparation.IsCompleted, Is.False);
                Assert.That(lease.ReleaseCount, Is.Zero);
                await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => _navigator.NavigateAsync(config.InitialRoute).AsTask());

                _transitionService.CompleteBlockedReveal();
                await AsyncAssert.CatchAsync<OperationCanceledException>(() => active);
                await preparation;
                Assert.That(lease.ReleaseCount, Is.Zero);
                Assert.That(_navigator.CurrentRoute, Is.SameAs(config.InitialRoute));
                await _navigator.ShutdownAsync();
                Assert.That(lease.ReleaseCount, Is.EqualTo(1));
                Assert.That(_navigator.CurrentRoute, Is.Null);
            }
            finally
            {
                _transitionService.CompleteBlockedReveal();
                await ObserveStartupCompletionAsync(active);
                if (queued != null)
                {
                    await ObserveStartupCompletionAsync(queued);
                }

                if (preparation != null)
                {
                    await preparation;
                }
            }
        }

        [Test]
        public async Task PrepareForShutdownAsync_WhenIdle_ClosesAdmissionWithoutReleasingRoute()
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            RecordingLease lease = new RecordingLease();
            RecordingContributor contributor = new RecordingContributor(config.InitialRoute) { LeaseOverride = lease };
            _navigator = CreateNavigator(config, scenes, contributor);
            await _navigator.PrepareInitialRouteAsync();
            await _navigator.EnterInitialRouteAsync();

            Task preparation = _navigator.PrepareForShutdownAsync();
            await preparation;
            Assert.That(_navigator.PrepareForShutdownAsync(), Is.SameAs(preparation));
            Assert.That(lease.ReleaseCount, Is.Zero);
            Assert.That(_navigator.CurrentRoute, Is.SameAs(config.InitialRoute));
            await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => _navigator.RestartAsync(
                token => UniTask.CompletedTask, token => UniTask.CompletedTask).AsTask());

            await _navigator.ShutdownAsync();
            Assert.That(lease.ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Shutdown_WhenActiveAndQueuedOperationsExist_WaitsForAllSettlements()
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            RecordingContributor contributor = new RecordingContributor(config.InitialRoute);
            RecordingLease lease = new RecordingLease();
            UniTaskCompletionSource<IApplicationRouteLease> release = new UniTaskCompletionSource<IApplicationRouteLease>();
            contributor.PrepareOverride = token => release.Task;
            _navigator = CreateNavigator(config, scenes, contributor);
            await _navigator.LoadInitialRouteAsync(null);

            Task active = _navigator.PrepareInitialRouteAsync().AsTask();
            Task queued = _navigator.LoadInitialRouteAsync(null).AsTask();
            Task shutdown = null;
            try
            {
                Assert.That(active.IsCompleted, Is.False);
                Assert.That(queued.IsCompleted, Is.False);
                shutdown = _navigator.ShutdownAsync();
                await AsyncAssert.CatchAsync<OperationCanceledException>(() => queued);
                Assert.That(shutdown.IsCompleted, Is.False);
                InvalidOperationException disposal = Assert.Throws<InvalidOperationException>(() => _navigator.Dispose());
                Assert.That(disposal.Message, Does.Contain("still settling"));
                Assert.That(lease.ReleaseCount, Is.Zero);
                await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => _navigator.EnterInitialRouteAsync().AsTask());

                release.TrySetResult(lease);
                await AsyncAssert.CatchAsync<OperationCanceledException>(() => active);
                await shutdown;
                Assert.That(lease.ReleaseCount, Is.EqualTo(1));
                Assert.That(_navigator.CurrentRoute, Is.Null);
            }
            finally
            {
                release.TrySetResult(lease);
                await ObserveStartupCompletionAsync(active);
                await ObserveStartupCompletionAsync(queued);
                if (shutdown != null)
                {
                    await shutdown;
                }
            }
        }

        [Test]
        public async Task Startup_WhenHandoffFails_BlocksNavigationAndRestart()
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            _navigator = CreateNavigator(config, scenes);
            await _navigator.PrepareInitialRouteAsync();
            _transitionService.RevealFailure = new InvalidOperationException("reveal failed");
            _transitionService.ImmediateRevealFailure = new InvalidOperationException("recovery failed");
            // Startup left the transition covered, so the hand-off opens it.
            _transitionService.SetCoveredImmediate();

            AggregateException failure = await AsyncAssert.ThrowsAsync<AggregateException>(() => _navigator.EnterInitialRouteAsync().AsTask());
            Assert.That(await AsyncAssert.ThrowsAsync<AggregateException>(
                () => _navigator.NavigateAsync(config.InitialRoute).AsTask()), Is.SameAs(failure));
            Assert.That(await AsyncAssert.ThrowsAsync<AggregateException>(
                () => _navigator.RestartAsync(token => UniTask.CompletedTask, token => UniTask.CompletedTask).AsTask()), Is.SameAs(failure));
            Assert.That(scenes.SetActiveCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Shutdown_WhenInitialRevealPending_CancelsVisualAndWaitsForSettlement()
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            _navigator = CreateNavigator(config, scenes);
            await _navigator.PrepareInitialRouteAsync();
            // Startup left the transition covered, so the hand-off opens it.
            _transitionService.SetCoveredImmediate();
            _transitionService.BlockNextReveal();
            Task enter = _navigator.EnterInitialRouteAsync().AsTask();
            Task shutdown = null;
            try
            {
                await _transitionService.WaitUntilRevealBlockedAsync();
                shutdown = _navigator.ShutdownAsync();
                Assert.That(_transitionService.LastRevealToken.IsCancellationRequested, Is.True);
                Assert.That(shutdown.IsCompleted, Is.False);
                Assert.That(_navigator.CurrentRoute, Is.SameAs(config.InitialRoute));
                await AsyncAssert.ThrowsAsync<InvalidOperationException>(() => _navigator.NavigateAsync(config.InitialRoute).AsTask());
                _transitionService.CompleteBlockedReveal();
                await AsyncAssert.CatchAsync<OperationCanceledException>(() => enter);
                await shutdown;
                Assert.That(_transitionService.SetRevealedImmediateCount, Is.Zero);
                Assert.That(_navigator.CurrentRoute, Is.Null);
            }
            finally
            {
                _transitionService.CompleteBlockedReveal();
                await ObserveStartupCompletionAsync(enter);
                if (shutdown != null)
                {
                    await shutdown;
                }
            }
        }

        [Test]
        public async Task Shutdown_DuringReveal_SkipsDestroyedVisualRollback()
        {
            ApplicationRoutingConfig projectConfig = LoadConfig();
            ApplicationRoute sampleRoute =
                FindRoute(projectConfig, SampleRouting.RouteId);
            ApplicationRoutingConfig config = CreateConfig(
                projectConfig.StartupLoadingScene,
                null,
                projectConfig.InitialRoute,
                projectConfig.InitialRoute,
                sampleRoute);
            RecordingSceneService scenes =
                new RecordingSceneService(config.StartupLoadingScene.Id);
            _navigator = CreateNavigator(config, scenes);
            await EnterInitialRouteAsync(_navigator);
            _transitionService.BlockNextReveal();

            Task navigationTask = _navigator.NavigateAsync(sampleRoute)
                .AsTask();
            await _transitionService.WaitUntilRevealBlockedAsync();
            Task shutdownTask = _navigator.ShutdownAsync();
            Assert.That(_transitionService.LastRevealToken.IsCancellationRequested, Is.True);
            Assert.That(shutdownTask.IsCompleted, Is.False);
            _transitionService.FailBlockedReveal(
                new MissingReferenceException("destroyed CanvasGroup"));

            await navigationTask;
            await shutdownTask;

            Assert.That(
                _transitionService.SetRevealedImmediateCount,
                Is.Zero);
            Assert.That(_navigator.CurrentRoute, Is.Null);
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Shutdown_WhenLeaseReleaseFails_ContinuesAndRetainsFailure(bool exitFirst)
        {
            ApplicationRoutingConfig config = LoadConfig();
            ApplicationRoute gameplay = FindRoute(config, SampleRouting.RouteId);
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            RecordingContributor first = new RecordingContributor(gameplay);
            RecordingContributor second = new RecordingContributor(gameplay);
            _navigator = CreateNavigator(config, scenes, first, second);
            await EnterInitialRouteAsync(_navigator);
            await _navigator.NavigateAsync(gameplay);
            InvalidOperationException failure = new InvalidOperationException("lease cleanup failed");
            second.LastLease.ReleaseException = failure;

            if (exitFirst)
            {
                await _navigator.NavigateAsync(config.InitialRoute);
            }

            Task shutdown = _navigator.ShutdownAsync();
            AggregateException result = await AsyncAssert.ThrowsAsync<AggregateException>(async () => await shutdown.ConfigureAwait(false));
            Assert.That(result.Flatten().InnerExceptions, Does.Contain(failure));
            Assert.That(first.LastLease.ReleaseCount, Is.EqualTo(1));
            Assert.That(second.LastLease.ReleaseCount, Is.EqualTo(1));
            Assert.That(_navigator.CurrentRoute, Is.Null);
            Assert.That(_navigator.IsNavigating, Is.False);
            await AsyncAssert.ThrowsAsync<AggregateException>(async () => await _navigator.ShutdownAsync().ConfigureAwait(false));
            Assert.That(first.LastLease.ReleaseCount, Is.EqualTo(1));
            Assert.That(second.LastLease.ReleaseCount, Is.EqualTo(1));
            _navigator.Dispose();
            _navigator = null;
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Navigate_WhenLeaseRemainsPending_RetainsSceneAndBlocksReentry(
            bool returnsWithoutFailure)
        {
            ApplicationRoutingConfig config = LoadConfig();
            ApplicationRoute route = FindRoute(config, SampleRouting.RouteId);
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            PendingLease pending = new PendingLease { ReturnsWithoutFailure = returnsWithoutFailure };
            RecordingContributor first = new RecordingContributor(route);
            RecordingContributor second = new RecordingContributor(route) { LeaseOverride = pending };
            RecordingContributor last = new RecordingContributor(route);
            _navigator = CreateNavigator(config, scenes, first, second, last);
            try
            {
                await EnterInitialRouteAsync(_navigator);
                await _navigator.NavigateAsync(route);
                await _navigator.NavigateAsync(config.InitialRoute);

                Assert.That(_navigator.HasPendingCleanup, Is.True);
                Assert.That(scenes.IsLoaded(route.Scene.Id), Is.True);
                Assert.That(first.LastLease.ReleaseCount, Is.Zero);
                Assert.That(pending.ReleaseCount, Is.EqualTo(1));
                Assert.That(last.LastLease.ReleaseCount, Is.EqualTo(1));
                Assert.That(() => _navigator.Dispose(), Throws.InvalidOperationException);
                await AsyncAssert.ThrowsAsync<InvalidOperationException>(
                    async () => await _navigator.NavigateAsync(route));
                Assert.That(second.PrepareCount, Is.EqualTo(1));
                Assert.That(pending.ReleaseCount, Is.EqualTo(1));

                pending.CanComplete = true;
                await _navigator.ShutdownAsync();
                await _navigator.ShutdownAsync();
                Assert.That(_navigator.HasPendingCleanup, Is.False);
                Assert.That(first.LastLease.ReleaseCount, Is.EqualTo(1));
                Assert.That(pending.ReleaseCount, Is.EqualTo(2));
                Assert.That(last.LastLease.ReleaseCount, Is.EqualTo(1));
            }
            finally
            {
                pending.CanComplete = true;
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Prepare_WhenRollbackRetainsLease_DoesNotRetryWithinNavigation(
            bool initialRoute)
        {
            ApplicationRoutingConfig config = LoadConfig();
            ApplicationRoute route = initialRoute ? config.InitialRoute : FindRoute(config, SampleRouting.RouteId);
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            PendingLease pending = new PendingLease();
            RecordingContributor first = new RecordingContributor(route) { LeaseOverride = pending };
            RecordingContributor failing = new RecordingContributor(route)
            {
                PrepareException = new InvalidOperationException("prepare failed")
            };
            _navigator = CreateNavigator(config, scenes, first, failing);
            try
            {
                if (initialRoute)
                {
                    await _navigator.LoadInitialRouteAsync(null);
                    await AsyncAssert.ThrowsAsync<AggregateException>(
                        async () => await _navigator.PrepareInitialRouteAsync());
                    await AsyncAssert.ThrowsAsync<InvalidOperationException>(
                        async () => await _navigator.PrepareInitialRouteAsync());
                    await AsyncAssert.ThrowsAsync<InvalidOperationException>(
                        async () => await _navigator.LoadInitialRouteAsync(null));
                    await AsyncAssert.ThrowsAsync<InvalidOperationException>(
                        async () => await _navigator.EnterInitialRouteAsync());
                }
                else
                {
                    await EnterInitialRouteAsync(_navigator);
                    await AsyncAssert.ThrowsAsync<AggregateException>(
                        async () => await _navigator.NavigateAsync(route));
                    Assert.That(_navigator.CurrentRoute, Is.SameAs(config.InitialRoute));
                }

                Assert.That(pending.ReleaseCount, Is.EqualTo(1));
                Assert.That(first.PrepareCount, Is.EqualTo(1));
                Assert.That(scenes.IsLoaded(route.Scene.Id), Is.True);
                Assert.That(_navigator.HasPendingCleanup, Is.True);
                pending.CanComplete = true;
                await _navigator.ShutdownAsync();
                Assert.That(_navigator.HasPendingCleanup, Is.False);
                Assert.That(pending.ReleaseCount, Is.EqualTo(2));
            }
            finally
            {
                pending.CanComplete = true;
            }
        }

        [Test]
        public async Task Shutdown_WhenRouteLeaseIsPending_PreservesApplicationDependencies()
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            PendingLease pending = new PendingLease();
            RecordingContributor contributor = new RecordingContributor(config.InitialRoute)
            {
                LeaseOverride = pending
            };
            _navigator = CreateNavigator(config, scenes, contributor);
            await EnterInitialRouteAsync(_navigator);
            RecordingShutdownDependency dependency = new RecordingShutdownDependency();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingletonToCollection<IApplicationShutdownHandler>(dependency);
            builder.Services.AddSingletonToCollection<IApplicationShutdownHandler>(_navigator);
            IApplication application = builder.Build();
            try
            {
                await AsyncAssert.ThrowsAsync<AggregateException>(async () => await application.ShutdownAsync().ConfigureAwait(false));
                Assert.That(dependency.ShutdownCount, Is.Zero);
                Assert.That(_navigator.HasPendingCleanup, Is.True);
                Assert.That(() => application.Dispose(), Throws.InvalidOperationException);
                pending.CanComplete = true;
                await application.ShutdownAsync();
                await application.ShutdownAsync();
                Assert.That(dependency.ShutdownCount, Is.EqualTo(1));
                Assert.That(pending.ReleaseCount, Is.EqualTo(2));
                Assert.That(((IShutdownCleanupState)application).HasPendingCleanup, Is.False);
            }
            finally
            {
                pending.CanComplete = true;
                await application.ShutdownAsync();
                application.Dispose();
                _navigator.Dispose();
                _navigator = null;
            }
        }

        [Test]
        public async Task Shutdown_WhenPendingAndTerminalFailuresCoexist_RetriesOnlyPending()
        {
            ApplicationRoutingConfig config = LoadConfig();
            PendingLease pending = new PendingLease();
            RecordingContributor first = new RecordingContributor(config.InitialRoute)
            {
                LeaseOverride = pending
            };
            RecordingContributor last = new RecordingContributor(config.InitialRoute);
            _navigator = CreateNavigator(
                config, new RecordingSceneService(config.StartupLoadingScene.Id), first, last);
            await EnterInitialRouteAsync(_navigator);
            InvalidOperationException terminal = new InvalidOperationException("terminal release");
            last.LastLease.ReleaseException = terminal;
            try
            {
                AggregateException initial = await AsyncAssert.ThrowsAsync<AggregateException>(
                    async () => await _navigator.ShutdownAsync().ConfigureAwait(false));
                Assert.That(initial.InnerExceptions.Count, Is.EqualTo(2));
                Assert.That(initial.InnerExceptions, Does.Contain(terminal));
                pending.CanComplete = true;
                AggregateException retried = await AsyncAssert.ThrowsAsync<AggregateException>(
                    async () => await _navigator.ShutdownAsync().ConfigureAwait(false));
                Assert.That(retried.InnerExceptions, Is.EqualTo(new[] { terminal }));
                Assert.That(_navigator.HasPendingCleanup, Is.False);
                AggregateException repeated = await AsyncAssert.ThrowsAsync<AggregateException>(
                    async () => await _navigator.ShutdownAsync().ConfigureAwait(false));
                Assert.That(repeated, Is.SameAs(retried));
                Assert.That(last.LastLease.ReleaseCount, Is.EqualTo(1));
                Assert.That(pending.ReleaseCount, Is.EqualTo(2));
            }
            finally
            {
                pending.CanComplete = true;
                try
                {
                    await _navigator.ShutdownAsync();
                }
                catch (AggregateException)
                {
                }

                _navigator.Dispose();
                _navigator = null;
            }
        }

        [Test]
        public async Task Shutdown_WhenRetryWaitIsCanceled_RetainsSharedLeaseAttempt()
        {
            ApplicationRoutingConfig config = LoadConfig();
            PendingLease pending = new PendingLease();
            RecordingContributor contributor = new RecordingContributor(config.InitialRoute)
            {
                LeaseOverride = pending
            };
            _navigator = CreateNavigator(
                config, new RecordingSceneService(config.StartupLoadingScene.Id), contributor);
            await EnterInitialRouteAsync(_navigator);
            TaskCompletionSource<bool> release = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            try
            {
                await AsyncAssert.ThrowsAsync<AggregateException>(async () => await _navigator.ShutdownAsync().ConfigureAwait(false));
                pending.CanComplete = true;
                pending.Completion = release.Task;
                using (CancellationTokenSource cancellation = new CancellationTokenSource())
                {
                    Task waiting = _navigator.ShutdownAsync(cancellation.Token);
                    Task shared = _navigator.ShutdownAsync();
                    cancellation.Cancel();
                    OperationCanceledException canceled = null;
                    try
                    {
                        await waiting;
                    }
                    catch (OperationCanceledException exception)
                    {
                        canceled = exception;
                    }

                    Assert.That(canceled, Is.Not.Null);
                    Assert.That(shared.IsCompleted, Is.False);
                    Assert.That(pending.ReleaseCount, Is.EqualTo(2));
                    Assert.That(pending.ReceivedToken.CanBeCanceled, Is.False);
                    Assert.That(() => _navigator.Dispose(), Throws.InvalidOperationException);
                    release.TrySetResult(true);
                    await shared;
                    Assert.That(_navigator.HasPendingCleanup, Is.False);
                }
            }
            finally
            {
                pending.CanComplete = true;
                release.TrySetResult(true);
                await _navigator.ShutdownAsync();
            }
        }

        private static async Task EnterInitialRouteAsync(
            ApplicationRouteNavigator navigator)
        {
            await navigator.LoadInitialRouteAsync(null);
            await navigator.PrepareInitialRouteAsync();
            await navigator.EnterInitialRouteAsync();
        }

        private static ApplicationRoutingConfig LoadConfig()
        {
            return SampleRouting.Load();
        }

        private static ApplicationRoute FindRoute(
            ApplicationRoutingConfig config,
            string routeId)
        {
            IReadOnlyList<ApplicationRoute> routes = config.GetRoutes();
            for (int index = 0; index < routes.Count; index++)
            {
                if (routes[index].Id == routeId)
                {
                    return routes[index];
                }
            }

            Assert.Fail($"Missing application route '{routeId}'.");
            return null;
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Navigate_WithCustomPair_UsesAndReleasesSelectedOwner(bool failPreparation)
        {
            ApplicationRoutingConfig config = ApplicationRoutingConfigTests.CloneWithoutOverrides(LoadConfig());
            _temporaryAssets.Add(config);
            GameScene custom = UnityEngine.Object.Instantiate(config.NavigationLoadingScene);
            _temporaryAssets.Add(custom);
            using (SerializedObject serialized = new SerializedObject(custom))
            {
                serialized.FindProperty("id").stringValue = "custom-navigation";
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            ApplicationRoute target = FindRoute(config, SampleRouting.RouteId);
            ApplicationRoutingConfigTests.SetOverride(config, config.InitialRoute, target,
                custom);
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            RecordingContributor contributor = new RecordingContributor(target);
            if (failPreparation)
            {
                contributor.PrepareException = new InvalidOperationException("expected route preparation failure");
            }
            _navigator = CreateNavigator(config, scenes, contributor);
            await EnterInitialRouteAsync(_navigator);
            if (failPreparation)
            {
                await AsyncAssert.ThrowsAsync<InvalidOperationException>(async () => await _navigator.NavigateAsync(target));
            }
            else
            {
                await _navigator.NavigateAsync(target);
            }
            Assert.That(scenes.WasLoadRequested(custom.Id), Is.True);
            Assert.That(scenes.WasLoadRequested(config.NavigationLoadingScene.Id), Is.False);
            Assert.That(scenes.IsLoaded(custom.Id), Is.False);
            Assert.That(_navigator.CurrentRoute, Is.SameAs(failPreparation ? config.InitialRoute : target));
            Assert.That(_transitionService.IsCovered, Is.False);
        }

        [Test]
        public async Task Navigate_WithTransitionOnlyPair_ReturnTripUsesDefaultLoading()
        {
            ApplicationRoutingConfig config = ApplicationRoutingConfigTests.CloneWithoutOverrides(LoadConfig());
            _temporaryAssets.Add(config);
            ApplicationRoute target = FindRoute(config, SampleRouting.RouteId);
            ApplicationRoutingConfigTests.SetOverride(config, config.InitialRoute, target,
                null);
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            _navigator = CreateNavigator(config, scenes);
            await EnterInitialRouteAsync(_navigator);
            await _navigator.NavigateAsync(target);
            Assert.That(scenes.WasLoadRequested(config.NavigationLoadingScene.Id), Is.False);
            Assert.That(scenes.WasPreparedWhileCovered(target.Scene.Id), Is.True);
            await _navigator.NavigateAsync(config.InitialRoute);
            Assert.That(scenes.WasLoadRequested(config.NavigationLoadingScene.Id), Is.True);
            Assert.That(scenes.IsLoaded(config.NavigationLoadingScene.Id), Is.False);
        }

        [Test]
        public async Task RestartAsync_WhenAlreadyOnInitialRoute_ReleasesAndPreparesItAgain()
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            RecordingContributor contributor = new RecordingContributor(config.InitialRoute);
            _navigator = CreateNavigator(config, scenes, contributor);
            await EnterInitialRouteAsync(_navigator);
            RecordingLease oldLease = contributor.LastLease;
            scenes.FailIfAlreadyActive = true;
            bool replaced = false;
            await _navigator.RestartAsync(token =>
            {
                Assert.That(scenes.IsLoaded(config.InitialRoute.Scene.Id), Is.True);
                Assert.That(_loadingFlow.ShowCount, Is.GreaterThan(0));
                Assert.That(_gameClock.IsPaused, Is.True);
                return UniTask.CompletedTask;
            }, token =>
            {
                Assert.That(scenes.IsLoaded(config.InitialRoute.Scene.Id), Is.False);
                Assert.That(oldLease.ReleaseCount, Is.EqualTo(1));
                replaced = true;
                return UniTask.CompletedTask;
            });
            Assert.That(replaced, Is.True);
            Assert.That(contributor.PrepareCount, Is.EqualTo(2));
            Assert.That(_navigator.CurrentRoute, Is.SameAs(config.InitialRoute));
            Assert.That(_navigator.IsRestartPending, Is.False);
            Assert.That(_navigator.IsNavigating, Is.False);
            Assert.That(_transitionService.IsCovered, Is.False);
            Assert.That(_gameClock.IsPaused, Is.False);
        }

        [Test]
        public async Task RestartAsync_WhenInitialRouteDiffersAndRoutesAreRetained_UsesConfigAndReleasesEveryRoute()
        {
            ApplicationRoutingConfig authored = LoadConfig();
            ApplicationRoute first = CreateRoute("custom-start", authored.InitialRoute.Scene,
                authored.InitialRoute.LoadingMessageKey, ApplicationRouteRetention.RetainUntilShutdown);
            ApplicationRoute other = CreateRoute("custom-other", FindRoute(authored, SampleRouting.RouteId).Scene,
                authored.InitialRoute.LoadingMessageKey, ApplicationRouteRetention.RetainUntilShutdown);
            ApplicationRoutingConfig config = CreateConfig(authored.StartupLoadingScene, null, first, first, other);
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            RecordingContributor firstContributor = new RecordingContributor(first);
            RecordingContributor otherContributor = new RecordingContributor(other);
            _navigator = CreateNavigator(config, scenes, firstContributor, otherContributor);
            await EnterInitialRouteAsync(_navigator);
            await _navigator.NavigateAsync(other);
            Assert.That(scenes.IsLoaded(first.Scene.Id), Is.True);
            RecordingLease firstLease = firstContributor.LastLease;
            RecordingLease otherLease = otherContributor.LastLease;
            await _navigator.RestartAsync(token => UniTask.CompletedTask, token =>
            {
                Assert.That(scenes.IsLoaded(first.Scene.Id), Is.False);
                Assert.That(scenes.IsLoaded(other.Scene.Id), Is.False);
                return UniTask.CompletedTask;
            });
            Assert.That(_navigator.CurrentRoute, Is.SameAs(first));
            Assert.That(firstLease.ReleaseCount, Is.EqualTo(1));
            Assert.That(otherLease.ReleaseCount, Is.EqualTo(1));
            Assert.That(scenes.WasLoadRequested(config.StartupLoadingScene.Id), Is.True);
        }

        [Test]
        public async Task RestartAsync_WhenPreparationFails_KeepsOldRouteAndDoesNotReplace()
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            RecordingContributor contributor = new RecordingContributor(config.InitialRoute);
            _navigator = CreateNavigator(config, scenes, contributor);
            await EnterInitialRouteAsync(_navigator);
            bool replaced = false;
            try
            {
                await _navigator.RestartAsync(
                    token => UniTask.FromException(new InvalidOperationException("Expected preparation failure.")),
                    token => { replaced = true; return UniTask.CompletedTask; });
                Assert.Fail("Preparation must fail.");
            }
            catch (InvalidOperationException)
            {
                Assert.That(replaced, Is.False);
                Assert.That(contributor.LastLease.ReleaseCount, Is.Zero);
                Assert.That(_navigator.CurrentRoute, Is.SameAs(config.InitialRoute));
                Assert.That(scenes.ActiveSceneId, Is.EqualTo(config.InitialRoute.Scene.Id));
                Assert.That(_navigator.IsRestartPending, Is.False);
                Assert.That(_navigator.IsNavigating, Is.False);
            }
        }

        [Test]
        public async Task RestartAsync_WhenNewRouteEntryFails_RetryRebuildsWithoutRepeatingReplacement()
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            _navigator = CreateNavigator(config, scenes);
            await EnterInitialRouteAsync(_navigator);
            int replacements = 0;
            scenes.SetActiveFailureSceneId = config.InitialRoute.Scene.Id;
            try
            {
                await _navigator.RestartAsync(token => UniTask.CompletedTask,
                    token => { replacements++; return UniTask.CompletedTask; });
                Assert.Fail("Route entry must fail.");
            }
            catch (InvalidOperationException)
            {
                Assert.That(_navigator.IsRestartPending, Is.True);
                Assert.That(_navigator.CurrentRoute, Is.Null);
                Assert.That(_navigator.IsNavigating, Is.True);
                Assert.That(_gameClock.IsPaused, Is.True);
                Assert.That(_loadingFlow.IsShown, Is.True, "The loading screen keeps covering the failed restart.");
            }
            scenes.SetActiveFailureSceneId = null;
            try
            {
                await _navigator.NavigateAsync(FindRoute(config, SampleRouting.RouteId));
                Assert.Fail("Navigation must be blocked until recovery finishes.");
            }
            catch (InvalidOperationException)
            {
                Assert.That(_navigator.IsNavigating, Is.True);
            }
            await _navigator.RetryRestartAsync();
            Assert.That(replacements, Is.EqualTo(1));
            Assert.That(_navigator.CurrentRoute, Is.SameAs(config.InitialRoute));
            Assert.That(_navigator.IsRestartPending, Is.False);
            Assert.That(_navigator.IsNavigating, Is.False);
            Assert.That(_gameClock.IsPaused, Is.False);
        }

        [Test]
        public async Task RestartAsync_WhenCallerCancelsAfterRelease_CompletesHandoff()
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            _navigator = CreateNavigator(config, scenes);
            await EnterInitialRouteAsync(_navigator);
            using (CancellationTokenSource source = new CancellationTokenSource())
            {
                await _navigator.RestartAsync(token => UniTask.CompletedTask, token =>
                {
                    source.Cancel();
                    Assert.That(token.IsCancellationRequested, Is.False);
                    return UniTask.CompletedTask;
                }, source.Token);
            }
            Assert.That(_navigator.CurrentRoute, Is.SameAs(config.InitialRoute));
            Assert.That(_navigator.IsRestartPending, Is.False);
        }

        [Test]
        public async Task RestartAsync_WhenAnotherPauseOwnerExists_DoesNotResumeIt()
        {
            ApplicationRoutingConfig config = LoadConfig();
            RecordingSceneService scenes = new RecordingSceneService(config.StartupLoadingScene.Id);
            _navigator = CreateNavigator(config, scenes);
            await EnterInitialRouteAsync(_navigator);
            using (IGamePauseHandle existing = _gameClock.AcquirePause())
            {
                await _navigator.RestartAsync(token => UniTask.CompletedTask, token => UniTask.CompletedTask);
                Assert.That(_gameClock.IsPaused, Is.True);
                Assert.That(existing.IsActive, Is.True);
            }
            Assert.That(_gameClock.IsPaused, Is.False);
        }

        private ApplicationRouteNavigator CreateNavigator(
            ApplicationRoutingConfig config,
            ISceneService scenes,
            params IApplicationRouteContributor[] contributors)
        {
            TransitionConfig transitionConfig =
                AssetDatabase.LoadAssetAtPath<TransitionConfig>(
                    TransitionConfigPath);
            Assert.That(transitionConfig, Is.Not.Null);

            _loadingFlow = new RecordingLoadingFlow();
            _transitionService = new RecordingTransitionService();
            _gameClock = new RecordingGameClock();
            _assetMemory = new RecordingAssetMemory(_transitionService, _loadingFlow);
            _logService = new RecordingLogService();

            if (scenes is RecordingSceneService recordingScenes)
            {
                recordingScenes.TransitionService = _transitionService;
            }

            return new ApplicationRouteNavigator(
                config,
                scenes,
                _transitionService,
                transitionConfig,
                new RecordingInputService(),
                _loadingFlow,
                contributors,
                _logService,
                _gameClock,
                _assetMemory,
                _contentLoaders,
                _popups)
            {
                SettleFramesAsync = _ => UniTask.CompletedTask
            };
        }

        private ApplicationRoute CreateRoute(
            string id,
            GameScene scene,
            string loadingMessageKey,
            ApplicationRouteRetention retention)
        {
            ApplicationRoute route =
                ScriptableObject.CreateInstance<ApplicationRoute>();
            _temporaryAssets.Add(route);
            SerializedObject serialized = new SerializedObject(route);
            serialized.FindProperty("id").stringValue = id;
            serialized.FindProperty("scene").objectReferenceValue = scene;
            serialized.FindProperty("loadingMessageKey").stringValue =
                loadingMessageKey;
            serialized.FindProperty("retention").enumValueIndex =
                (int)retention;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return route;
        }

        private ApplicationRoutingConfig CreateConfig(
            GameScene startupLoading,
            GameScene navigationLoading,
            ApplicationRoute initialRoute,
            params ApplicationRoute[] routes)
        {
            ApplicationRoutingConfig config =
                ScriptableObject.CreateInstance<ApplicationRoutingConfig>();
            _temporaryAssets.Add(config);
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("startupLoadingScene")
                .objectReferenceValue = startupLoading;
            serialized.FindProperty("navigationLoadingScene")
                .objectReferenceValue = navigationLoading;
            serialized.FindProperty("initialRoute")
                .objectReferenceValue = initialRoute;
            SerializedProperty routeList = serialized.FindProperty("routes");
            routeList.arraySize = routes.Length;
            for (int index = 0; index < routes.Length; index++)
            {
                routeList.GetArrayElementAtIndex(index)
                    .objectReferenceValue = routes[index];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            config.Validate();
            return config;
        }

        private static void SetProgressWeights(
            ApplicationRoutingConfig config,
            float sceneLoad,
            float routePreparation,
            float routeCommit)
        {
            SerializedObject serialized = new SerializedObject(config);
            serialized.FindProperty("sceneLoadProgressWeight")
                .floatValue = sceneLoad;
            serialized.FindProperty("routePreparationProgressWeight")
                .floatValue = routePreparation;
            serialized.FindProperty("routeCommitProgressWeight")
                .floatValue = routeCommit;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            config.Validate();
        }

        private sealed class RecordingContributor :
            IApplicationRouteContributor
        {
            private readonly ApplicationRoute _route;

            public int Order => 0;
            public int PrepareCount { get; private set; }
            public RecordingLease LastLease { get; private set; }
            public Exception PrepareException { get; set; }
            public IApplicationRouteLease LeaseOverride { get; set; }
            public Action OnAppliesTo { get; set; }
            public Func<CancellationToken, UniTask<IApplicationRouteLease>> PrepareOverride { get; set; }

            public RecordingContributor(ApplicationRoute route)
            {
                _route = route;
            }

            public bool AppliesTo(ApplicationRoute route)
            {
                OnAppliesTo?.Invoke();
                return ReferenceEquals(route, _route);
            }

            public UniTask<IApplicationRouteLease> PrepareAsync(
                ApplicationRoute route,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                PrepareCount++;
                if (PrepareOverride != null)
                {
                    return PrepareOverride(cancellationToken);
                }

                if (PrepareException != null)
                {
                    return UniTask.FromException<IApplicationRouteLease>(
                        PrepareException);
                }

                if (LeaseOverride != null)
                {
                    return UniTask.FromResult(LeaseOverride);
                }

                LastLease = new RecordingLease();
                return UniTask.FromResult<IApplicationRouteLease>(LastLease);
            }
        }

        private sealed class RecordingContentLoader : IApplicationRouteContentLoader
        {
            private readonly ApplicationRoute _route;

            public RecordingContentLoader(ApplicationRoute route) => _route = route;

            public int Order => 0;
            public int LoadCount { get; private set; }
            public RecordingLease LastLease { get; private set; }
            public Action OnLoad { get; set; }

            public bool AppliesTo(ApplicationRoute route) => ReferenceEquals(route, _route);

            public UniTask<IApplicationRouteLease> LoadContentAsync(
                ApplicationRoute route, CancellationToken cancellationToken = default)
            {
                LoadCount++;
                OnLoad?.Invoke();
                LastLease = new RecordingLease();
                return UniTask.FromResult<IApplicationRouteLease>(LastLease);
            }
        }

        private sealed class PendingLease : IApplicationRouteLease, IShutdownCleanupState
        {
            public bool HasPendingCleanup { get; private set; } = true;
            public bool CanComplete { get; set; }
            public bool ReturnsWithoutFailure { get; set; }
            public int ReleaseCount { get; private set; }
            public Task Completion { get; set; } = Task.CompletedTask;
            public CancellationToken ReceivedToken { get; private set; }

            public async UniTask ReleaseAsync(CancellationToken cancellationToken = default)
            {
                ReleaseCount++;
                ReceivedToken = cancellationToken;
                if (!CanComplete)
                {
                    if (ReturnsWithoutFailure)
                    {
                        return;
                    }

                    throw new InvalidOperationException("retry-safe route cleanup pending");
                }

                await Completion;
                HasPendingCleanup = false;
            }
        }

        private sealed class RecordingShutdownDependency : IApplicationShutdownHandler
        {
            public int ShutdownCount { get; private set; }

            public Task ShutdownAsync(CancellationToken cancellationToken = default)
            {
                ShutdownCount++;
                return Task.CompletedTask;
            }
        }

        private sealed class RecordingLease : IApplicationRouteLease
        {
            public int ReleaseCount { get; private set; }
            public Exception ReleaseException { get; set; }
            public Action OnRelease { get; set; }

            public UniTask ReleaseAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ReleaseCount++;
                OnRelease?.Invoke();
                return ReleaseException == null
                    ? UniTask.CompletedTask
                    : UniTask.FromException(ReleaseException);
            }
        }

        private sealed class RecordingSceneService : ISceneService
        {
            public SceneState GetState(string sceneId)
            {
                return IsEntered(sceneId) ? SceneState.Entered
                    : IsInitialized(sceneId) ? SceneState.Initialized
                    : IsContentActivated(sceneId) ? SceneState.ContentActivated
                    : IsLoaded(sceneId) ? SceneState.Loaded
                    : SceneState.Unloaded;
            }

            public IReadOnlyList<string> LoadedSceneIds => Array.Empty<string>();

#pragma warning disable CS0067
            public event Action<SceneStateChange> SceneStateChanged;
            public event Action<string> ActiveSceneChanged;
#pragma warning restore CS0067

            private readonly HashSet<string> _loaded =
                new HashSet<string>(StringComparer.Ordinal);
            private readonly HashSet<string> _initialized =
                new HashSet<string>(StringComparer.Ordinal);
            private readonly HashSet<string> _loadRequests =
                new HashSet<string>(StringComparer.Ordinal);
            private readonly Dictionary<string, bool> _prepareCoverage =
                new Dictionary<string, bool>(StringComparer.Ordinal);

            public string ActiveSceneId { get; private set; }
            public string SetActiveFailureSceneId { get; set; }
            public bool FailIfAlreadyActive { get; set; }
            public int SetActiveCount { get; private set; }
            public int LoadCount { get; private set; }
            public Exception LoadFailure { get; set; }
            public bool RetainFailedLoad { get; set; }
            public Action OnLoadFailed { get; set; }
            public Action OnActivated { get; set; }

            public void InvalidateReadiness(string sceneId) => _initialized.Remove(sceneId);
            public RecordingTransitionService TransitionService { get; set; }

            public RecordingSceneService(string initialSceneId)
            {
                _loaded.Add(initialSceneId);
                _initialized.Add(initialSceneId);
                ActiveSceneId = initialSceneId;
            }

            public bool IsLoaded(string sceneId) =>
                _loaded.Contains(sceneId);

            public bool IsContentActivated(string sceneId) =>
                _initialized.Contains(sceneId);

            public bool IsInitialized(string sceneId) =>
                _initialized.Contains(sceneId);

            public bool IsEntered(string sceneId) =>
                string.Equals(
                    ActiveSceneId,
                    sceneId,
                    StringComparison.Ordinal);

            public bool WasLoadRequested(string sceneId) =>
                _loadRequests.Contains(sceneId);

            public bool WasPreparedWhileCovered(string sceneId) =>
                _prepareCoverage.TryGetValue(
                    sceneId,
                    out bool wasCovered) &&
                wasCovered;

            public Task LoadAsync(
                SceneRequest request,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                LoadCount++;
                _loadRequests.Add(request.SceneId);
                if (LoadFailure != null)
                {
                    if (RetainFailedLoad)
                    {
                        _loaded.Add(request.SceneId);
                    }

                    Exception failure = LoadFailure;
                    OnLoadFailed?.Invoke();
                    return Task.FromException(failure);
                }

                _loaded.Add(request.SceneId);
                request.Progress?.Report(1f);
                if (request.ActivateOnLoad)
                {
                    _initialized.Add(request.SceneId);
                }

                if (request.SetActiveScene)
                {
                    ActiveSceneId = request.SceneId;
                }

                return Task.CompletedTask;
            }

            public Task ActivateContentAsync(
                string sceneId,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                _initialized.Add(sceneId);
                return Task.CompletedTask;
            }

            public Task SetAsActiveSceneAsync(
                string sceneId,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (FailIfAlreadyActive && ActiveSceneId == sceneId)
                {
                    throw new InvalidOperationException("Repeated scene activation is not guaranteed to succeed.");
                }
                if (!_initialized.Contains(sceneId))
                {
                    throw new InvalidOperationException(
                        $"Scene '{sceneId}' is not initialized.");
                }

                if (string.Equals(
                        SetActiveFailureSceneId,
                        sceneId,
                        StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        $"Scene '{sceneId}' could not become active.");
                }

                ActiveSceneId = sceneId;
                SetActiveCount++;
                OnActivated?.Invoke();
                return Task.CompletedTask;
            }

            public Task PrepareAsync(
                string sceneId,
                bool setAsActiveScene,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                _prepareCoverage[sceneId] =
                    TransitionService != null &&
                    TransitionService.IsCovered;
                _initialized.Add(sceneId);
                if (setAsActiveScene)
                {
                    ActiveSceneId = sceneId;
                }

                return Task.CompletedTask;
            }

            public string UnloadFailureSceneId { get; set; }
            public string UnloadWithoutReleaseSceneId { get; set; }

            public Task UnloadAsync(
                string sceneId,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (sceneId == UnloadFailureSceneId)
                {
                    throw new InvalidOperationException("Scene still owns cleanup.");
                }

                if (sceneId == UnloadWithoutReleaseSceneId)
                {
                    return Task.CompletedTask;
                }

                _loaded.Remove(sceneId);
                _initialized.Remove(sceneId);
                if (ActiveSceneId == sceneId)
                {
                    ActiveSceneId = null;
                }

                return Task.CompletedTask;
            }
        }

        private sealed class RecordingAssetMemory : IUnityAssetMemory
        {
            private readonly RecordingTransitionService _transitions;
            private readonly RecordingLoadingFlow _loading;

            public RecordingAssetMemory(RecordingTransitionService transitions, RecordingLoadingFlow loading)
            {
                _transitions = transitions;
                _loading = loading;
            }

            public int UnloadCount { get; private set; }

            public bool EveryUnloadWasCovered { get; private set; } = true;

            public Task UnloadUnusedAssetsAsync(CancellationToken cancellationToken = default)
            {
                UnloadCount++;
                EveryUnloadWasCovered &= _transitions.IsCovered || _loading.IsShown;
                return Task.CompletedTask;
            }
        }

        private sealed class RecordingTransitionService : ITransitionService
        {
            private TaskCompletionSource<bool> _revealEntered;
            private TaskCompletionSource<bool> _revealRelease;
            private Exception _revealFailure;

            public bool IsCovered { get; private set; }
            public bool IsTransitioning => false;
            public int SetRevealedImmediateCount { get; private set; }
            public Action OnCover { get; set; }
            public Exception RevealFailure { get; set; }
            public Exception ImmediateRevealFailure { get; set; }
            public CancellationToken LastRevealToken { get; private set; }
            public List<float> CoverDurations { get; } = new List<float>();
            public List<float> RevealDurations { get; } = new List<float>();

            public UniTask CoverAsync(
                CancellationToken cancellationToken = default) =>
                CoverAsync(0f, cancellationToken);

            public UniTask CoverAsync(
                float duration,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                CoverDurations.Add(duration);
                IsCovered = true;
                OnCover?.Invoke();
                return UniTask.CompletedTask;
            }

            public UniTask RevealAsync(
                CancellationToken cancellationToken = default) =>
                RevealAsync(0f, cancellationToken);

            public async UniTask RevealAsync(
                float duration,
                CancellationToken cancellationToken = default)
            {
                LastRevealToken = cancellationToken;
                RevealDurations.Add(duration);
                cancellationToken.ThrowIfCancellationRequested();

                if (RevealFailure != null)
                {
                    throw RevealFailure;
                }

                if (_revealRelease != null)
                {
                    TaskCompletionSource<bool> release = _revealRelease;
                    _revealEntered.TrySetResult(true);
                    await release.Task.AsUniTask();
                    Exception failure = _revealFailure;
                    _revealEntered = null;
                    _revealRelease = null;
                    _revealFailure = null;
                    if (failure != null)
                    {
                        throw failure;
                    }
                }

                cancellationToken.ThrowIfCancellationRequested();
                IsCovered = false;
            }

            public void SetCoveredImmediate() => IsCovered = true;

            public void SetRevealedImmediate()
            {
                SetRevealedImmediateCount++;
                if (ImmediateRevealFailure != null)
                {
                    throw ImmediateRevealFailure;
                }

                IsCovered = false;
            }

            public void BlockNextReveal()
            {
                _revealEntered = new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
                _revealRelease = new TaskCompletionSource<bool>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            }

            public Task WaitUntilRevealBlockedAsync()
            {
                return _revealEntered.Task;
            }

            public void CompleteBlockedReveal()
            {
                _revealRelease?.TrySetResult(true);
            }

            public void FailBlockedReveal(Exception exception)
            {
                _revealFailure = exception;
                CompleteBlockedReveal();
            }
        }

        private sealed class RecordingGameClock : IGameClock
        {
            private int _pauses;
            internal int AcquireCount { get; private set; }
            public float DeltaTime => IsPaused ? 0f : 0.016f;
            public float UnscaledDeltaTime => 0.016f;
            public float FixedDeltaTime => 0.02f;
            public float TimeScale => IsPaused ? 0f : DesiredTimeScale;
            public float DesiredTimeScale { get; private set; } = 1f;
            public bool IsPaused => _pauses != 0;
            public event Action<float> TimeScaleChanged { add { } remove { } }
            public void SetTimeScale(float value) { DesiredTimeScale = value; }
            public IGamePauseHandle AcquirePause()
            {
                _pauses++;
                AcquireCount++;
                return new Pause(this);
            }

            private sealed class Pause : IGamePauseHandle
            {
                private RecordingGameClock _owner;
                internal Pause(RecordingGameClock owner) { _owner = owner; }
                public bool IsActive => _owner != null;
                public void Dispose()
                {
                    if (_owner != null)
                    {
                        _owner._pauses--;
                        _owner = null;
                    }
                }
            }
        }

        private sealed class RecordingInputService : IInputService
        {
            public IReadOnlyList<IInputMap> Maps => Array.Empty<IInputMap>();
            public bool IsSuspended => false;
            public bool ContainsMap(string mapId) => false;

            public bool TryGetMap(string mapId, out IInputMap map)
            {
                map = null;
                return false;
            }

            public IInputMap GetMap(string mapId) =>
                throw new InvalidOperationException();

            public IInputMapHandle AcquireMap(string mapId) =>
                throw new InvalidOperationException();

            public IInputSuspensionHandle AcquireSuspension() =>
                new RecordingInputSuspension();

            public void EnableMap(string mapId)
            {
            }

            public void DisableMap(string mapId)
            {
            }

            public void DisableAll()
            {
            }
        }

        private sealed class RecordingInputSuspension :
            IInputSuspensionHandle
        {
            public bool IsActive { get; private set; } = true;

            public void Dispose() => IsActive = false;
        }

        private sealed class RecordingLoadingFlow : ILoadingFlow
        {
            public int WaitUntilReadyCount { get; private set; }
            public int ShowCount { get; private set; }
            public int ReportProgressCount { get; private set; }
            public List<float> ReportedProgress { get; } =
                new List<float>();

            public UniTask WaitUntilReadyAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                WaitUntilReadyCount++;
                return UniTask.CompletedTask;
            }

            public int HideCount { get; private set; }
            public bool IsShown { get; private set; }
            public Action OnShow { get; set; }
            public Action OnHide { get; set; }

            public UniTask ShowAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                ShowCount++;
                IsShown = true;
                OnShow?.Invoke();
                return UniTask.CompletedTask;
            }

            public UniTask HideAsync(
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                HideCount++;
                IsShown = false;
                OnHide?.Invoke();
                return UniTask.CompletedTask;
            }

            public void ReportProgress(
                float progress,
                string message = null)
            {
                ReportProgressCount++;
                ReportedProgress.Add(progress);
            }

            public async UniTask RunAsync(
                Func<CancellationToken, UniTask> operation,
                CancellationToken cancellationToken = default)
            {
                await operation(cancellationToken);
            }
        }

        private sealed class RecordingPopupService : IUIPopupService
        {
            public string CurrentRoute => null;
            public int Depth { get; set; }
            public int QueuedCount => 0;
            public bool IsNavigating => false;
            public int DismissAllCount { get; private set; }
            public bool? LastClearQueue { get; private set; }
            public Action OnDismissAll { get; set; }

            public event Action Changed
            {
                add { }
                remove { }
            }

            public Task PresentAsync(UINavigationRequest request,
                UIPopupPresentationMode mode = UIPopupPresentationMode.Enqueue,
                CancellationToken cancellationToken = default) => throw new NotSupportedException();

            public Task<bool> DismissAsync(CancellationToken cancellationToken = default) =>
                throw new NotSupportedException();

            public Task<bool> DismissAsync(string route, CancellationToken cancellationToken = default) =>
                throw new NotSupportedException();

            public Task DismissAllAsync(bool clearQueue = true, CancellationToken cancellationToken = default)
            {
                DismissAllCount++;
                LastClearQueue = clearQueue;
                OnDismissAll?.Invoke();
                Depth = 0;
                return Task.CompletedTask;
            }

            public UINavigationSnapshot GetSnapshot() => throw new NotSupportedException();
        }

        private sealed class RecordingLogService : ILogService
        {
            public bool Enabled { get; set; }
            public bool ThrowOnGate { get; set; }
            public bool ThrowOnLog { get; set; }
            public int GateCalls { get; private set; }
            public int LogCalls { get; private set; }
            public string LastMessage { get; private set; }

            public ILogService ForSource(string source) => this;

            public bool IsEnabled(LogLevel level)
            {
                GateCalls++;
                if (ThrowOnGate)
                {
                    throw new InvalidOperationException("logging gate failed");
                }

                return Enabled;
            }

            public void Log(LogLevel level, string message)
            {
                LogCalls++;
                LastMessage = message;
                if (ThrowOnLog)
                {
                    throw new InvalidOperationException("logging failed");
                }
            }

            public void Log(
                LogLevel level,
                string message,
                Exception exception)
            {
            }
        }
    }
}
