using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Platforms.Unity.Bootstrap.Tests
{
    [TestFixture]
    public sealed class UnityApplicationBootstrapCompositionTests
    {
        private GameObject _rootObject;

        [TearDown]
        public void TearDown()
        {
            if (_rootObject == null)
            {
                return;
            }

            try
            {
                UnityApplicationBootstrap bootstrap = _rootObject.GetComponent<UnityApplicationBootstrap>();
                if (bootstrap != null)
                {
                    Assert.That(bootstrap.Application, Is.Null);
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(_rootObject);
                _rootObject = null;
            }
        }

        [Test]
        public void Context_WhenConstructed_PreservesOwnedUnityReferences()
        {
            _rootObject = new GameObject(nameof(UnityApplicationBootstrapCompositionTests));

            UnityApplicationContext context = new UnityApplicationContext(_rootObject, _rootObject.transform, true);

            Assert.That(context.Host, Is.SameAs(_rootObject));
            Assert.That(context.Root, Is.SameAs(_rootObject.transform));
            Assert.That(context.IsValidation, Is.True);
        }

        [Test]
        public void Context_WhenRequiredReferenceIsMissing_RejectsConstruction()
        {
            _rootObject = new GameObject(nameof(UnityApplicationBootstrapCompositionTests));

            Assert.Throws<ArgumentNullException>(() => new UnityApplicationContext(null, _rootObject.transform));
            Assert.Throws<ArgumentNullException>(() => new UnityApplicationContext(_rootObject, null));
        }

        [Test]
        public void ValidateComposition_WhenStartupOwnerIsMissing_RejectsBeforeInstall()
        {
            UnityApplicationBootstrap bootstrap = CreateBootstrap(0);
            RecordingInstaller installer = _rootObject.GetComponent<RecordingInstaller>();

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(bootstrap.ValidateComposition);

            StringAssert.Contains("exactly one", exception.Message);
            Assert.That(installer.InstallCount, Is.Zero);
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public void ValidateComposition_WhenStartupOwnersAreDuplicated_RejectsBeforeInstall()
        {
            UnityApplicationBootstrap bootstrap = CreateBootstrap(2);
            RecordingInstaller installer = _rootObject.GetComponent<RecordingInstaller>();

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(bootstrap.ValidateComposition);

            StringAssert.Contains("found 2", exception.Message);
            Assert.That(installer.InstallCount, Is.Zero);
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public void ValidateComposition_WhenRepeated_UsesValidationContextWithoutStartingOwner()
        {
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1);
            RecordingInstaller installer = _rootObject.GetComponent<RecordingInstaller>();
            TestStartupOwner startupOwner = _rootObject.GetComponent<TestStartupOwner>();

            bootstrap.ValidateComposition();
            bootstrap.ValidateComposition();

            Assert.That(installer.InstallCount, Is.EqualTo(2));
            Assert.That(installer.LastContext, Is.Not.Null);
            Assert.That(installer.LastContext.IsValidation, Is.True);
            Assert.That(installer.LastContext.Host, Is.SameAs(_rootObject));
            Assert.That(startupOwner.InitializeCount, Is.Zero);
            Assert.That(startupOwner.StartCount, Is.Zero);
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public void ValidateComposition_WhenInstallerFails_DoesNotCommitApplication()
        {
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1);
            RecordingInstaller installer = _rootObject.GetComponent<RecordingInstaller>();
            installer.InstallException = new InvalidOperationException("installer failed");

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(bootstrap.ValidateComposition);

            StringAssert.Contains("installer failed", exception.Message);
            Assert.That(installer.InstallCount, Is.EqualTo(1));
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public void ValidateComposition_WhenInstallerTypeIsDuplicated_RejectsBeforeInstall()
        {
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1);
            RecordingInstaller original = _rootObject.GetComponent<RecordingInstaller>();
            RecordingInstaller duplicate = _rootObject.AddComponent<RecordingInstaller>();

            InvalidOperationException exception = Assert.Throws<InvalidOperationException>(bootstrap.ValidateComposition);

            StringAssert.Contains("more than one installer", exception.Message);
            Assert.That(original.InstallCount, Is.Zero);
            Assert.That(duplicate.InstallCount, Is.Zero);
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public void ValidateComposition_WhenApplicationRootIsOutsideHost_RejectsBeforeInstall()
        {
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1);
            GameObject externalRoot = new GameObject("ExternalRoot");
            try
            {
                FieldInfo rootField = typeof(UnityApplicationBootstrap).GetField(
                    "applicationRoot",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                rootField.SetValue(bootstrap, externalRoot.transform);

                InvalidOperationException exception = Assert.Throws<InvalidOperationException>(bootstrap.ValidateComposition);

                StringAssert.Contains("Application root must be", exception.Message);
                Assert.That(_rootObject.GetComponent<RecordingInstaller>().InstallCount, Is.Zero);
                Assert.That(bootstrap.Application, Is.Null);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(externalRoot);
            }
        }

        [Test]
        public void ValidateComposition_WhenStartupOwnerIsInactive_DiscoversWithoutInitializing()
        {
            UnityApplicationBootstrap bootstrap = CreateBootstrap(0);
            GameObject child = new GameObject("InactiveOwner");
            child.transform.SetParent(_rootObject.transform);
            child.SetActive(false);
            TestStartupOwner owner = child.AddComponent<TestStartupOwner>();

            Assert.DoesNotThrow(bootstrap.ValidateComposition);

            Assert.That(owner.InitializeCount, Is.Zero);
            Assert.That(owner.StartCount, Is.Zero);
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public void RuntimeDiscovery_WhenHostAlsoBelongsToLoadedScene_YieldsConsumerOnce()
        {
            CreateBootstrap(1);
            TestStartupOwner owner = _rootObject.GetComponent<TestStartupOwner>();
            Type discoveryType = typeof(UnityApplicationBootstrap).Assembly.GetType(
                "UnityArchitect.Platforms.Unity.Bootstrap.BootstrapCompositionDiscovery",
                true);
            MethodInfo discover = discoveryType.GetMethod("DiscoverRuntimeConsumers", BindingFlags.Static | BindingFlags.NonPublic);
            IEnumerable<MonoBehaviour> consumers = (IEnumerable<MonoBehaviour>)discover.Invoke(null, new object[] { _rootObject, true });

            int count = 0;
            foreach (MonoBehaviour consumer in consumers)
            {
                if (ReferenceEquals(consumer, owner))
                {
                    count++;
                }
            }

            Assert.That(count, Is.EqualTo(1));
            Assert.That(owner.InitializeCount, Is.Zero);
        }

        [Test]
        public void ValidateComposition_WhenMultipleInstallersExist_PreservesDiscoveryOrder()
        {
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1);
            RecordingInstaller first = _rootObject.GetComponent<RecordingInstaller>();
            GameObject child = new GameObject("SecondInstaller");
            child.transform.SetParent(_rootObject.transform);
            AdditionalInstaller second = child.AddComponent<AdditionalInstaller>();
            List<string> calls = new List<string>();
            first.Configure = (builder, context) => calls.Add("first");
            second.Configure = (builder, context) => calls.Add("second");

            bootstrap.ValidateComposition();

            Assert.That(calls, Is.EqualTo(new[] { "first", "second" }));
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public void ValidateComposition_WhenInstallerFails_DoesNotExecuteLaterInstallers()
        {
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1);
            InvalidOperationException failure = new InvalidOperationException("installation failed");
            _rootObject.GetComponent<RecordingInstaller>().InstallException = failure;
            GameObject child = new GameObject("LaterInstaller");
            child.transform.SetParent(_rootObject.transform);
            AdditionalInstaller later = child.AddComponent<AdditionalInstaller>();
            later.Configure = (builder, context) => Assert.Fail("Later installer must not execute.");

            InvalidOperationException actual = Assert.Throws<InvalidOperationException>(bootstrap.ValidateComposition);

            Assert.That(actual, Is.SameAs(failure));
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public void ValidateComposition_WhenValidatorsAreRegistered_RunsInRegistrationOrder()
        {
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1);
            List<string> calls = new List<string>();
            _rootObject.GetComponent<RecordingInstaller>().Configure = (builder, context) =>
            {
                builder.Services.AddSingletonToCollection<IApplicationCompositionValidator>(
                    new CallbackValidator(() => calls.Add("first")));
                builder.Services.AddSingletonToCollection<IApplicationCompositionValidator>(
                    new CallbackValidator(() => calls.Add("second")));
            };

            bootstrap.ValidateComposition();

            Assert.That(calls, Is.EqualTo(new[] { "first", "second" }));
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public void ValidateComposition_WhenValidatorFails_DisposesOwnedServicesAndPreservesFailure()
        {
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1);
            DisposalProbe owned = new DisposalProbe();
            InvalidOperationException failure = new InvalidOperationException("validation failed");
            _rootObject.GetComponent<RecordingInstaller>().Configure = (builder, context) =>
            {
                builder.Services.AddSingleton<DisposalProbe>(_ => owned);
                builder.Services.AddSingletonToCollection<IApplicationCompositionValidator>(provider =>
                {
                    DisposalProbe service = provider.GetRequiredService<DisposalProbe>();
                    return new CallbackValidator(() =>
                    {
                        Assert.That(service.DisposeCount, Is.Zero);
                        throw failure;
                    });
                });
            };

            InvalidOperationException actual = Assert.Throws<InvalidOperationException>(bootstrap.ValidateComposition);

            Assert.That(actual, Is.SameAs(failure));
            Assert.That(owned.DisposeCount, Is.EqualTo(1));
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public void ValidateComposition_WhenValidatorResolutionFails_RollsBackOwnedServices()
        {
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1);
            DisposalProbe owned = new DisposalProbe();
            InvalidOperationException failure = new InvalidOperationException("validator resolution failed");
            _rootObject.GetComponent<RecordingInstaller>().Configure = (builder, context) =>
            {
                builder.Services.AddSingleton<DisposalProbe>(_ => owned);
                builder.Services.AddSingletonToCollection<IApplicationCompositionValidator>(provider =>
                {
                    provider.GetRequiredService<DisposalProbe>();
                    throw failure;
                });
            };

            InvalidOperationException actual = Assert.Throws<InvalidOperationException>(bootstrap.ValidateComposition);

            Assert.That(actual.InnerException, Is.SameAs(failure));
            Assert.That(owned.DisposeCount, Is.EqualTo(1));
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public void ValidateComposition_WhenSuccessful_DisposesValidationServices()
        {
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1);
            DisposalProbe owned = new DisposalProbe();
            _rootObject.GetComponent<RecordingInstaller>().Configure = (builder, context) =>
            {
                builder.Services.AddSingleton<DisposalProbe>(_ => owned);
                builder.Services.AddSingletonToCollection<IApplicationCompositionValidator>(provider =>
                {
                    DisposalProbe service = provider.GetRequiredService<DisposalProbe>();
                    return new CallbackValidator(() => Assert.That(service.DisposeCount, Is.Zero));
                });
            };

            bootstrap.ValidateComposition();

            Assert.That(owned.DisposeCount, Is.EqualTo(1));
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public void ValidateComposition_WhenValidationAndDisposalFail_PreservesBothFailures()
        {
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1);
            InvalidOperationException validationFailure = new InvalidOperationException("validation failed");
            InvalidOperationException disposalFailure = new InvalidOperationException("disposal failed");
            DisposalProbe owned = new DisposalProbe(disposalFailure);
            _rootObject.GetComponent<RecordingInstaller>().Configure = (builder, context) =>
            {
                builder.Services.AddSingleton<DisposalProbe>(_ => owned);
                builder.Services.AddSingletonToCollection<IApplicationCompositionValidator>(provider =>
                {
                    provider.GetRequiredService<DisposalProbe>();
                    return new CallbackValidator(() => throw validationFailure);
                });
            };

            AggregateException actual = Assert.Throws<AggregateException>(bootstrap.ValidateComposition);

            Assert.That(actual.Flatten().InnerExceptions, Is.EquivalentTo(new Exception[] { validationFailure, disposalFailure }));
            Assert.That(owned.DisposeCount, Is.EqualTo(1));
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public void ValidateComposition_RegistersContextLifetimeAndInitialSceneService()
        {
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1);
            UnityApplicationContext resolvedContext = null;
            IUnityApplicationLifetime resolvedLifetime = null;
            IInitialSceneReleaseService resolvedRelease = null;
            GameObject child = new GameObject("ApplicationRoot");
            child.transform.SetParent(_rootObject.transform);
            FieldInfo rootField = typeof(UnityApplicationBootstrap).GetField(
                "applicationRoot",
                BindingFlags.Instance | BindingFlags.NonPublic);
            rootField.SetValue(bootstrap, child.transform);
            RecordingInstaller installer = _rootObject.GetComponent<RecordingInstaller>();
            installer.Configure = (builder, context) =>
            {
                builder.Services.AddSingletonToCollection<IApplicationCompositionValidator>(provider =>
                    new CallbackValidator(() =>
                    {
                        resolvedContext = provider.GetRequiredService<UnityApplicationContext>();
                        resolvedLifetime = provider.GetRequiredService<IUnityApplicationLifetime>();
                        resolvedRelease = provider.GetRequiredService<IInitialSceneReleaseService>();
                    }));
            };

            bootstrap.ValidateComposition();

            Assert.That(resolvedContext, Is.SameAs(installer.LastContext));
            Assert.That(resolvedContext.Host, Is.SameAs(_rootObject));
            Assert.That(resolvedContext.Root, Is.SameAs(child.transform));
            Assert.That(resolvedContext.IsValidation, Is.True);
            Assert.That(resolvedLifetime, Is.Not.Null);
            Assert.That(resolvedLifetime, Is.Not.SameAs(bootstrap));
            Assert.That(resolvedRelease, Is.Not.Null);
            Assert.That(bootstrap.Application, Is.Null);
        }

        [TestCase(nameof(IUnityApplicationLifetime.WaitForStartupAsync))]
        [TestCase(nameof(IUnityApplicationLifetime.ShutdownAsync))]
        [TestCase(nameof(IInitialSceneReleaseService.ReleaseAsync))]
        public void ValidateComposition_WhenLifecycleOperationIsRequested_RejectsAndDisposes(string operation)
        {
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1);
            DisposalProbe owned = new DisposalProbe();
            TestStartupOwner owner = _rootObject.GetComponent<TestStartupOwner>();
            UnityEngine.SceneManagement.Scene scene = _rootObject.scene;
            RecordingInstaller installer = _rootObject.GetComponent<RecordingInstaller>();
            installer.Configure = (builder, context) =>
            {
                builder.Services.AddSingleton<DisposalProbe>(_ => owned);
                builder.Services.AddSingletonToCollection<IApplicationCompositionValidator>(provider =>
                {
                    provider.GetRequiredService<DisposalProbe>();
                    return new CallbackValidator(() =>
                    {
                        switch (operation)
                        {
                            case nameof(IUnityApplicationLifetime.WaitForStartupAsync):
                                provider.GetRequiredService<IUnityApplicationLifetime>().WaitForStartupAsync().GetAwaiter().GetResult();
                                break;
                            case nameof(IUnityApplicationLifetime.ShutdownAsync):
                                provider.GetRequiredService<IUnityApplicationLifetime>().ShutdownAsync().GetAwaiter().GetResult();
                                break;
                            case nameof(IInitialSceneReleaseService.ReleaseAsync):
                                provider.GetRequiredService<IInitialSceneReleaseService>().ReleaseAsync().GetAwaiter().GetResult();
                                break;
                            default:
                                Assert.Fail("Unknown lifecycle operation.");
                                break;
                        }
                    });
                });
            };

            InvalidOperationException failure = Assert.Throws<InvalidOperationException>(bootstrap.ValidateComposition);

            StringAssert.Contains("composition validation", failure.Message);
            Assert.That(owned.DisposeCount, Is.EqualTo(1));
            Assert.That(scene.isLoaded, Is.True);
            Assert.That(owner.InitializeCount, Is.Zero);
            Assert.That(owner.StartCount, Is.Zero);
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public void ValidateComposition_WhenReadingInitialSceneState_ReportsActualStateWithoutReleasing()
        {
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1);
            UnityEngine.SceneManagement.Scene scene = _rootObject.scene;
            bool? released = null;
            _rootObject.GetComponent<RecordingInstaller>().Configure = (builder, context) =>
            {
                builder.Services.AddSingletonToCollection<IApplicationCompositionValidator>(provider =>
                    new CallbackValidator(() => released = provider.GetRequiredService<IInitialSceneReleaseService>().IsReleased));
            };

            bootstrap.ValidateComposition();

            Assert.That(released, Is.EqualTo(!scene.IsValid() || !scene.isLoaded));
            Assert.That(scene.isLoaded, Is.True);
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public void ValidateComposition_WhenRepeated_KeepsValidationLifetimeIndependent()
        {
            UnityApplicationBootstrap bootstrap = CreateBootstrap(1);
            List<IUnityApplicationLifetime> lifetimes = new List<IUnityApplicationLifetime>();
            TestStartupOwner owner = _rootObject.GetComponent<TestStartupOwner>();
            _rootObject.GetComponent<RecordingInstaller>().Configure = (builder, context) =>
            {
                builder.Services.AddSingletonToCollection<IApplicationCompositionValidator>(provider =>
                    new CallbackValidator(() => lifetimes.Add(provider.GetRequiredService<IUnityApplicationLifetime>())));
            };

            bootstrap.ValidateComposition();
            bootstrap.ValidateComposition();

            Assert.That(lifetimes.Count, Is.EqualTo(2));
            Assert.That(lifetimes[0], Is.Not.SameAs(lifetimes[1]));
            Assert.That(lifetimes[0], Is.Not.SameAs(bootstrap));
            Assert.That(lifetimes[1], Is.Not.SameAs(bootstrap));
            Assert.That(owner.InitializeCount, Is.Zero);
            Assert.That(owner.StartCount, Is.Zero);
            Assert.That(bootstrap.Application, Is.Null);
            Assert.Throws<InvalidOperationException>(() => bootstrap.WaitForStartupAsync());
        }

        private sealed class AdditionalInstaller : UnityApplicationInstaller
        {
            public Action<ApplicationBuilder, UnityApplicationContext> Configure { get; set; }

            public override void Install(ApplicationBuilder builder, UnityApplicationContext context)
            {
                Configure?.Invoke(builder, context);
            }
        }

        private sealed class CallbackValidator : IApplicationCompositionValidator
        {
            private readonly Action _validate;

            public CallbackValidator(Action validate)
            {
                _validate = validate;
            }

            public void Validate()
            {
                _validate();
            }
        }

        private sealed class DisposalProbe : IDisposable
        {
            private readonly Exception _failure;

            public int DisposeCount { get; private set; }

            public DisposalProbe(Exception failure = null)
            {
                _failure = failure;
            }

            public void Dispose()
            {
                DisposeCount++;
                if (_failure != null)
                {
                    throw _failure;
                }
            }
        }

        private UnityApplicationBootstrap CreateBootstrap(int startupOwnerCount)
        {
            _rootObject = new GameObject(nameof(UnityApplicationBootstrapCompositionTests));
            _rootObject.AddComponent<RecordingInstaller>();

            for (int index = 0; index < startupOwnerCount; index++)
            {
                _rootObject.AddComponent<TestStartupOwner>();
            }

            return _rootObject.AddComponent<UnityApplicationBootstrap>();
        }

        private sealed class RecordingInstaller : UnityApplicationInstaller
        {
            public Exception InstallException { get; set; }
            public Action<ApplicationBuilder, UnityApplicationContext> Configure { get; set; }

            public int InstallCount { get; private set; }

            public UnityApplicationContext LastContext { get; private set; }

            public override void Install(ApplicationBuilder builder, UnityApplicationContext context)
            {
                InstallCount++;
                LastContext = context;

                if (InstallException != null)
                {
                    throw InstallException;
                }

                Configure?.Invoke(builder, context);
            }
        }

        private sealed class TestStartupOwner : MonoBehaviour, IUnityApplicationStartConsumer
        {
            public int InitializeCount { get; private set; }

            public int StartCount { get; private set; }

            public void Initialize(IServiceProvider serviceProvider)
            {
                InitializeCount++;
            }

            public UniTask StartApplicationAsync(CancellationToken cancellationToken = default)
            {
                StartCount++;
                return UniTask.CompletedTask;
            }
        }
    }
}
