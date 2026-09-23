using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Scene;

namespace UnityArchitect.Platforms.Unity.Scene.Tests
{
    [TestFixture]
    public sealed class SceneDomainTests
    {
        private IApplication _application;

        [TearDown]
        public void TearDown()
        {
            _application?.Dispose();
            _application = null;
        }

        [Test]
        public void Contracts_WhenConfigured_PreserveValidatedSceneIdentityAndOrder()
        {
            SceneDefinition menu = new SceneDefinition("Menu", "scenes/menu");
            SceneDefinition gameplay =
                new SceneDefinition("Gameplay", "scenes/gameplay", true);
            SceneRegistry registry = new SceneRegistry()
                .Add(menu)
                .Add(gameplay);

            Assert.That(menu.Id, Is.EqualTo("Menu"));
            Assert.That(menu.Asset, Is.EqualTo("scenes/menu"));
            Assert.That(menu.Persistent, Is.False);
            Assert.That(gameplay.Persistent, Is.True);
            Assert.That(registry.Count, Is.EqualTo(2));
            Assert.That(registry.Definitions, Is.EqualTo(new[] { menu, gameplay }));
            Assert.That(registry.Contains("Gameplay"), Is.True);
            Assert.That(registry.Contains("Missing"), Is.False);
            Assert.That(registry.TryGet("Menu", out SceneDefinition found), Is.True);
            Assert.That(found, Is.SameAs(menu));
            Assert.That(registry.TryGet(" ", out found), Is.False);
            Assert.That(found, Is.Null);
            Assert.That(registry.Get("Gameplay"), Is.SameAs(gameplay));

            Assert.That(
                () => registry.Add(new SceneDefinition("Menu", "scenes/other")),
                Throws.InvalidOperationException.With.Message.Contains("Menu"));
            Assert.That(
                () => new SceneDefinition(" Menu", "scenes/menu"),
                Throws.ArgumentException);
        }

        [Test]
        public void RequestBuilder_WhenOptionsAreSelected_BuildsConsistentRequest()
        {
            Progress<float> progress = new Progress<float>();
            SceneRequest request = new SceneRequestBuilder("Gameplay")
                .SetActiveScene()
                .WithProgress(progress)
                .Build();

            Assert.That(request.SceneId, Is.EqualTo("Gameplay"));
            Assert.That(request.ActivateOnLoad, Is.True);
            Assert.That(request.SetActiveScene, Is.True);
            Assert.That(request.Progress, Is.SameAs(progress));
            Assert.That(
                () => new SceneRequest("Gameplay", false, true),
                Throws.ArgumentException);
        }

        [Test]
        public async Task Service_WhenLoadIsRepeated_ReusesThenUnloadsOwnedOperation()
        {
            SceneDefinition definition =
                new SceneDefinition("Gameplay", "scenes/gameplay");
            SceneRegistry registry = new SceneRegistry().Add(definition);
            RecordingSceneOperation operation =
                new RecordingSceneOperation("Gameplay");
            RecordingSceneLoader loader = new RecordingSceneLoader(operation);
            ISceneService service = CreateService(registry, loader);
            Progress<float> progress = new Progress<float>();
            SceneRequest request = new SceneRequestBuilder("Gameplay")
                .SetActiveScene()
                .WithProgress(progress)
                .Build();

            await service.LoadAsync(request);

            Assert.That(loader.ProgressLoadCount, Is.EqualTo(1));
            Assert.That(loader.LastDefinition, Is.SameAs(definition));
            Assert.That(loader.LastProgress, Is.SameAs(progress));
            Assert.That(service.IsLoaded("Gameplay"), Is.True);
            Assert.That(service.IsContentActivated("Gameplay"), Is.True);
            Assert.That(service.IsInitialized("Gameplay"), Is.True);
            Assert.That(service.IsEntered("Gameplay"), Is.True);
            Assert.That(operation.SetActiveCount, Is.EqualTo(1));

            await service.LoadAsync(request);
            Assert.That(loader.ProgressLoadCount, Is.EqualTo(1));
            Assert.That(service.IsEntered("Gameplay"), Is.True);

            await service.ActivateContentAsync("Gameplay");
            await service.PrepareAsync("Gameplay", true);
            await service.SetAsActiveSceneAsync("Gameplay");
            await service.UnloadAsync("Gameplay");

            Assert.That(operation.UnloadCount, Is.EqualTo(1));
            Assert.That(service.IsLoaded("Gameplay"), Is.False);
        }

