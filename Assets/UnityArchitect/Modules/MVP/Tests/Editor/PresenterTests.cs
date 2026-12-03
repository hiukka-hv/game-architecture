using System;
using NUnit.Framework;

namespace UnityArchitect.Platforms.Unity.MVP.Tests
{
    public sealed class PresenterTests
    {
        [Test]
        public void Constructor_WhenViewIsNull_Throws()
        {
            Assert.Throws<ArgumentNullException>(() =>
                new RecordingPresenter(null));
        }

        [Test]
        public void Lifecycle_WhenRepeated_IsIdempotent()
        {
            RecordingView view = new RecordingView();
            RecordingPresenter presenter = new RecordingPresenter(view);

            presenter.Initialize();
            presenter.Initialize();
            presenter.Activate();
            presenter.Activate();
            presenter.Deactivate();
            presenter.Deactivate();
            presenter.Dispose();
            presenter.Dispose();

            Assert.That(presenter.OwnedView, Is.SameAs(view));
            Assert.That(presenter.InitializeCount, Is.EqualTo(1));
            Assert.That(presenter.ActivateCount, Is.EqualTo(1));
            Assert.That(presenter.DeactivateCount, Is.EqualTo(1));
            Assert.That(presenter.DisposeCount, Is.EqualTo(1));
            Assert.That(presenter.IsInitialized, Is.False);
            Assert.That(presenter.IsActive, Is.False);
            Assert.That(presenter.IsDisposed, Is.True);
        }

        [Test]
        public void Initialize_WhenHookFails_CleansAndDisposesPermanently()
        {
            RecordingPresenter presenter =
                new RecordingPresenter(new RecordingView())
                {
                    ThrowOnInitialize = true
                };

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(() => presenter.Initialize());

            Assert.That(exception.Message, Is.EqualTo("initialize failed"));
            Assert.That(presenter.DisposeCount, Is.EqualTo(1));
            Assert.That(presenter.IsInitialized, Is.False);
            Assert.That(presenter.IsActive, Is.False);
            Assert.That(presenter.IsDisposed, Is.True);
            Assert.Throws<ObjectDisposedException>(() =>
                presenter.Initialize());
            Assert.Throws<ObjectDisposedException>(() =>
                presenter.Activate());
            Assert.DoesNotThrow(() => presenter.Deactivate());
            Assert.DoesNotThrow(() => presenter.Dispose());
        }

        [Test]
        public void Initialize_WhenCleanupAlsoFails_PreservesOriginalFirst()
        {
            RecordingPresenter presenter =
                new RecordingPresenter(new RecordingView())
                {
                    ThrowOnInitialize = true,
                    ThrowOnDispose = true
                };

            AggregateException exception = Assert.Throws<AggregateException>(
                () => presenter.Initialize());

            Assert.That(exception.InnerExceptions, Has.Count.EqualTo(2));
            Assert.That(
                exception.InnerExceptions[0].Message,
                Is.EqualTo("initialize failed"));
            Assert.That(
                exception.InnerExceptions[1].Message,
                Is.EqualTo("dispose failed"));
            Assert.That(presenter.IsDisposed, Is.True);
        }

        [Test]
        public void Activate_WhenHookFails_RollsBackAndAllowsRetry()
        {
            RecordingPresenter presenter =
                new RecordingPresenter(new RecordingView())
                {
                    ThrowOnActivate = true
                };
            presenter.Initialize();

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(() => presenter.Activate());

            Assert.That(exception.Message, Is.EqualTo("activate failed"));
            Assert.That(presenter.ActivateCount, Is.EqualTo(1));
            Assert.That(presenter.DeactivateCount, Is.EqualTo(1));
            Assert.That(presenter.IsActive, Is.False);
            Assert.That(presenter.IsDisposed, Is.False);

            presenter.ThrowOnActivate = false;
            presenter.Activate();
            presenter.Dispose();

            Assert.That(presenter.ActivateCount, Is.EqualTo(2));
            Assert.That(presenter.DeactivateCount, Is.EqualTo(2));
            Assert.That(presenter.DisposeCount, Is.EqualTo(1));
        }

        [Test]
        public void Activate_WhenRollbackAlsoFails_PreservesOriginalFirst()
        {
            RecordingPresenter presenter =
                new RecordingPresenter(new RecordingView())
                {
                    ThrowOnActivate = true,
                    ThrowOnDeactivate = true
                };
            presenter.Initialize();

            AggregateException exception = Assert.Throws<AggregateException>(
                () => presenter.Activate());

            Assert.That(exception.InnerExceptions, Has.Count.EqualTo(2));
            Assert.That(
                exception.InnerExceptions[0].Message,
                Is.EqualTo("activate failed"));
            Assert.That(
                exception.InnerExceptions[1].Message,
                Is.EqualTo("deactivate failed"));
            Assert.That(presenter.IsActive, Is.False);
        }

