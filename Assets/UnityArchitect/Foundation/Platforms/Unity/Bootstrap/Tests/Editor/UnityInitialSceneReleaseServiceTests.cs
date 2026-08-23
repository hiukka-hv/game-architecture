using System;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Platforms.Unity.Bootstrap.Tests
{
    [TestFixture]
    public sealed class UnityInitialSceneReleaseServiceTests
    {
        private static readonly MethodInfo AwakeMethod =
            typeof(UnityApplicationBootstrap).GetMethod(
                "Awake",
                BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly FieldInfo DontDestroyOnLoadField =
            typeof(UnityApplicationBootstrap).GetField(
                "dontDestroyOnLoad",
                BindingFlags.Instance | BindingFlags.NonPublic);

        private GameObject _rootObject;
        private UnityApplicationBootstrap _bootstrap;
        private IInitialSceneReleaseService _releaseService;

        [SetUp]
        public void SetUp()
        {
            _rootObject =
                new GameObject(
                    nameof(UnityInitialSceneReleaseServiceTests));
            _rootObject.AddComponent<TestInstaller>();
            _rootObject.AddComponent<TestStartupOwner>();
            _bootstrap =
                _rootObject.AddComponent<UnityApplicationBootstrap>();

            DontDestroyOnLoadField.SetValue(
                _bootstrap,
                false);
            InvokeAwake(_bootstrap);

            _releaseService =
                _bootstrap.Application.Services
                    .GetRequiredService<IInitialSceneReleaseService>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_rootObject != null)
            {
                UnityEngine.Object.DestroyImmediate(
                    _rootObject);
                _rootObject = null;
                _bootstrap = null;
                _releaseService = null;
            }
        }

        [Test]
        public void IsReleased_WhenInitialSceneIsLoaded_ReturnsFalse()
        {
            Assert.That(_releaseService.IsReleased, Is.False);
        }

        [Test]
        public void ReleaseAsync_WhenCallerIsAlreadyCancelled_DoesNotBeginRelease()
        {
            using (CancellationTokenSource cancellationSource =
                   new CancellationTokenSource())
            {
                cancellationSource.Cancel();

                Assert.Throws<OperationCanceledException>(
                    () =>
                        _releaseService.ReleaseAsync(
                            cancellationSource.Token));
            }

            Assert.That(_releaseService.IsReleased, Is.False);
        }

        [Test]
        public void ReleaseAsync_WhenInitialSceneIsActive_RejectsRelease()
        {
            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(
                    () => _releaseService.ReleaseAsync());

            StringAssert.Contains("still the active scene", exception.Message);
            Assert.That(_releaseService.IsReleased, Is.False);
        }

        private static void InvokeAwake(
            UnityApplicationBootstrap bootstrap)
        {
            try
            {
                AwakeMethod.Invoke(
                    bootstrap,
                    Array.Empty<object>());
            }
            catch (TargetInvocationException exception)
                when (exception.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(
                    exception.InnerException)
                    .Throw();
            }
        }

        private sealed class TestInstaller :
            UnityApplicationInstaller
        {
            public override void Install(
                ApplicationBuilder builder,
                UnityApplicationContext context)
            {
            }
        }

        private sealed class TestStartupOwner :
            MonoBehaviour,
            IUnityApplicationStartConsumer
        {
            public void Initialize(
                IServiceProvider serviceProvider)
            {
            }

            public UniTask StartApplicationAsync(
                CancellationToken cancellationToken = default)
            {
                return UniTask.CompletedTask;
            }
        }
    }
}