        [Test]
        public async Task Service_WhenLoadFailsAfterOwnership_CleansOperationAndAllowsRetry()
        {
            SceneRegistry registry = new SceneRegistry()
                .Add(new SceneDefinition("Gameplay", "scenes/gameplay"));
            RecordingSceneOperation failing =
                new RecordingSceneOperation("Gameplay")
                {
                    EnterException = new InvalidOperationException("enter failed")
                };
            RecordingSceneOperation succeeding =
                new RecordingSceneOperation("Gameplay");
            RecordingSceneLoader loader =
                new RecordingSceneLoader(failing, succeeding);
            ISceneService service = CreateService(registry, loader);
            SceneRequest request =
                new SceneRequest("Gameplay", true, true);

            Assert.That(
                async () => await service.LoadAsync(request),
                Throws.TypeOf<InvalidOperationException>());
            Assert.That(failing.ExitCount, Is.Zero);
            Assert.That(failing.UnloadCount, Is.EqualTo(1));
            Assert.That(service.IsLoaded("Gameplay"), Is.False);

            await service.LoadAsync(request);
            Assert.That(service.IsEntered("Gameplay"), Is.True);
            Assert.That(loader.LoadCount, Is.EqualTo(2));
            await service.UnloadAsync("Gameplay");
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task LoadAsync_WhenIdentityIsRejected_RetainsOnlyFailedCleanup(
            bool cleanupFails)
        {
            SceneRegistry registry = new SceneRegistry()
                .Add(new SceneDefinition("Menu", "scenes/menu"))
                .Add(new SceneDefinition("Target", "scenes/target"));
            RecordingSceneOperation menu = new RecordingSceneOperation("Menu");
            InvalidOperationException unloadFailure =
                new InvalidOperationException("rejected unload failed");
            RecordingSceneOperation rejected = new RecordingSceneOperation("Menu")
            {
                UnloadException = cleanupFails ? unloadFailure : null
            };
            ISceneService service = CreateService(
                registry, new RecordingSceneLoader(menu, rejected));
            IApplicationShutdownHandler shutdown = (IApplicationShutdownHandler)service;

            try
            {
                await service.LoadAsync(new SceneRequest("Menu", false, false));
                Exception loadFailure = null;
                try
                {
                    await service.LoadAsync(new SceneRequest("Target", false, false));
                }
                catch (Exception exception)
                {
                    loadFailure = exception;
                }

                Assert.That(loadFailure, Is.Not.Null);
                Assert.That(service.IsLoaded("Target"), Is.False);
                Assert.That(service.IsLoaded("Menu"), Is.True);
                Assert.That(rejected.UnloadCount, Is.EqualTo(1));
                Assert.That(menu.UnloadCount, Is.Zero);
                if (cleanupFails)
                {
                    Assert.That(loadFailure, Is.TypeOf<AggregateException>());
                    Assert.That(
                        ((AggregateException)loadFailure).InnerExceptions[0].Message,
                        Does.Contain("Target"));
                    Assert.That(
                        ((AggregateException)loadFailure).InnerExceptions,
                        Does.Contain(unloadFailure));

                    AggregateException shutdownFailure = null;
                    try
                    {
                        await shutdown.ShutdownAsync();
                    }
                    catch (AggregateException exception)
                    {
                        shutdownFailure = exception;
                    }

                    Assert.That(shutdownFailure, Is.Not.Null);
                    Assert.That(shutdownFailure.InnerExceptions, Does.Contain(unloadFailure));
                    Assert.That(service.IsLoaded("Menu"), Is.True);
                    Assert.That(menu.UnloadCount, Is.Zero);
                    Assert.That(
                        () => ((IDisposable)service).Dispose(),
                        Throws.InvalidOperationException);
                }
                else
                {
                    Assert.That(loadFailure, Is.TypeOf<InvalidOperationException>());
                }

                rejected.UnloadException = null;
                await shutdown.ShutdownAsync();
                await shutdown.ShutdownAsync();
                Assert.That(rejected.UnloadCount, Is.EqualTo(cleanupFails ? 3 : 1));
                Assert.That(rejected.LastUnloadToken.CanBeCanceled, Is.False);
                Assert.That(menu.UnloadCount, Is.EqualTo(1));
            }
            finally
            {
                rejected.UnloadException = null;
                await shutdown.ShutdownAsync();
                await _application.ShutdownAsync();
            }
        }

        [Test]
        public async Task Shutdown_WhenCancellationCallbackThrows_StillCleansAndPreservesFailures()
        {
            SceneRegistry registry = new SceneRegistry()
                .Add(new SceneDefinition("Menu", "scenes/menu"))
                .Add(new SceneDefinition("Target", "scenes/target"));
            InvalidOperationException cancellationFailure =
                new InvalidOperationException("cancellation callback failed");
            InvalidOperationException unloadFailure =
                new InvalidOperationException("menu unload failed");
            RecordingSceneOperation menu = new RecordingSceneOperation("Menu")
            {
                UnloadException = unloadFailure
            };
            RecordingSceneOperation target = new RecordingSceneOperation("Target");
            RecordingSceneLoader loader = new RecordingSceneLoader(menu);
            ISceneService service = CreateService(registry, loader);
            IApplicationShutdownHandler shutdown = (IApplicationShutdownHandler)service;
            TaskCompletionSource<ISceneOperation> completion =
                new TaskCompletionSource<ISceneOperation>(
                    TaskCreationOptions.RunContinuationsAsynchronously);
            CancellationTokenRegistration registration = default;
            Task load = Task.CompletedTask;

            try
            {
                await service.LoadAsync(new SceneRequest("Menu", false, false));
                loader.PendingLoad = completion.Task;
                loader.OnLoad = token =>
                    registration = token.Register(() =>
                    {
                        completion.TrySetResult(target);
                        throw cancellationFailure;
                    });
                load = service.LoadAsync(new SceneRequest("Target", false, false));

                AggregateException shutdownFailure = null;
                try
                {
                    await shutdown.ShutdownAsync();
                }
                catch (AggregateException exception)
                {
                    shutdownFailure = exception;
                }

                OperationCanceledException loadFailure = null;
                try
                {
                    await load;
                }
                catch (OperationCanceledException exception)
                {
                    loadFailure = exception;
                }

                Assert.That(loadFailure, Is.Not.Null);
                Assert.That(shutdownFailure, Is.Not.Null);
                Assert.That(
                    shutdownFailure.Flatten().InnerExceptions,
                    Is.EquivalentTo(new[] { cancellationFailure, unloadFailure }));
                Assert.That(target.UnloadCount, Is.EqualTo(1));
                Assert.That(menu.UnloadCount, Is.EqualTo(1));
                Assert.That(service.IsLoaded("Target"), Is.False);
                Assert.That(service.IsLoaded("Menu"), Is.True);

                menu.UnloadException = null;
                await shutdown.ShutdownAsync();
                await shutdown.ShutdownAsync();
                Assert.That(menu.UnloadCount, Is.EqualTo(2));
                Assert.That(target.UnloadCount, Is.EqualTo(1));
                Assert.That(menu.LastUnloadToken.CanBeCanceled, Is.False);
            }
            finally
            {
                completion.TrySetResult(target);
                registration.Dispose();
                try
                {
                    await load;
                }
                catch (OperationCanceledException)
                {
                }

                menu.UnloadException = null;
                await shutdown.ShutdownAsync();
                await _application.ShutdownAsync();
            }
        }

        [Test]
        public async Task Service_WhenActiveSceneExitFails_RestoresPreviousScene()
        {
            SceneRegistry registry = new SceneRegistry()
                .Add(new SceneDefinition("Menu", "scenes/menu"))
                .Add(new SceneDefinition("Gameplay", "scenes/gameplay"));
            InvalidOperationException exitFailure =
                new InvalidOperationException("exit failed");
            RecordingSceneOperation menu =
                new RecordingSceneOperation("Menu");
            RecordingSceneOperation gameplay =
                new RecordingSceneOperation("Gameplay");
            RecordingSceneLoader loader =
                new RecordingSceneLoader(menu, gameplay);
            ISceneService service = CreateService(registry, loader);

            await service.LoadAsync(
                new SceneRequest("Menu", true, true));
            menu.ExitException = exitFailure;

            Exception caught = null;
            try
            {
                await service.LoadAsync(
                    new SceneRequest("Gameplay", true, true));
            }
            catch (InvalidOperationException exception)
            {
                caught = exception;
            }

            Assert.That(caught, Is.SameAs(exitFailure));
            Assert.That(menu.ExitCount, Is.EqualTo(1));
            Assert.That(menu.EnterCount, Is.EqualTo(2));
            Assert.That(menu.IsEntered, Is.True);
            Assert.That(gameplay.SetActiveCount, Is.Zero);
            Assert.That(gameplay.EnterCount, Is.Zero);
            Assert.That(gameplay.UnloadCount, Is.EqualTo(1));
            Assert.That(service.IsEntered("Menu"), Is.True);
            Assert.That(service.IsLoaded("Gameplay"), Is.False);

            await _application.ShutdownAsync();
        }

        [TestCase(false)]
        [TestCase(true)]
        public async Task Service_WhenLoaderCompletesAfterCancellation_CleansLateResult(
            bool shutdown)
        {
            SceneRegistry registry = new SceneRegistry()
                .Add(new SceneDefinition("Menu", "scenes/menu"));
            RecordingSceneOperation operation = new RecordingSceneOperation("Menu");
            TaskCompletionSource<ISceneOperation> completion =
                new TaskCompletionSource<ISceneOperation>();
            RecordingSceneLoader loader = new RecordingSceneLoader(operation)
            {
                PendingLoad = completion.Task
            };
            ISceneService service = CreateService(registry, loader);

            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                Task load = service.LoadAsync(
                    new SceneRequest("Menu", false, false),
                    cancellation.Token);
                Task queuedLoad = service.LoadAsync(
                    new SceneRequest("Menu", false, false),
                    cancellation.Token);
                Task shutdownTask = Task.CompletedTask;
                OperationCanceledException caught = null;
                try
                {
                    if (shutdown)
                    {
                        shutdownTask = ((IApplicationShutdownHandler)service).ShutdownAsync();
                        Assert.That(shutdownTask.IsCompleted, Is.False);
                    }
                    else
                    {
                        cancellation.Cancel();
                    }

                    completion.SetResult(operation);
                    try
                    {
                        await load;
                    }
                    catch (OperationCanceledException exception)
                    {
                        caught = exception;
                    }

                    await shutdownTask;
                    OperationCanceledException queuedFailure = null;
                    try
                    {
                        await queuedLoad;
                    }
                    catch (OperationCanceledException exception)
                    {
                        queuedFailure = exception;
                    }

                    Assert.That(caught, Is.Not.Null);
                    Assert.That(queuedFailure, Is.Not.Null);
                    Assert.That(loader.LoadCount, Is.EqualTo(1));
                    Assert.That(service.IsLoaded("Menu"), Is.False);
                    Assert.That(operation.ActivateCount, Is.Zero);
                    Assert.That(operation.UnloadCount, Is.EqualTo(1));
                    Assert.That(operation.LastUnloadToken.CanBeCanceled, Is.False);
                }
                finally
                {
                    completion.TrySetResult(operation);
                    await shutdownTask;
                    await _application.ShutdownAsync();
                }
            }
        }

