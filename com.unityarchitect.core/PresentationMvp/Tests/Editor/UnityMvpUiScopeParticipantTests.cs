using System;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.MVP;
using UnityArchitect.Platforms.Unity.Presentation;

namespace UnityArchitect.Platforms.Unity.Presentation.MVP.Tests
{
    public sealed class UnityMvpUiScopeParticipantTests
    {
        private GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root != null)
            {
                UnityEngine.Object.DestroyImmediate(_root);
            }
        }

        [Test]
        public void UiScope_DiscoversAndDrivesViewRootLifecycle()
        {
            SetupRoot(out UnityUIScope uiScope, out RecordingBinder binder);

            uiScope.Initialize(new EmptyServiceProvider());
            uiScope.Enter();
            uiScope.Exit();
            uiScope.Dispose();

            Assert.That(uiScope.ParticipantCount, Is.Zero);
            Assert.That(binder.Presenter.InitializeCount, Is.EqualTo(1));
            Assert.That(binder.Presenter.ActivateCount, Is.EqualTo(1));
            Assert.That(binder.Presenter.DeactivateCount, Is.EqualTo(1));
            Assert.That(binder.Presenter.DisposeCount, Is.EqualTo(1));
        }

        [Test]
        public void RepeatedLifecycleCalls_AreIdempotent()
        {
            SetupRoot(out UnityUIScope uiScope, out RecordingBinder binder);

            uiScope.Initialize(new EmptyServiceProvider());
            uiScope.Initialize(new EmptyServiceProvider());
            uiScope.Enter();
            uiScope.Enter();
            uiScope.Exit();
            uiScope.Exit();
            uiScope.Dispose();
            uiScope.Dispose();

            Assert.That(binder.Presenter.InitializeCount, Is.EqualTo(1));
            Assert.That(binder.Presenter.ActivateCount, Is.EqualTo(1));
            Assert.That(binder.Presenter.DeactivateCount, Is.EqualTo(1));
            Assert.That(binder.Presenter.DisposeCount, Is.EqualTo(1));
        }

        [Test]
        public void Initialize_WithNullServiceProvider_Throws()
        {
            SetupRoot(out _, out _, out UnityMvpUiScopeParticipant participant);

            Assert.Throws<ArgumentNullException>(() =>
                participant.Initialize(null));
        }

        [Test]
        public void Enter_BeforeInitialize_Throws()
        {
            SetupRoot(out _, out _, out UnityMvpUiScopeParticipant participant);

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(() => participant.Enter());

            StringAssert.Contains("initialized", exception.Message);
        }

        [Test]
        public void Dispose_BeforeInitialize_IsIdempotentAndRejectsReuse()
        {
            SetupRoot(out _, out _, out UnityMvpUiScopeParticipant participant);

            participant.Dispose();
            participant.Dispose();

            Assert.Throws<ObjectDisposedException>(() =>
                participant.Initialize(new EmptyServiceProvider()));
            Assert.Throws<ObjectDisposedException>(() => participant.Enter());
        }

        [Test]
        public void NestedUiScopes_DiscoverOnlyNearestParticipant()
        {
            _root = new GameObject("OuterUiRoot");
            UnityUIScope outerScope = _root.AddComponent<UnityUIScope>();
            AddMvpParticipant(_root, out _);

            GameObject inner = new GameObject("InnerUiRoot");
            inner.transform.SetParent(_root.transform, false);
            UnityUIScope innerScope = inner.AddComponent<UnityUIScope>();
            AddMvpParticipant(inner, out _);

            EmptyServiceProvider services = new EmptyServiceProvider();
            outerScope.Initialize(services);
            innerScope.Initialize(services);

            Assert.That(outerScope.ParticipantCount, Is.EqualTo(1));
            Assert.That(innerScope.ParticipantCount, Is.EqualTo(1));
        }

        [Test]
        public void Initialize_WithViewRootFromAnotherObject_FailsClosed()
        {
            _root = new GameObject("UiRoot");
            UnityUIScope uiScope = _root.AddComponent<UnityUIScope>();
            UnityMvpUiScopeParticipant participant =
                _root.AddComponent<UnityMvpUiScopeParticipant>();

            GameObject foreign = new GameObject("ForeignViewRoot");
            foreign.transform.SetParent(_root.transform, false);
            ViewRoot foreignViewRoot = foreign.AddComponent<ViewRoot>();
            SetObjectReference(participant, "viewRoot", foreignViewRoot);

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(() =>
                uiScope.Initialize(new EmptyServiceProvider()));

            StringAssert.Contains("own GameObject", exception.Message);
            Assert.That(foreignViewRoot.IsDisposed, Is.False);
            Assert.Throws<ObjectDisposedException>(() =>
                participant.Initialize(new EmptyServiceProvider()));
        }

        [Test]
        public void Enter_WhenPresenterActivationFails_RollsBack()
        {
            SetupRoot(out UnityUIScope uiScope, out RecordingBinder binder);
            binder.ThrowOnActivate = true;
            uiScope.Initialize(new EmptyServiceProvider());

            Assert.Throws<InvalidOperationException>(() => uiScope.Enter());

            Assert.That(binder.Presenter.ActivateCount, Is.EqualTo(1));
            Assert.That(binder.Presenter.DeactivateCount, Is.EqualTo(1));
            Assert.That(binder.Presenter.IsActive, Is.False);
            uiScope.Dispose();
            Assert.That(binder.Presenter.DisposeCount, Is.EqualTo(1));
        }

        private void SetupRoot(
            out UnityUIScope uiScope,
            out RecordingBinder binder)
        {
            SetupRoot(out uiScope, out binder, out _);
        }

        private void SetupRoot(
            out UnityUIScope uiScope,
            out RecordingBinder binder,
            out UnityMvpUiScopeParticipant participant)
        {
            _root = new GameObject("UiRoot");
            uiScope = _root.AddComponent<UnityUIScope>();
            participant = AddMvpParticipant(_root, out binder);
        }

        private static UnityMvpUiScopeParticipant AddMvpParticipant(
            GameObject owner,
            out RecordingBinder binder)
        {
            ViewRoot viewRoot = owner.AddComponent<ViewRoot>();
            binder = owner.AddComponent<RecordingBinder>();
            UnityMvpUiScopeParticipant participant =
                owner.AddComponent<UnityMvpUiScopeParticipant>();
            SetArrayReference(viewRoot, "binders", binder);
            SetObjectReference(participant, "viewRoot", viewRoot);
            Assert.That(participant.ViewRoot, Is.SameAs(viewRoot));
            Assert.That(participant.Order, Is.EqualTo(100));
            return participant;
        }

        private static void SetArrayReference(
            UnityEngine.Object target,
            string propertyName,
            UnityEngine.Object value)
        {
            SerializedObject serialized = new SerializedObject(target);
            SerializedProperty property =
                serialized.FindProperty(propertyName);
            property.arraySize = 1;
            property.GetArrayElementAtIndex(0).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetObjectReference(
            UnityEngine.Object target,
            string propertyName,
            UnityEngine.Object value)
        {
            SerializedObject serialized = new SerializedObject(target);
            serialized.FindProperty(propertyName).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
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
            public RecordingPresenter Presenter { get; private set; }

            public bool ThrowOnActivate { get; set; }

            protected override IPresenter CreatePresenter(
                IServiceProvider serviceProvider)
            {
                Presenter = new RecordingPresenter(ThrowOnActivate);
                return Presenter;
            }
        }

        private sealed class RecordingPresenter : Presenter<RecordingView>
        {
            private readonly bool _throwOnActivate;

            public int InitializeCount { get; private set; }
            public int ActivateCount { get; private set; }
            public int DeactivateCount { get; private set; }
            public int DisposeCount { get; private set; }

            public RecordingPresenter(bool throwOnActivate)
                : base(new RecordingView())
            {
                _throwOnActivate = throwOnActivate;
            }

            protected override void OnInitialize()
            {
                InitializeCount++;
            }

            protected override void OnActivate()
            {
                ActivateCount++;
                if (_throwOnActivate)
                {
                    throw new InvalidOperationException("Activation failed.");
                }
            }

            protected override void OnDeactivate()
            {
                DeactivateCount++;
            }

            protected override void OnDispose()
            {
                DisposeCount++;
            }
        }

        private sealed class RecordingView : IPresenterView
        {
        }
    }
}
