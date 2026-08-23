using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.MVP.Tests
{
    public sealed class ViewRootTests
    {
        private readonly List<GameObject> _objects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int index = _objects.Count - 1; index >= 0; index--)
            {
                if (_objects[index] != null)
                {
                    UnityEngine.Object.DestroyImmediate(_objects[index]);
                }
            }

            _objects.Clear();
        }

        [Test]
        public void Lifecycle_WhenRepeated_UsesForwardAndReverseOrder()
        {
            List<string> events = new List<string>();
            ViewRoot viewRoot = CreateViewRoot("ViewRoot");
            RecordingBinder firstBinder = AddBinder(
                viewRoot.gameObject,
                () => new RecordingPresenter("first", events));
            GameObject child = CreateObject(
                "Child",
                viewRoot.transform);
            RecordingBinder secondBinder = AddBinder(
                child,
                () => new RecordingPresenter("second", events));
            SetBinders(viewRoot, firstBinder, secondBinder);

            viewRoot.Initialize(new EmptyServiceProvider());
            viewRoot.Initialize(new EmptyServiceProvider());
            viewRoot.Enter();
            viewRoot.Enter();
            viewRoot.Exit();
            viewRoot.Exit();
            viewRoot.Dispose();
            viewRoot.Dispose();

            Assert.That(
                events,
                Is.EqualTo(new[]
                {
                    "first.initialize",
                    "second.initialize",
                    "first.activate",
                    "second.activate",
                    "second.deactivate",
                    "first.deactivate",
                    "second.dispose",
                    "first.dispose"
                }));
            Assert.That(firstBinder.BuildCount, Is.EqualTo(1));
            Assert.That(secondBinder.BuildCount, Is.EqualTo(1));
            Assert.That(viewRoot.IsInitialized, Is.False);
            Assert.That(viewRoot.IsDisposed, Is.True);
        }

        [Test]
        public void Enter_WhenCurrentPresenterFails_RollsBackAttemptedRange()
        {
            List<string> events = new List<string>();
            ViewRoot viewRoot = CreateViewRoot("ViewRoot");
            RecordingPresenter first =
                new RecordingPresenter("first", events);
            RecordingPresenter failing =
                new RecordingPresenter("failing", events)
                {
                    ThrowOnActivate = true
                };
            RecordingPresenter unattempted =
                new RecordingPresenter("unattempted", events);
            SetBinders(
                viewRoot,
                AddBinder(viewRoot.gameObject, () => first),
                AddBinder(viewRoot.gameObject, () => failing),
                AddBinder(viewRoot.gameObject, () => unattempted));
            viewRoot.Initialize(new EmptyServiceProvider());

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(() => viewRoot.Enter());

            Assert.That(exception.Message, Is.EqualTo("failing activate"));
            Assert.That(first.DeactivateCount, Is.EqualTo(1));
            Assert.That(failing.DeactivateCount, Is.EqualTo(1));
            Assert.That(unattempted.ActivateCount, Is.Zero);
            Assert.That(
                events.GetRange(3, 4),
                Is.EqualTo(new[]
                {
                    "first.activate",
                    "failing.activate",
                    "failing.deactivate",
                    "first.deactivate"
                }));

            failing.ThrowOnActivate = false;
            viewRoot.Enter();
            viewRoot.Exit();
            viewRoot.Dispose();

            Assert.That(first.ActivateCount, Is.EqualTo(2));
            Assert.That(failing.ActivateCount, Is.EqualTo(2));
            Assert.That(unattempted.ActivateCount, Is.EqualTo(1));
            Assert.That(first.DeactivateCount, Is.EqualTo(2));
            Assert.That(failing.DeactivateCount, Is.EqualTo(2));
            Assert.That(unattempted.DeactivateCount, Is.EqualTo(1));
        }

        [Test]
        public void Enter_WhenRollbackAlsoFails_PreservesOriginalFirst()
        {
            ViewRoot viewRoot = CreateViewRoot("ViewRoot");
            RecordingPresenter presenter =
                new RecordingPresenter("presenter", new List<string>())
                {
                    ThrowOnActivate = true,
                    ThrowOnDeactivate = true
                };
            SetBinders(
                viewRoot,
                AddBinder(viewRoot.gameObject, () => presenter));
            viewRoot.Initialize(new EmptyServiceProvider());

            AggregateException exception = Assert.Throws<AggregateException>(
                () => viewRoot.Enter());

            Assert.That(exception.InnerExceptions, Has.Count.EqualTo(2));
            Assert.That(
                exception.InnerExceptions[0].Message,
                Is.EqualTo("presenter activate"));
            StringAssert.Contains(
                "deactivation",
                exception.InnerExceptions[1].Message);
        }

        [Test]
        public void Initialize_WhenPresenterFails_CleansAndAllowsRetry()
        {
            List<string> firstEvents = new List<string>();
            ViewRoot viewRoot = CreateViewRoot("ViewRoot");
            RecordingPresenter first =
                new RecordingPresenter("first", firstEvents);
            RecordingPresenter failing =
                new RecordingPresenter("failing", firstEvents)
                {
                    ThrowOnInitialize = true
                };
            RecordingBinder firstBinder = AddBinder(
                viewRoot.gameObject,
                () => first);
            RecordingBinder secondBinder = AddBinder(
                viewRoot.gameObject,
                () => failing);
            SetBinders(viewRoot, firstBinder, secondBinder);

            Assert.Throws<InvalidOperationException>(() =>
                viewRoot.Initialize(new EmptyServiceProvider()));

            Assert.That(first.DisposeCount, Is.EqualTo(1));
            Assert.That(failing.DisposeCount, Is.EqualTo(1));
            Assert.That(viewRoot.IsInitialized, Is.False);
            Assert.That(viewRoot.IsDisposed, Is.False);

            List<string> retryEvents = new List<string>();
            firstBinder.Factory =
                () => new RecordingPresenter("first-retry", retryEvents);
            secondBinder.Factory =
                () => new RecordingPresenter("second-retry", retryEvents);

            viewRoot.Initialize(new EmptyServiceProvider());
            viewRoot.Enter();
            viewRoot.Dispose();

            Assert.That(firstBinder.BuildCount, Is.EqualTo(2));
            Assert.That(secondBinder.BuildCount, Is.EqualTo(2));
            Assert.That(viewRoot.IsDisposed, Is.True);
        }

        [Test]
        public void Initialize_WithNullServices_ThrowsBeforeBuilding()
        {
            ViewRoot viewRoot = CreateViewRoot("ViewRoot");
            RecordingBinder binder = AddBinder(
                viewRoot.gameObject,
                () => new RecordingPresenter("presenter", null));
            SetBinders(viewRoot, binder);

            Assert.Throws<ArgumentNullException>(() =>
                viewRoot.Initialize(null));

            Assert.That(binder.BuildCount, Is.Zero);
        }

        [Test]
        public void Initialize_WithNullBinder_ThrowsBeforeBuilding()
        {
            ViewRoot viewRoot = CreateViewRoot("ViewRoot");
            SetBinders(viewRoot, new PresenterBinder[] { null });

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(() =>
                viewRoot.Initialize(new EmptyServiceProvider()));

            StringAssert.Contains("null presenter binder", exception.Message);
        }

        [Test]
        public void Initialize_WithDuplicateBinder_ThrowsBeforeBuilding()
        {
            ViewRoot viewRoot = CreateViewRoot("ViewRoot");
            RecordingBinder binder = AddBinder(
                viewRoot.gameObject,
                () => new RecordingPresenter("presenter", null));
            SetBinders(viewRoot, binder, binder);

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(() =>
                viewRoot.Initialize(new EmptyServiceProvider()));

            StringAssert.Contains("more than once", exception.Message);
            Assert.That(binder.BuildCount, Is.Zero);
        }

        [Test]
        public void Initialize_WithBinderOutsideAnyRoot_ThrowsBeforeBuilding()
        {
            ViewRoot viewRoot = CreateViewRoot("ViewRoot");
            GameObject foreign = CreateObject("Foreign");
            RecordingBinder binder = AddBinder(
                foreign,
                () => new RecordingPresenter("presenter", null));
            SetBinders(viewRoot, binder);

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(() =>
                viewRoot.Initialize(new EmptyServiceProvider()));

            StringAssert.Contains("view root 'none'", exception.Message);
            Assert.That(binder.BuildCount, Is.Zero);
        }

        [Test]
        public void Initialize_WithBinderOwnedByNestedRoot_ThrowsBeforeBuilding()
        {
            ViewRoot outer = CreateViewRoot("OuterRoot");
            GameObject innerObject = CreateObject(
                "InnerRoot",
                outer.transform);
            innerObject.AddComponent<ViewRoot>();
            RecordingBinder binder = AddBinder(
                innerObject,
                () => new RecordingPresenter("presenter", null));
            SetBinders(outer, binder);

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(() =>
                outer.Initialize(new EmptyServiceProvider()));

            StringAssert.Contains("view root 'InnerRoot'", exception.Message);
            StringAssert.Contains("not 'OuterRoot'", exception.Message);
            Assert.That(binder.BuildCount, Is.Zero);
        }

        [Test]
        public void Initialize_WhenBinderReturnsNull_ThrowsAndAllowsRetry()
        {
            ViewRoot viewRoot = CreateViewRoot("ViewRoot");
            RecordingBinder binder = AddBinder(
                viewRoot.gameObject,
                () => null);
            SetBinders(viewRoot, binder);

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(() =>
                viewRoot.Initialize(new EmptyServiceProvider()));

            StringAssert.Contains("returned a null presenter", exception.Message);
            Assert.That(viewRoot.IsDisposed, Is.False);

            binder.Factory =
                () => new RecordingPresenter("retry", new List<string>());
            viewRoot.Initialize(new EmptyServiceProvider());

            Assert.That(viewRoot.IsInitialized, Is.True);
        }

        [Test]
        public void UnityMessages_WhenEnteredWhileInactive_ControlActivation()
        {
            ViewRoot viewRoot = CreateViewRoot("ViewRoot");
            RecordingPresenter presenter =
                new RecordingPresenter("presenter", new List<string>());
            SetBinders(
                viewRoot,
                AddBinder(viewRoot.gameObject, () => presenter));
            viewRoot.Initialize(new EmptyServiceProvider());
            viewRoot.gameObject.SetActive(false);

            viewRoot.Enter();

            Assert.That(presenter.ActivateCount, Is.Zero);
            viewRoot.gameObject.SetActive(true);
            InvokeUnityMessage(viewRoot, "OnEnable");
            Assert.That(presenter.ActivateCount, Is.EqualTo(1));
            InvokeUnityMessage(viewRoot, "OnDisable");
            viewRoot.gameObject.SetActive(false);
            Assert.That(presenter.DeactivateCount, Is.EqualTo(1));
            viewRoot.Exit();
            viewRoot.gameObject.SetActive(true);
            InvokeUnityMessage(viewRoot, "OnEnable");
            Assert.That(presenter.ActivateCount, Is.EqualTo(1));
        }

        [Test]
        public void Dispose_BeforeInitialize_IsIdempotentAndRejectsReuse()
        {
            ViewRoot viewRoot = CreateViewRoot("ViewRoot");

            viewRoot.Dispose();
            viewRoot.Dispose();

            Assert.That(viewRoot.IsDisposed, Is.True);
            Assert.Throws<ObjectDisposedException>(() =>
                viewRoot.Initialize(new EmptyServiceProvider()));
            Assert.Throws<ObjectDisposedException>(() => viewRoot.Enter());
            Assert.DoesNotThrow(() => viewRoot.Exit());
        }

        private ViewRoot CreateViewRoot(string name)
        {
            return CreateObject(name).AddComponent<ViewRoot>();
        }

        private GameObject CreateObject(
            string name,
            Transform parent = null)
        {
            GameObject value = new GameObject(name);
            _objects.Add(value);
            if (parent != null)
            {
                value.transform.SetParent(parent, false);
            }

            return value;
        }

        private static RecordingBinder AddBinder(
            GameObject owner,
            Func<IPresenter> factory)
        {
            RecordingBinder binder = owner.AddComponent<RecordingBinder>();
            binder.Factory = factory;
            return binder;
        }

        private static void SetBinders(
            ViewRoot viewRoot,
            params PresenterBinder[] binders)
        {
            SerializedObject serialized = new SerializedObject(viewRoot);
            SerializedProperty property = serialized.FindProperty("binders");
            property.arraySize = binders.Length;

            for (int index = 0; index < binders.Length; index++)
            {
                property
                    .GetArrayElementAtIndex(index)
                    .objectReferenceValue = binders[index];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void InvokeUnityMessage(
            ViewRoot viewRoot,
            string methodName)
        {
            MethodInfo method = typeof(ViewRoot).GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(method, Is.Not.Null);
            method.Invoke(viewRoot, null);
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
            public Func<IPresenter> Factory { get; set; }

            public int BuildCount { get; private set; }

            protected override IPresenter CreatePresenter(
                IServiceProvider serviceProvider)
            {
                BuildCount++;
                return Factory?.Invoke();
            }
        }

        private sealed class RecordingPresenter : IPresenter
        {
            private readonly string _id;
            private readonly ICollection<string> _events;

            public bool IsInitialized { get; private set; }
            public bool IsActive { get; private set; }
            public bool IsDisposed { get; private set; }

            public bool ThrowOnInitialize { get; set; }
            public bool ThrowOnActivate { get; set; }
            public bool ThrowOnDeactivate { get; set; }

            public int ActivateCount { get; private set; }
            public int DeactivateCount { get; private set; }
            public int DisposeCount { get; private set; }

            public RecordingPresenter(
                string id,
                ICollection<string> events)
            {
                _id = id;
                _events = events;
            }

            public void Initialize()
            {
                IsInitialized = true;
                _events?.Add($"{_id}.initialize");
                if (ThrowOnInitialize)
                {
                    throw new InvalidOperationException(
                        $"{_id} initialize");
                }
            }

            public void Activate()
            {
                ActivateCount++;
                IsActive = true;
                _events?.Add($"{_id}.activate");
                if (ThrowOnActivate)
                {
                    throw new InvalidOperationException(
                        $"{_id} activate");
                }
            }

            public void Deactivate()
            {
                DeactivateCount++;
                IsActive = false;
                _events?.Add($"{_id}.deactivate");
                if (ThrowOnDeactivate)
                {
                    throw new InvalidOperationException(
                        $"{_id} deactivate");
                }
            }

            public void Dispose()
            {
                if (IsDisposed)
                {
                    return;
                }

                DisposeCount++;
                IsInitialized = false;
                IsActive = false;
                IsDisposed = true;
                _events?.Add($"{_id}.dispose");
            }
        }
    }
}