        [Test]
        public async Task Service_WhenEntryRollbackAndCleanupFail_PreservesErrorsAndOwnership()
        {
            SceneRegistry registry = new SceneRegistry()
                .Add(new SceneDefinition("Menu", "scenes/menu"))
                .Add(new SceneDefinition("Target", "scenes/target"));
            InvalidOperationException entryFailure = new InvalidOperationException("enter failed");
            InvalidOperationException rollbackFailure = new InvalidOperationException("rollback failed");
            InvalidOperationException unloadFailure = new InvalidOperationException("unload failed");
            RecordingSceneOperation menu = new RecordingSceneOperation("Menu");
            RecordingSceneOperation target = new RecordingSceneOperation("Target")
            {
                EnterException = entryFailure,
                UnloadException = unloadFailure
            };
            ISceneService service = CreateService(
                registry,
                new RecordingSceneLoader(menu, target));

            try
            {
                await service.LoadAsync(new SceneRequest("Menu", true, true));
                menu.EnterException = rollbackFailure;
                AggregateException caught = null;
                try
                {
                    await service.LoadAsync(new SceneRequest("Target", true, true));
                }
                catch (AggregateException exception)
                {
                    caught = exception;
                }

                Assert.That(caught, Is.Not.Null);
                Assert.That(
                    caught.Flatten().InnerExceptions,
                    Is.EquivalentTo(new[] { entryFailure, rollbackFailure, unloadFailure }));
                Assert.That(service.IsLoaded("Target"), Is.True);
                Assert.That(service.IsEntered("Menu"), Is.False);
                Assert.That(service.IsEntered("Target"), Is.False);
                Assert.That(target.UnloadCount, Is.EqualTo(1));
                Assert.That(target.LastUnloadToken.CanBeCanceled, Is.False);

                target.UnloadException = null;
                await service.UnloadAsync("Target");
                Assert.That(service.IsLoaded("Target"), Is.False);
                Assert.That(target.UnloadCount, Is.EqualTo(2));
            }
            finally
            {
                target.UnloadException = null;
                await _application.ShutdownAsync();
            }
        }

