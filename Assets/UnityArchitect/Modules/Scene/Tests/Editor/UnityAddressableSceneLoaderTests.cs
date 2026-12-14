using System;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.AddressableAssets;
using UnityEngine.ResourceManagement;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;

namespace UnityArchitect.Platforms.Unity.Scene.Tests
{
    [TestFixture]
    public sealed class UnityAddressableSceneLoaderTests
    {
        [Test]
        public async Task CleanupUncommittedLoadAsync_WhenLoadFailed_CallsReleaseOnce()
        {
            // Addressables logs a failed operation through its exception handler, on its own schedule; mute it here,
            // since the failure is the test's input, so the result does not depend on when it runs.
            Action<AsyncOperationHandle, Exception> previousHandler = ResourceManager.ExceptionHandler;
            ResourceManager.ExceptionHandler = (_, _) => { };
            AsyncOperationHandle<SceneInstance> handle =
                Addressables.ResourceManager
                    .CreateCompletedOperationWithException<SceneInstance>(
                        default,
                        new InvalidOperationException("load failed"));
            AsyncOperationHandle<SceneInstance> releasedHandle = default;
            int releaseCount = 0;

            try
            {
                Assert.That(handle.IsDone, Is.True);
                Assert.That(handle.IsValid(), Is.True);
                Assert.That(
                    handle.Status,
                    Is.EqualTo(AsyncOperationStatus.Failed));

                await UnityAddressableSceneLoader
                    .CleanupUncommittedLoadAsync(
                        handle,
                        released =>
                        {
                            releaseCount++;
                            releasedHandle = released;
                        });

                Assert.That(releaseCount, Is.EqualTo(1));
                Assert.That(releasedHandle, Is.EqualTo(handle));
            }
            finally
            {
                if (handle.IsValid())
                {
                    Addressables.Release(handle);
                }

                ResourceManager.ExceptionHandler = previousHandler;
            }
        }
    }
}