        [Test]
        public void Dispose_WhenDeactivateAndDisposeFail_CommitsDisposal()
        {
            RecordingPresenter presenter =
                new RecordingPresenter(new RecordingView());
            presenter.Initialize();
            presenter.Activate();
            presenter.ThrowOnDeactivate = true;
            presenter.ThrowOnDispose = true;

            AggregateException exception = Assert.Throws<AggregateException>(
                () => presenter.Dispose());

            Assert.That(exception.InnerExceptions, Has.Count.EqualTo(2));
            Assert.That(
                exception.InnerExceptions[0].Message,
                Is.EqualTo("deactivate failed"));
            Assert.That(
                exception.InnerExceptions[1].Message,
                Is.EqualTo("dispose failed"));
            Assert.That(presenter.IsInitialized, Is.False);
            Assert.That(presenter.IsActive, Is.False);
            Assert.That(presenter.IsDisposed, Is.True);
            Assert.DoesNotThrow(() => presenter.Dispose());
        }

        [Test]
        public void Dispose_WhenCalled_CancelsLifetimeTokenAfterCleanup()
        {
            RecordingPresenter presenter = new RecordingPresenter(new RecordingView());
            presenter.Initialize();
            Assert.That(presenter.Lifetime.IsCancellationRequested, Is.False);

            presenter.Dispose();

            Assert.That(presenter.CancelledDuringDispose, Is.False);
            Assert.That(presenter.Lifetime.IsCancellationRequested, Is.True);
        }

        [Test]
        public void Initialize_WhenInitializationFails_CancelsLifetimeToken()
        {
            RecordingPresenter presenter = new RecordingPresenter(new RecordingView()) { ThrowOnInitialize = true };

            Assert.Throws<InvalidOperationException>(() => presenter.Initialize());

            Assert.That(presenter.Lifetime.IsCancellationRequested, Is.True);
        }

        [Test]
        public void Dispose_WhenLifetimeCallbackThrows_ThrowsItAfterCleanupAndDisposesPresenter()
        {
            RecordingPresenter presenter = new RecordingPresenter(new RecordingView());
            presenter.Initialize();
            presenter.Lifetime.Register(() => throw new InvalidOperationException("callback"));

            AggregateException exception = Assert.Throws<AggregateException>(() => presenter.Dispose());

            Assert.That(exception.Flatten().InnerExceptions, Has.Some.Message.EqualTo("callback"));
            Assert.That(presenter.IsDisposed, Is.True);
            Assert.DoesNotThrow(() => presenter.Dispose());
        }

        [Test]
        public void Dispose_WhenCleanupAndLifetimeCallbackBothThrow_KeepsBothFailures()
        {
            RecordingPresenter presenter = new RecordingPresenter(new RecordingView()) { ThrowOnDispose = true };
            presenter.Initialize();
            presenter.Lifetime.Register(() => throw new InvalidOperationException("callback"));

            AggregateException exception = Assert.Throws<AggregateException>(() => presenter.Dispose());

            Assert.That(exception.Flatten().InnerExceptions, Has.Count.EqualTo(2));
        }

        private sealed class RecordingView : IPresenterView
        {
        }

        private sealed class RecordingPresenter : Presenter<RecordingView>
        {
            public RecordingView OwnedView => View;
            public System.Threading.CancellationToken Lifetime => LifetimeToken;
            public bool CancelledDuringDispose { get; private set; }

            public bool ThrowOnInitialize { get; set; }
            public bool ThrowOnActivate { get; set; }
            public bool ThrowOnDeactivate { get; set; }
            public bool ThrowOnDispose { get; set; }

            public int InitializeCount { get; private set; }
            public int ActivateCount { get; private set; }
            public int DeactivateCount { get; private set; }
            public int DisposeCount { get; private set; }

            public RecordingPresenter(RecordingView view)
                : base(view)
            {
            }

            protected override void OnInitialize()
            {
                InitializeCount++;
                if (ThrowOnInitialize)
                {
                    throw new InvalidOperationException("initialize failed");
                }
            }

            protected override void OnActivate()
            {
                ActivateCount++;
                if (ThrowOnActivate)
                {
                    throw new InvalidOperationException("activate failed");
                }
            }

            protected override void OnDeactivate()
            {
                DeactivateCount++;
                if (ThrowOnDeactivate)
                {
                    throw new InvalidOperationException("deactivate failed");
                }
            }

            protected override void OnDispose()
            {
                DisposeCount++;
                CancelledDuringDispose = LifetimeToken.IsCancellationRequested;
                if (ThrowOnDispose)
                {
                    throw new InvalidOperationException("dispose failed");
                }
            }
        }
    }
}