        [Test]
        public async Task Service_WhenSameSceneLoadsOverlap_SharesOneOwnedOperation()
        {
            SceneRegistry registry = new SceneRegistry()
                .Add(new SceneDefinition("Menu", "scenes/menu"));
            RecordingSceneOperation operation = new RecordingSceneOperation("Menu");
            TaskCompletionSource<ISceneOperation> completion =
                new TaskCompletionSource<ISceneOperation>();
            RecordingSceneLoader loader = new RecordingSceneLoader(operation)
            {
                PendingLoad = completion.Task
            };
            ISceneService service = CreateService(registry, loader);
            SceneRequest request = new SceneRequest("Menu", false, false);
            Task first = service.LoadAsync(request);
            Task second = service.LoadAsync(request);

            try
            {
                Assert.That(first.IsCompleted, Is.False);
                Assert.That(second.IsCompleted, Is.False);
                Assert.That(loader.LoadCount, Is.EqualTo(1));

                completion.SetResult(operation);
                await Task.WhenAll(first, second);

                Assert.That(loader.LoadCount, Is.EqualTo(1));
                Assert.That(service.IsLoaded("Menu"), Is.True);
                await service.UnloadAsync("Menu");
                Assert.That(operation.UnloadCount, Is.EqualTo(1));
                Assert.That(service.IsLoaded("Menu"), Is.False);
            }
            finally
            {
                completion.TrySetResult(operation);
                await Task.WhenAll(first, second);
                await _application.ShutdownAsync();
            }
        }

