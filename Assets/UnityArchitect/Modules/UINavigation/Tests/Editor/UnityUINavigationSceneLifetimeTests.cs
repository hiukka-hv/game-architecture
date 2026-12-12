using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Lifecycle;
using UnityArchitect.Platforms.Unity.Presentation;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Presentation;
using UnityArchitect.Systems.Scene;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Tests
{
    [TestFixture]
    [Timeout(5000)]
    public sealed class UnityUINavigationSceneLifetimeTests
    {
        private static readonly FieldInfo RootParticipantsField =
            typeof(UnitySceneRoot).GetField(
                "lifecycleParticipants",
                BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo ScreenRouteField =
            typeof(UnityUINavigationScreen).GetField(
                "route",
                BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo InitialRouteField =
            typeof(UnityUINavigationInstaller).GetField(
                "initialScreenRoute",
                BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo TargetsField =
            typeof(UnityUINavigationInstaller).GetField(
                "targets",
                BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo CatalogsField =
            typeof(UnityUINavigationInstaller).GetField(
                "catalogs",
                BindingFlags.Instance | BindingFlags.NonPublic);

        [Test]
        public async Task SceneRoot_InitializesNavigationBeforeParticipants_AndDisposesOnce()
        {
            List<string> calls = new List<string>();
            SceneFixture fixture = CreateSceneFixture(calls);

            try
            {
                Assert.That(
                    (UnityUINavigationScreen[])TargetsField.GetValue(
                        fixture.Installer),
                    Is.Empty,
                    "The resident screen must be discovered without an " +
                    "explicit target assignment.");

                await fixture.Root.InitializeAsync(
                    fixture.Application.Services);
                await fixture.Root.EnterAsync();

                Assert.That(
                    fixture.UiParticipant.Navigator,
                    Is.SameAs(fixture.RootParticipant.Navigator));

                Assert.That(
                    calls,
                    Is.EqualTo(
                        new[]
                        {
                            "initialize:ui",
                            "enter:ui",
                            "initialize:root",
                            "enter:root"
                        }));

                await fixture.Root.ShutdownAsync();
                await fixture.Root.ShutdownAsync();

                Assert.That(
                    calls,
                    Is.EqualTo(
                        new[]
                        {
                            "initialize:ui",
                            "enter:ui",
                            "initialize:root",
                            "enter:root",
                            "exit:root",
                            "dispose:root",
                            "exit:ui",
                            "dispose:ui"
                        }));
            }
            finally
            {
                await fixture.DisposeAsync();
            }
        }

        [Test]
        public async Task SceneRoot_WhenAdditionalTargetDuplicatesDiscoveredRoute_FailsActionably()
        {
            List<string> calls = new List<string>();
            SceneFixture fixture = CreateSceneFixture(calls);
            GameObject additionalObject =
                new GameObject("Additional Home Screen");
            additionalObject.AddComponent<CanvasGroup>();
            UnityUINavigationScreen additionalScreen =
                additionalObject.AddComponent<UnityUINavigationScreen>();
            ScreenRouteField.SetValue(additionalScreen, "screens/home");
            TargetsField.SetValue(
                fixture.Installer,
                new[] { additionalScreen });

            try
            {
                InvalidOperationException exception =
                    Assert.ThrowsAsync<InvalidOperationException>(
                        async () => await fixture.Root.InitializeAsync(
                            fixture.Application.Services));

                StringAssert.Contains(
                    "duplicate Screen route 'screens/home'",
                    exception.ToString());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(additionalObject);
                await fixture.DisposeAsync();
            }
        }

        // The application adds a game's popups to a scene it does not own; the scene's installer must use them
        // with its own catalogs. Without a Popup Root the added entry is reported, which proves it was merged.
        [Test]
        public async Task SceneRoot_UsesTheCatalogsTheParentAddsForItsScene()
        {
            List<string> calls = new List<string>();
            UINavigationCatalog added = CreateCatalog("game.offer");
            SceneFixture fixture = CreateSceneFixture(calls, sceneName => sceneName == ActiveSceneName
                ? new[] { added }
                : Array.Empty<UINavigationCatalog>());

            try
            {
                InvalidOperationException exception =
                    Assert.ThrowsAsync<InvalidOperationException>(
                        async () => await fixture.Root.InitializeAsync(fixture.Application.Services));

                StringAssert.Contains("Catalog 'Added'", exception.ToString());
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(added);
                await fixture.DisposeAsync();
            }
        }

        [Test]
        public async Task SceneRoot_IgnoresCatalogsAddedForAnotherScene()
        {
            List<string> calls = new List<string>();
            UINavigationCatalog added = CreateCatalog("game.offer");
            SceneFixture fixture = CreateSceneFixture(calls, sceneName => sceneName != ActiveSceneName
                ? new[] { added }
                : Array.Empty<UINavigationCatalog>());

            try
            {
                await fixture.Root.InitializeAsync(fixture.Application.Services);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(added);
                await fixture.DisposeAsync();
            }
        }

        [Test]
        public async Task InitializeAsync_WhenRepeated_ResolvesNavigationOnce()
        {
            StubTargetProvider targetProvider =
                new StubTargetProvider("screens/home");
            UINavigationService service =
                new UINavigationService(
                    targetProvider,
                    "screens/home");
            StubServiceProvider serviceProvider =
                new StubServiceProvider(service);
            UnityUINavigationSceneLifetime lifetime =
                new UnityUINavigationSceneLifetime(serviceProvider);

            try
            {
                await lifetime.InitializeAsync();
                await lifetime.InitializeAsync();

                Assert.That(
                    serviceProvider.RequestCount,
                    Is.EqualTo(1));
                Assert.That(
                    targetProvider.AcquireCount,
                    Is.EqualTo(1));

                await lifetime.ShutdownAsync();
                await lifetime.ShutdownAsync();

                Assert.That(
                    targetProvider.LeaseDisposeCount,
                    Is.EqualTo(1),
                    "Scene shutdown must drain navigation before resolver disposal.");
            }
            finally
            {
                service.Dispose();
            }

            Assert.That(
                targetProvider.LeaseDisposeCount,
                Is.EqualTo(1));
        }

        [Test]
        public async Task InitializeAsync_WhenResolutionFails_CanRetry()
        {
            StubTargetProvider targetProvider =
                new StubTargetProvider("screens/home");
            UINavigationService service =
                new UINavigationService(
                    targetProvider,
                    "screens/home");
            StubServiceProvider serviceProvider =
                new StubServiceProvider(null);
            UnityUINavigationSceneLifetime lifetime =
                new UnityUINavigationSceneLifetime(serviceProvider);

            try
            {
                Assert.ThrowsAsync<InvalidOperationException>(
                    async () => await lifetime.InitializeAsync());

                serviceProvider.Service = service;
                await lifetime.InitializeAsync();

                Assert.That(
                    serviceProvider.RequestCount,
                    Is.EqualTo(2));
            }
            finally
            {
                service.Dispose();
            }
        }

        [Test]
        public void InitializeAsync_WhenCancelled_DoesNotResolveNavigation()
        {
            StubServiceProvider serviceProvider =
                new StubServiceProvider(null);
            UnityUINavigationSceneLifetime lifetime =
                new UnityUINavigationSceneLifetime(serviceProvider);

            using CancellationTokenSource cancellationSource =
                new CancellationTokenSource();
            cancellationSource.Cancel();

            Assert.CatchAsync<OperationCanceledException>(
                async () =>
                    await lifetime.InitializeAsync(
                        cancellationSource.Token));
            Assert.That(serviceProvider.RequestCount, Is.EqualTo(0));
        }

        [Test]
        public async Task ShutdownAsync_WhenAcquisitionIsPending_WaitsForCancellationCleanup()
        {
            StubTargetProvider provider = new StubTargetProvider("screens/home");
            UINavigationService service = new UINavigationService(provider, "screens/home");
            TaskCompletionSource<bool> release = new TaskCompletionSource<bool>();
            CancellationToken observedToken = default;
            provider.AcquireOverride = async token =>
            {
                observedToken = token;
                await release.Task;
                token.ThrowIfCancellationRequested();
                throw new InvalidOperationException("Expected shutdown cancellation.");
            };

            Task operation = service.PushAsync(new UINavigationRequest("screens/next"));
            Task shutdown = service.ShutdownAsync();
            try
            {
                Assert.That(observedToken.IsCancellationRequested, Is.True);
                Assert.That(shutdown.IsCompleted, Is.False);
                Assert.That(provider.LeaseDisposeCount, Is.Zero);
                Assert.That(service.ShutdownAsync(), Is.SameAs(shutdown));
            }
            finally
            {
                release.TrySetResult(true);
                try
                {
                    await operation;
                    Assert.Fail("The operation must observe shutdown cancellation.");
                }
                catch (OperationCanceledException)
                {
                }
                await shutdown;
                service.Dispose();
            }
            Assert.That(provider.LeaseDisposeCount, Is.EqualTo(1));
        }

        private static SceneFixture CreateSceneFixture(
            List<string> calls,
            Func<string, IReadOnlyList<UINavigationCatalog>> addedCatalogs = null)
        {
            const string route = "screens/home";
            GameObject rootObject = new GameObject("UINavigationSceneTest");
            UnitySceneRoot root =
                rootObject.AddComponent<UnitySceneRoot>();

            GameObject rootParticipantObject =
                new GameObject("Root Participant");
            rootParticipantObject.transform.SetParent(
                rootObject.transform,
                false);
            StubRootParticipant rootParticipant =
                rootParticipantObject.AddComponent<StubRootParticipant>();
            rootParticipant.Configure(calls);

            GameObject scopeObject = new GameObject("Local Scope");
            scopeObject.transform.SetParent(rootObject.transform, false);
            scopeObject.AddComponent<UnityLocalSceneServiceScope>();
            UnityUINavigationInstaller installer =
                scopeObject.AddComponent<UnityUINavigationInstaller>();

            GameObject screenObject = new GameObject("Home Screen");
            screenObject.transform.SetParent(rootObject.transform, false);
            screenObject.AddComponent<CanvasGroup>();
            UnityUINavigationScreen screen =
                screenObject.AddComponent<UnityUINavigationScreen>();
            screenObject.AddComponent<
                UnityUINavigationScopeLifecycleBridge>();
            screenObject.AddComponent<UnityUIScope>();
            StubUiParticipant uiParticipant =
                screenObject.AddComponent<StubUiParticipant>();
            uiParticipant.Configure(calls);

            Assert.That(RootParticipantsField, Is.Not.Null);
            Assert.That(ScreenRouteField, Is.Not.Null);
            Assert.That(InitialRouteField, Is.Not.Null);
            Assert.That(TargetsField, Is.Not.Null);
            Assert.That(CatalogsField, Is.Not.Null);
            RootParticipantsField.SetValue(
                root,
                new MonoBehaviour[] { rootParticipant });
            ScreenRouteField.SetValue(screen, route);
            InitialRouteField.SetValue(installer, route);
            TargetsField.SetValue(
                installer,
                Array.Empty<UnityUINavigationScreen>());
            CatalogsField.SetValue(
                installer,
                Array.Empty<UINavigationCatalog>());

            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new SceneModule(new SceneRegistry()));
            builder.Modules.Add(new UnitySceneModule());
            if (addedCatalogs != null)
            {
                builder.Services.AddSingleton<IUINavigationCatalogSource>(
                    new CatalogSource(addedCatalogs));
            }


            return new SceneFixture(
                rootObject,
                root,
                builder.Build(),
                installer,
                rootParticipant,
                uiParticipant);
        }

        private static string ActiveSceneName =>
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;

        private static UINavigationCatalog CreateCatalog(string route)
        {
            UINavigationCatalog catalog = ScriptableObject.CreateInstance<UINavigationCatalog>();
            catalog.name = "Added";
            var serialized = new UnityEditor.SerializedObject(catalog);
            SerializedPropertyHelper.AddEntry(serialized.FindProperty("entries"), route);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return catalog;
        }

        private static class SerializedPropertyHelper
        {
            public static void AddEntry(UnityEditor.SerializedProperty entries, string route)
            {
                entries.arraySize = 1;
                UnityEditor.SerializedProperty entry = entries.GetArrayElementAtIndex(0);
                entry.FindPropertyRelative("route").stringValue = route;
                entry.FindPropertyRelative("displayName").stringValue = route;
                entry.FindPropertyRelative("resourceKey").stringValue = "0123456789abcdef0123456789abcdef";
            }
        }

        private sealed class CatalogSource : IUINavigationCatalogSource
        {
            private readonly Func<string, IReadOnlyList<UINavigationCatalog>> _catalogs;

            public CatalogSource(Func<string, IReadOnlyList<UINavigationCatalog>> catalogs)
            {
                _catalogs = catalogs;
            }

            public IReadOnlyList<UINavigationCatalog> GetCatalogs(string sceneName) => _catalogs(sceneName);
        }

        private sealed class SceneFixture
        {
            public GameObject RootObject { get; }
            public UnitySceneRoot Root { get; }
            public IApplication Application { get; }
            public UnityUINavigationInstaller Installer { get; }
            public StubRootParticipant RootParticipant { get; }
            public StubUiParticipant UiParticipant { get; }

            public SceneFixture(
                GameObject rootObject,
                UnitySceneRoot root,
                IApplication application,
                UnityUINavigationInstaller installer,
                StubRootParticipant rootParticipant,
                StubUiParticipant uiParticipant)
            {
                RootObject = rootObject;
                Root = root;
                Application = application;
                Installer = installer;
                RootParticipant = rootParticipant;
                UiParticipant = uiParticipant;
            }

            public async Task DisposeAsync()
            {
                await Root.ShutdownAsync();
                await Application.ShutdownAsync();
                Application.Dispose();
                UnityEngine.Object.DestroyImmediate(RootObject);
            }
        }

        private sealed class StubRootParticipant :
            MonoBehaviour,
            IScopeLifecycleParticipant
        {
            private List<string> _calls;
            private bool _disposed;

            public IUIScreenNavigator Navigator { get; private set; }

            public void Configure(List<string> calls)
            {
                _calls = calls;
            }

            public void Initialize(IServiceProvider serviceProvider)
            {
                Navigator = serviceProvider
                    .GetRequiredService<IUIScreenNavigator>();
                _calls.Add("initialize:root");
            }

            public void Enter()
            {
                _calls.Add("enter:root");
            }

            public void Exit()
            {
                _calls.Add("exit:root");
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _calls.Add("dispose:root");
            }
        }

        private sealed class StubUiParticipant :
            MonoBehaviour,
            IUiScopeParticipant
        {
            private List<string> _calls;
            private bool _disposed;

            public int Order => 100;
            public IUIScreenNavigator Navigator { get; private set; }

            public void Configure(List<string> calls)
            {
                _calls = calls;
            }

            public void Initialize(IServiceProvider serviceProvider)
            {
                Navigator = serviceProvider
                    .GetRequiredService<IUIScreenNavigator>();
                _calls.Add("initialize:ui");
            }

            public void Enter()
            {
                _calls.Add("enter:ui");
            }

            public void Exit()
            {
                _calls.Add("exit:ui");
            }

            public void Dispose()
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                _calls.Add("dispose:ui");
            }
        }

        private sealed class StubServiceProvider : IServiceProvider
        {
            public UINavigationService Service { get; set; }
            public int RequestCount { get; private set; }

            public StubServiceProvider(UINavigationService service)
            {
                Service = service;
            }

            public object GetService(Type serviceType)
            {
                if (serviceType != typeof(UINavigationService))
                {
                    return null;
                }

                RequestCount++;
                return Service;
            }
        }

        private sealed class StubTargetProvider :
            IUINavigationTargetProvider
        {
            private readonly StubTarget _target;
            public Func<CancellationToken, Task<IUINavigationTargetLease>> AcquireOverride { get; set; }

            public int AcquireCount { get; private set; }
            public int LeaseDisposeCount { get; private set; }

            public StubTargetProvider(string route)
            {
                _target = new StubTarget(route);
            }

            public void Validate(
                string route,
                UINavigationLayer layer)
            {
            }

            public IUINavigationTargetLease AcquireInitial(
                string route,
                UINavigationLayer layer)
            {
                AcquireCount++;
                return new StubLease(this, _target);
            }

            public Task<IUINavigationTargetLease> AcquireAsync(
                string route,
                UINavigationLayer layer,
                CancellationToken cancellationToken = default)
            {
                if (AcquireOverride != null)
                {
                    return AcquireOverride(cancellationToken);
                }
                return Task.FromResult<IUINavigationTargetLease>(
                    new StubLease(this, _target));
            }

            private sealed class StubLease : IUINavigationTargetLease
            {
                private StubTargetProvider _owner;

                public IUINavigationTarget Target { get; }

                public StubLease(
                    StubTargetProvider owner,
                    IUINavigationTarget target)
                {
                    _owner = owner;
                    Target = target;
                }

                public void Dispose()
                {
                    StubTargetProvider owner = _owner;
                    _owner = null;

                    if (owner != null)
                    {
                        owner.LeaseDisposeCount++;
                    }
                }
            }
        }

        private sealed class StubTarget : IUINavigationTarget
        {
            public string Route { get; }
            public UINavigationLayer Layer => UINavigationLayer.Screen;

            public StubTarget(string route)
            {
                Route = route;
            }

            public Task PrepareAsync(
                UINavigationContext context,
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public Task EnterAsync(
                UINavigationContext context,
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public Task ExitAsync(
                UINavigationContext context,
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public Task PauseAsync(
                UINavigationContext context,
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }

            public Task ResumeAsync(
                UINavigationContext context,
                CancellationToken cancellationToken = default)
            {
                return Task.CompletedTask;
            }
        }
    }
}
