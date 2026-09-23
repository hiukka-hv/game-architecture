using System;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
using UnityArchitect.Core.Application;

namespace UnityArchitect.Platforms.Unity.Scene.Tests
{
    [TestFixture]
    public sealed class UnitySceneOperationTests
    {
        private static readonly FieldInfo SceneRootField =
            typeof(UnitySceneOperation).GetField(
                "_sceneRoot",
                BindingFlags.Instance | BindingFlags.NonPublic);

        [Test]
        public async Task UnloadAsync_WhenSceneRootShutdownFails_ReportsFailureBeforeUnload()
        {
            AsyncOperationHandle<SceneInstance> handle =
                Addressables.ResourceManager
                    .CreateCompletedOperation(
                        default(SceneInstance),
                        null);
            FailingSceneRoot root = new FailingSceneRoot();

            try
            {
                Assert.That(handle.Status, Is.EqualTo(AsyncOperationStatus.Succeeded));
                Assert.That(SceneRootField, Is.Not.Null);

                UnitySceneOperation operation =
                    new UnitySceneOperation(
                        "test-scene",
                        handle,
                        new EmptyServiceProvider());
                SceneRootField.SetValue(operation, root);

                InvalidOperationException failure = null;

                try
                {
                    await operation.UnloadAsync();
                }
                catch (InvalidOperationException caught)
                {
                    failure = caught;
                }

                Assert.That(failure, Is.SameAs(root.Failure));
                Assert.That(root.ShutdownCount, Is.EqualTo(1));
                Assert.That(handle.IsValid(), Is.True);
                Assert.That(operation.IsInitialized, Is.False);
            }
            finally
            {
                if (handle.IsValid())
                {
                    Addressables.Release(handle);
                }
            }
        }

        [Test]
        public async Task UnloadAsync_WhenRootCleanupIsPending_RetainsRootForRetry()
        {
            AsyncOperationHandle<SceneInstance> handle =
                Addressables.ResourceManager.CreateCompletedOperation(
                    default(SceneInstance),
                    null);
            PendingSceneRoot root = new PendingSceneRoot();

            try
            {
                UnitySceneOperation operation = new UnitySceneOperation(
                    "test-scene",
                    handle,
                    new EmptyServiceProvider());
                SceneRootField.SetValue(operation, root);

                InvalidOperationException firstFailure = null;
                try
                {
                    await operation.UnloadAsync();
                }
                catch (InvalidOperationException exception)
                {
                    firstFailure = exception;
                }

                Assert.That(firstFailure, Is.Not.Null);
                Assert.That(SceneRootField.GetValue(operation), Is.SameAs(root));
                Assert.That(handle.IsValid(), Is.True);

                InvalidOperationException secondFailure = null;
                try
                {
                    await operation.UnloadAsync();
                }
                catch (InvalidOperationException exception)
                {
                    secondFailure = exception;
                }

                Assert.That(secondFailure, Is.Not.Null);
                Assert.That(root.ShutdownCount, Is.EqualTo(2));
                Assert.That(SceneRootField.GetValue(operation), Is.SameAs(root));
                Assert.That(handle.IsValid(), Is.True);
            }
            finally
            {
                if (handle.IsValid())
                {
                    Addressables.Release(handle);
                }
            }
        }

        [Test]
        public async Task UnloadAsync_WhenShutdownReturnsWithPendingCleanup_DoesNotUnload()
        {
            AsyncOperationHandle<SceneInstance> handle =
                Addressables.ResourceManager.CreateCompletedOperation(
                    default(SceneInstance),
                    null);
            PendingSceneRoot root = new PendingSceneRoot
            {
                FailShutdown = false
            };

            try
            {
                UnitySceneOperation operation = new UnitySceneOperation(
                    "test-scene",
                    handle,
                    new EmptyServiceProvider());
                SceneRootField.SetValue(operation, root);

                InvalidOperationException failure = null;
                try
                {
                    await operation.UnloadAsync();
                }
                catch (InvalidOperationException exception)
                {
                    failure = exception;
                }

                Assert.That(failure, Is.Not.Null);
                Assert.That(failure.Message, Does.Contain("still owns cleanup"));
                Assert.That(root.ShutdownCount, Is.EqualTo(1));
                Assert.That(SceneRootField.GetValue(operation), Is.SameAs(root));
                Assert.That(handle.IsValid(), Is.True);
            }
            finally
            {
                if (handle.IsValid())
                {
                    Addressables.Release(handle);
                }
            }
        }

        private sealed class EmptyServiceProvider : IServiceProvider
        {
            public object GetService(Type serviceType)
            {
                return null;
            }
        }

        private sealed class FailingSceneRoot : ISceneRoot
        {
            public InvalidOperationException Failure { get; } =
                new InvalidOperationException("scene root shutdown failed");

            public int ShutdownCount { get; private set; }

            public bool IsInitialized => true;

            public bool IsEntered => false;

            public UniTask InitializeAsync(
                IServiceProvider serviceProvider,
                CancellationToken cancellationToken = default)
            {
                return UniTask.CompletedTask;
            }

            public UniTask EnterAsync(
                CancellationToken cancellationToken = default)
            {
                return UniTask.CompletedTask;
            }

            public UniTask ExitAsync(
                CancellationToken cancellationToken = default)
            {
                return UniTask.CompletedTask;
            }

            public UniTask ShutdownAsync(
                CancellationToken cancellationToken = default)
            {
                ShutdownCount++;
                return UniTask.FromException(Failure);
            }
        }

        private sealed class PendingSceneRoot :
            ISceneRoot,
            IShutdownCleanupState
        {
            public bool HasPendingCleanup => true;

            public int ShutdownCount { get; private set; }

            public bool FailShutdown { get; set; } = true;

            public bool IsInitialized => true;

            public bool IsEntered => false;

            public UniTask InitializeAsync(
                IServiceProvider serviceProvider,
                CancellationToken cancellationToken = default)
            {
                return UniTask.CompletedTask;
            }

            public UniTask EnterAsync(
                CancellationToken cancellationToken = default)
            {
                return UniTask.CompletedTask;
            }

            public UniTask ExitAsync(
                CancellationToken cancellationToken = default)
            {
                return UniTask.CompletedTask;
            }

            public UniTask ShutdownAsync(
                CancellationToken cancellationToken = default)
            {
                ShutdownCount++;
                return FailShutdown
                    ? UniTask.FromException(
                        new InvalidOperationException("cleanup pending"))
                    : UniTask.CompletedTask;
            }
        }
    }
}