        [Test]
        public async Task Shutdown_WhenUnloadFails_PreservesEarlierScenesAndRetriesOnlyOwnedScenes()
        {
            SceneRegistry registry = new SceneRegistry()
                .Add(new SceneDefinition("First", "scenes/first"))
                .Add(new SceneDefinition("Middle", "scenes/middle"))
                .Add(new SceneDefinition("Last", "scenes/last"));
            List<string> unloadOrder = new List<string>();
            InvalidOperationException firstFailure = new InvalidOperationException("first failed");
            InvalidOperationException lastFailure = new InvalidOperationException("last failed");
            RecordingSceneOperation first = new RecordingSceneOperation("First")
            {
                UnloadException = firstFailure,
                UnloadOrder = unloadOrder
            };
            RecordingSceneOperation middle = new RecordingSceneOperation("Middle")
            {
                UnloadOrder = unloadOrder
            };
            RecordingSceneOperation last = new RecordingSceneOperation("Last")
            {
                UnloadException = lastFailure,
                UnloadOrder = unloadOrder
            };
            ISceneService service = CreateService(
                registry,
                new RecordingSceneLoader(first, middle, last));
            IApplicationShutdownHandler shutdown = (IApplicationShutdownHandler)service;

            try
            {
                await service.LoadAsync(new SceneRequest("First", false, false));
                await service.LoadAsync(new SceneRequest("Middle", false, false));
                await service.LoadAsync(new SceneRequest("Last", false, false));
                AggregateException caught = null;
                try
                {
                    await shutdown.ShutdownAsync();
                }
                catch (AggregateException exception)
                {
                    caught = exception;
                }

                Assert.That(caught, Is.Not.Null);
                Assert.That(caught.InnerExceptions, Is.EqualTo(new[] { lastFailure }));
                Assert.That(unloadOrder, Is.EqualTo(new[] { "Last" }));
                Assert.That(service.IsLoaded("First"), Is.True);
                Assert.That(service.IsLoaded("Last"), Is.True);
                Assert.That(service.IsLoaded("Middle"), Is.True);
                Assert.That(first.UnloadCount, Is.Zero);
                Assert.That(middle.UnloadCount, Is.Zero);
                Assert.That(() => ((IDisposable)service).Dispose(), Throws.InvalidOperationException);
                Assert.That(first.LastUnloadToken.CanBeCanceled, Is.False);
                Assert.That(middle.LastUnloadToken.CanBeCanceled, Is.False);
                Assert.That(last.LastUnloadToken.CanBeCanceled, Is.False);

                last.UnloadException = null;
                unloadOrder.Clear();
                AggregateException retryFailure = Assert.ThrowsAsync<AggregateException>(
                    async () => await shutdown.ShutdownAsync());
                Assert.That(retryFailure.InnerExceptions, Is.EqualTo(new[] { firstFailure }));
                Assert.That(unloadOrder, Is.EqualTo(new[] { "Last", "Middle", "First" }));
                Assert.That(service.IsLoaded("Middle"), Is.False);
                Assert.That(service.IsLoaded("Last"), Is.False);

                first.UnloadException = null;
                unloadOrder.Clear();
                await shutdown.ShutdownAsync();
                await shutdown.ShutdownAsync();

                Assert.That(unloadOrder, Is.EqualTo(new[] { "First" }));
                Assert.That(service.IsLoaded("First"), Is.False);
                Assert.That(service.IsLoaded("Last"), Is.False);
                Assert.That(first.UnloadCount, Is.EqualTo(2));
                Assert.That(middle.UnloadCount, Is.EqualTo(1));
                Assert.That(last.UnloadCount, Is.EqualTo(2));
            }
            finally
            {
                first.UnloadException = null;
                last.UnloadException = null;
                await shutdown.ShutdownAsync();
                await _application.ShutdownAsync();
            }
        }

