using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace UnityArchitect.Platforms.Unity.MVP.Tests
{
    [TestFixture]
    [Category("Integration")]
    public sealed class ViewRootUnityLifecycleTests
    {
        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (Application.isPlaying)
            {
                yield return new ExitPlayMode();
            }
        }

        [UnityTest]
        public IEnumerator UnityMessages_WhenObjectTogglesAndDestroys_DrivePresenterLifecycle()
        {
            yield return new EnterPlayMode();

            GameObject owner = new GameObject("ViewRoot Lifecycle Owner");
            owner.SetActive(false);
            ViewRoot viewRoot = owner.AddComponent<ViewRoot>();
            RecordingBinder binder = owner.AddComponent<RecordingBinder>();
            RecordingPresenter presenter = new RecordingPresenter();
            binder.Presenter = presenter;
            SetBinders(viewRoot, binder);

            viewRoot.Initialize(new EmptyServiceProvider());
            viewRoot.Enter();

            Assert.That(presenter.InitializeCount, Is.EqualTo(1));
            Assert.That(presenter.ActivateCount, Is.Zero);

            owner.SetActive(true);
            yield return null;

            Assert.That(presenter.ActivateCount, Is.EqualTo(1));
            Assert.That(presenter.DeactivateCount, Is.Zero);

            owner.SetActive(false);
            yield return null;

            Assert.That(presenter.DeactivateCount, Is.EqualTo(1));

            owner.SetActive(true);
            yield return null;

            Assert.That(presenter.ActivateCount, Is.EqualTo(2));

            UnityEngine.Object.Destroy(owner);
            yield return null;

            Assert.That(presenter.DeactivateCount, Is.EqualTo(2));
            Assert.That(presenter.DisposeCount, Is.EqualTo(1));
            Assert.That(presenter.IsDisposed, Is.True);
        }

        private static void SetBinders(
            ViewRoot viewRoot,
            params PresenterBinder[] binders)
        {
            FieldInfo field = typeof(ViewRoot).GetField(
                "binders",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            field.SetValue(viewRoot, binders);
        }

        private sealed class EmptyServiceProvider : IServiceProvider
        {
            public object GetService(Type serviceType)
            {
                return null;
            }
        }

        private sealed class RecordingBinder : PresenterBinder
        {
            public IPresenter Presenter { get; set; }

            protected override IPresenter CreatePresenter(
                IServiceProvider serviceProvider)
            {
                return Presenter;
            }
        }

        private sealed class RecordingPresenter : IPresenter
        {
            public bool IsInitialized { get; private set; }

            public bool IsActive { get; private set; }

            public bool IsDisposed { get; private set; }

            public int InitializeCount { get; private set; }

            public int ActivateCount { get; private set; }

            public int DeactivateCount { get; private set; }

            public int DisposeCount { get; private set; }

            public void Initialize()
            {
                InitializeCount++;
                IsInitialized = true;
            }

            public void Activate()
            {
                ActivateCount++;
                IsActive = true;
            }

            public void Deactivate()
            {
                DeactivateCount++;
                IsActive = false;
            }

            public void Dispose()
            {
                DisposeCount++;
                IsInitialized = false;
                IsActive = false;
                IsDisposed = true;
            }
        }
    }
}
