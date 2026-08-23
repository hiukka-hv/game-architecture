using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Core.Application;

namespace UnityArchitect.Platforms.Unity.Bootstrap.Tests
{
    [TestFixture]
    public sealed class UnityApplicationBootstrapCompositionTests
    {
        private GameObject _rootObject;

        [TearDown]
        public void TearDown()
        {
            if (_rootObject != null)
            {
                UnityEngine.Object.DestroyImmediate(
                    _rootObject);
                _rootObject = null;
            }
        }

        [Test]
        public void Context_WhenConstructed_PreservesOwnedUnityReferences()
        {
            _rootObject =
                new GameObject(
                    nameof(UnityApplicationBootstrapCompositionTests));

            UnityApplicationContext context =
                new UnityApplicationContext(
                    _rootObject,
                    _rootObject.transform,
                    true);

            Assert.That(context.Host, Is.SameAs(_rootObject));
            Assert.That(context.Root, Is.SameAs(_rootObject.transform));
            Assert.That(context.IsValidation, Is.True);
        }

        [Test]
        public void Context_WhenRequiredReferenceIsMissing_RejectsConstruction()
        {
            _rootObject =
                new GameObject(
                    nameof(UnityApplicationBootstrapCompositionTests));

            Assert.Throws<ArgumentNullException>(
                () =>
                    new UnityApplicationContext(
                        null,
                        _rootObject.transform));
            Assert.Throws<ArgumentNullException>(
                () =>
                    new UnityApplicationContext(
                        _rootObject,
                        null));
        }

        [Test]
        public void ValidateComposition_WhenStartupOwnerIsMissing_RejectsBeforeInstall()
        {
            UnityApplicationBootstrap bootstrap =
                CreateBootstrap(0);
            RecordingInstaller installer =
                _rootObject.GetComponent<RecordingInstaller>();

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(
                    bootstrap.ValidateComposition);

            StringAssert.Contains("exactly one", exception.Message);
            Assert.That(installer.InstallCount, Is.Zero);
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public void ValidateComposition_WhenStartupOwnersAreDuplicated_RejectsBeforeInstall()
        {
            UnityApplicationBootstrap bootstrap =
                CreateBootstrap(2);
            RecordingInstaller installer =
                _rootObject.GetComponent<RecordingInstaller>();

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(
                    bootstrap.ValidateComposition);

            StringAssert.Contains("found 2", exception.Message);
            Assert.That(installer.InstallCount, Is.Zero);
            Assert.That(bootstrap.Application, Is.Null);
        }

        [Test]
        public void ValidateComposition_WhenRepeated_UsesValidationContextWithoutStartingOwner()
        {
            UnityApplicationBootstrap bootstrap =
                CreateBootstrap(1);
            RecordingInstaller installer =
                _rootObject.GetComponent<RecordingInstaller>();
            TestStartupOwner startupOwner =
                _rootObject.GetComponent<TestStartupOwner>();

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
            UnityApplicationBootstrap bootstrap =
                CreateBootstrap(1);
            RecordingInstaller installer =
                _rootObject.GetComponent<RecordingInstaller>();
            installer.InstallException =
                new InvalidOperationException("installer failed");

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(
                    bootstrap.ValidateComposition);

            StringAssert.Contains("installer failed", exception.Message);
            Assert.That(installer.InstallCount, Is.EqualTo(1));
            Assert.That(bootstrap.Application, Is.Null);
        }

        private UnityApplicationBootstrap CreateBootstrap(
            int startupOwnerCount)
        {
            _rootObject =
                new GameObject(
                    nameof(UnityApplicationBootstrapCompositionTests));
            _rootObject.AddComponent<RecordingInstaller>();

            for (int index = 0;
                 index < startupOwnerCount;
                 index++)
            {
                _rootObject.AddComponent<TestStartupOwner>();
            }

            return _rootObject.AddComponent<UnityApplicationBootstrap>();
        }

        private sealed class RecordingInstaller :
            UnityApplicationInstaller
        {
            public Exception InstallException { get; set; }

            public int InstallCount { get; private set; }

            public UnityApplicationContext LastContext { get; private set; }

            public override void Install(
                ApplicationBuilder builder,
                UnityApplicationContext context)
            {
                InstallCount++;
                LastContext = context;

                if (InstallException != null)
                {
                    throw InstallException;
                }
            }
        }

        private sealed class TestStartupOwner :
            MonoBehaviour,
            IUnityApplicationStartConsumer
        {
            public int InitializeCount { get; private set; }

            public int StartCount { get; private set; }

            public void Initialize(
                IServiceProvider serviceProvider)
            {
                InitializeCount++;
            }

            public UniTask StartApplicationAsync(
                CancellationToken cancellationToken = default)
            {
                StartCount++;
                return UniTask.CompletedTask;
            }
        }
    }
}