        [Test]
        public async Task ApplicationShutdown_WhenSceneUnloadFails_RetainsOwnerUntilRetryCompletes()
        {
            SceneRegistry registry = new SceneRegistry()
                .Add(new SceneDefinition("Menu", "scenes/menu"));
            RecordingSceneOperation operation = new RecordingSceneOperation("Menu")
            {
                UnloadException = new InvalidOperationException("retry unload")
            };
            ISceneService service = CreateService(registry, new RecordingSceneLoader(operation));
            try
            {
                await service.LoadAsync(new SceneRequest("Menu", false, false));
                Assert.ThrowsAsync<AggregateException>(
                    async () => await _application.ShutdownAsync());
                Assert.That(((IShutdownCleanupState)_application).HasPendingCleanup, Is.True);
                Assert.That(((IShutdownCleanupState)service).HasPendingCleanup, Is.True);
                Assert.That(() => _application.Dispose(), Throws.InvalidOperationException);
                Assert.That(
                    _application.Services.GetRequiredService<ISceneService>(),
                    Is.SameAs(service));

                operation.UnloadException = null;
                await _application.ShutdownAsync();
                await _application.ShutdownAsync();
                Assert.That(operation.UnloadCount, Is.EqualTo(2));
                Assert.That(((IShutdownCleanupState)_application).HasPendingCleanup, Is.False);
                Assert.That(((IShutdownCleanupState)service).HasPendingCleanup, Is.False);
            }
            finally
            {
                operation.UnloadException = null;
                await _application.ShutdownAsync();
            }
        }

        [TestCase("load")]
        [TestCase("activate")]
        [TestCase("prepare")]
        [TestCase("set-active")]
        [TestCase("unload")]
        public async Task Service_WhenAnotherSceneIsPreparing_SerializesSceneOperations(
            string queuedOperation)
        {
            SceneRegistry registry = new SceneRegistry()
                .Add(new SceneDefinition("Source", "scenes/source"))
                .Add(new SceneDefinition("Target", "scenes/target"))
                .Add(new SceneDefinition("Other", "scenes/other"));
            RecordingSceneOperation source = new RecordingSceneOperation("Source");
            RecordingSceneOperation target = new RecordingSceneOperation("Target");
            RecordingSceneOperation other = new RecordingSceneOperation("Other");
            RecordingSceneLoader loader = new RecordingSceneLoader(source, target, other);
            ISceneService service = CreateService(registry, loader);
            TaskCompletionSource<bool> preparation = new TaskCompletionSource<bool>();
            Task preparing = Task.CompletedTask;
            Task queued = Task.CompletedTask;

            try
            {
                await service.LoadAsync(new SceneRequest("Source", true, true));
                await service.LoadAsync(new SceneRequest("Target", false, false));
                target.PendingActivation = preparation.Task;
                preparing = service.PrepareAsync("Target", false);

                switch (queuedOperation)
                {
                    case "load":
                        queued = service.LoadAsync(new SceneRequest("Other", false, false));
                        break;
                    case "activate":
                        queued = service.ActivateContentAsync("Source");
                        break;
                    case "prepare":
                        queued = service.PrepareAsync("Source", false);
                        break;
                    case "set-active":
                        queued = service.SetAsActiveSceneAsync("Source");
                        break;
                    case "unload":
                        queued = service.UnloadAsync("Source");
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(queuedOperation));
                }

                Assert.That(preparing.IsCompleted, Is.False);
                Assert.That(queued.IsCompleted, Is.False);
                Assert.That(loader.LoadCount, Is.EqualTo(2));
                Assert.That(source.ActivateCount, Is.EqualTo(1));
                Assert.That(source.SetActiveCount, Is.EqualTo(1));
                Assert.That(source.UnloadCount, Is.Zero);
                Assert.That(service.IsEntered("Source"), Is.True);
                Assert.That(service.IsInitialized("Target"), Is.False);

                preparation.SetResult(true);
                await Task.WhenAll(preparing, queued);

                Assert.That(service.IsInitialized("Target"), Is.True);
                Assert.That(service.IsEntered("Target"), Is.False);
                Assert.That(loader.LoadCount, Is.EqualTo(queuedOperation == "load" ? 3 : 2));
                Assert.That(source.UnloadCount, Is.EqualTo(queuedOperation == "unload" ? 1 : 0));
                Assert.That(source.ActivateCount, Is.EqualTo(
                    queuedOperation == "activate" || queuedOperation == "prepare" ? 2 : 1));
                Assert.That(source.SetActiveCount, Is.EqualTo(queuedOperation == "set-active" ? 2 : 1));

                await service.SetAsActiveSceneAsync("Target");
                Assert.That(service.IsEntered("Target"), Is.True);
                Assert.That(service.IsEntered("Source"), Is.False);
                Assert.That(source.ExitCount, Is.EqualTo(queuedOperation == "unload" ? 0 : 1));
            }
            finally
            {
                preparation.TrySetResult(true);
                await Task.WhenAll(preparing, queued);
                await _application.ShutdownAsync();
            }
        }

        [Test]
        public void Module_WhenRegistryBecomesOwned_SealsConfiguration()
        {
            SceneRegistry registry = new SceneRegistry()
                .Add(new SceneDefinition("Menu", "scenes/menu"));
            SceneModule module = new SceneModule(registry);
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ISceneLoader>(
                new RecordingSceneLoader(new RecordingSceneOperation("Menu")));
            builder.Modules.Add(module);
            _application = builder.Build();

            Assert.That(module.Dependencies, Is.Empty);
            Assert.That(
                () => registry.Add(new SceneDefinition("Other", "scenes/other")),
                Throws.InvalidOperationException.With.Message.Contains("sealed"));
            Assert.That(
                () => module.ConfigureServices(null),
                Throws.ArgumentNullException);
        }

        private ISceneService CreateService(
            SceneRegistry registry,
            ISceneLoader loader)
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ISceneLoader>(loader);
            builder.Modules.Add(new SceneModule(registry));
            _application = builder.Build();
            return _application.Services.GetRequiredService<ISceneService>();
        }

        private sealed class RecordingSceneLoader : IProgressSceneLoader
        {
            private readonly Queue<ISceneOperation> _operations;

            public RecordingSceneLoader(params ISceneOperation[] operations)
            {
                _operations = new Queue<ISceneOperation>(operations);
            }

            public int LoadCount { get; private set; }

            public int ProgressLoadCount { get; private set; }

            public SceneDefinition LastDefinition { get; private set; }

            public IProgress<float> LastProgress { get; private set; }

            public Task<ISceneOperation> PendingLoad { get; set; }
            public Action<CancellationToken> OnLoad { get; set; }

            public Task<ISceneOperation> LoadAsync(
                SceneDefinition definition,
                CancellationToken cancellationToken = default)
            {
                LoadCount++;
                LastDefinition = definition;
                OnLoad?.Invoke(cancellationToken);
                return PendingLoad ?? Task.FromResult(_operations.Dequeue());
            }

            public Task<ISceneOperation> LoadAsync(
                SceneDefinition definition,
                IProgress<float> progress,
                CancellationToken cancellationToken = default)
            {
                LoadCount++;
                ProgressLoadCount++;
                LastDefinition = definition;
                LastProgress = progress;
                return Task.FromResult(_operations.Dequeue());
            }
        }

        private sealed class RecordingSceneOperation : ISceneOperation
        {
            public RecordingSceneOperation(string sceneId)
            {
                SceneId = sceneId;
            }

            public string SceneId { get; }

            public bool IsContentActivated { get; private set; }

            public bool IsInitialized { get; private set; }

            public bool IsEntered { get; private set; }

            public int ActivateCount { get; private set; }

            public int SetActiveCount { get; private set; }

            public int EnterCount { get; private set; }

            public int ExitCount { get; private set; }

            public int UnloadCount { get; private set; }

            public Exception EnterException { get; set; }

            public Exception ExitException { get; set; }

            public Exception UnloadException { get; set; }

            public CancellationToken LastUnloadToken { get; private set; }

            public List<string> UnloadOrder { get; set; }

            public Task PendingActivation { get; set; }

            public async Task ActivateContentAsync(
                CancellationToken cancellationToken = default)
            {
                ActivateCount++;
                if (PendingActivation != null)
                {
                    await PendingActivation;
                }

                cancellationToken.ThrowIfCancellationRequested();
                IsContentActivated = true;
                IsInitialized = true;
            }

            public Task SetAsActiveSceneAsync(
                CancellationToken cancellationToken = default)
            {
                SetActiveCount++;
                return Task.CompletedTask;
            }

            public Task EnterAsync(CancellationToken cancellationToken = default)
            {
                EnterCount++;
                IsInitialized = true;
                if (EnterException != null)
                {
                    throw EnterException;
                }

                IsEntered = true;
                return Task.CompletedTask;
            }

            public Task ExitAsync(CancellationToken cancellationToken = default)
            {
                ExitCount++;
                IsEntered = false;
                if (ExitException != null)
                {
                    throw ExitException;
                }
                return Task.CompletedTask;
            }

            public Task UnloadAsync(CancellationToken cancellationToken = default)
            {
                UnloadCount++;
                UnloadOrder?.Add(SceneId);
                LastUnloadToken = cancellationToken;
                if (UnloadException != null)
                {
                    throw UnloadException;
                }

                IsContentActivated = false;
                IsEntered = false;
                IsInitialized = false;
                return Task.CompletedTask;
            }
        }
    }
}
