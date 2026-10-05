using System;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Pooling;

namespace UnityArchitect.Platforms.Unity.Pooling.Tests
{
    [TestFixture]
    public sealed class ObjectPoolTests
    {
        private IApplication _application;
        private IObjectPoolFactory _factory;

        [SetUp]
        public void SetUp()
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            new PoolingModule().ConfigureServices(builder.Services);
            _application = builder.Build();
            _factory = _application.Services.GetRequiredService<IObjectPoolFactory>();
        }

        [TearDown]
        public void TearDown()
        {
            _application.Dispose();
        }

        [Test]
        public void Create_WhenPreloadFails_RollsBackPreviouslyCreatedObjects()
        {
            int created = 0;
            int destroyed = 0;
            Assert.Throws<InvalidOperationException>(() => _factory.Create(
                () => ++created == 3 ? throw new InvalidOperationException() : new object(),
                onDestroy: item => destroyed++, initialCapacity: 3));
            Assert.That(destroyed, Is.EqualTo(2));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void RentOrReturn_WhenCallbackFails_ReleasesOwnedObject(bool failRent)
        {
            int destroyed = 0;
            using (IObjectPool<object> pool = _factory.Create(
                () => new object(),
                onRent: item =>
                {
                    if (failRent)
                    {
                        throw new InvalidOperationException();
                    }
                },
                onReturn: item =>
                {
                    if (!failRent)
                    {
                        throw new InvalidOperationException();
                    }
                },
                onDestroy: item => destroyed++))
            {
                if (failRent)
                {
                    Assert.Throws<InvalidOperationException>(() => pool.Rent());
                }
                else
                {
                    object item = pool.Rent();
                    Assert.Throws<InvalidOperationException>(() => pool.Return(item));
                }
                Assert.That(pool.CountAll, Is.Zero);
                Assert.That(destroyed, Is.EqualTo(1));
            }
        }

        [Test]
        public void Rent_WhenCallbackAndCleanupFail_PreservesBothErrors()
        {
            using (IObjectPool<object> pool = _factory.Create<object>(
                () => new object(),
                onRent: item => throw new InvalidOperationException("rent"),
                onDestroy: item => throw new ArgumentException("destroy")))
            {
                AggregateException error = Assert.Throws<AggregateException>(() => pool.Rent());
                Assert.That(error.InnerExceptions.Count, Is.EqualTo(2));
                Assert.That(pool.CountAll, Is.Zero);
            }
        }

        [Test]
        public void Return_WhenForeignOrRepeated_PreservesPoolState()
        {
            using (IObjectPool<object> pool = _factory.Create(() => new object()))
            using (IObjectPool<object> other = _factory.Create(() => new object()))
            {
                object item = pool.Rent();
                Assert.Throws<InvalidOperationException>(() => other.Return(item));
                pool.Return(item);
                Assert.Throws<InvalidOperationException>(() => pool.Return(item));
                Assert.That(pool.CountAll, Is.EqualTo(1));
                Assert.That(pool.CountInactive, Is.EqualTo(1));
                Assert.That(other.CountAll, Is.Zero);
            }
        }

        [Test]
        public void Return_WhenActiveCountExceedsRetention_ReleasesOverflow()
        {
            int destroyed = 0;
            using (IObjectPool<object> pool = _factory.Create(
                () => new object(), onDestroy: item => destroyed++, maximumSize: 1))
            {
                object first = pool.Rent();
                object second = pool.Rent();
                Assert.That(pool.CountActive, Is.EqualTo(2));
                pool.Return(first);
                pool.Return(second);
                Assert.That(pool.CountInactive, Is.EqualTo(1));
                Assert.That(destroyed, Is.EqualTo(1));
            }
            Assert.That(destroyed, Is.EqualTo(2));
        }

        [Test]
        public void Dispose_WhenActiveObjectReturnedLater_ReleasesExactlyOnce()
        {
            int destroyed = 0;
            IObjectPool<object> pool = _factory.Create(
                () => new object(), onDestroy: item => destroyed++, initialCapacity: 2);
            object active = pool.Rent();
            pool.Dispose();
            pool.Dispose();
            Assert.That(destroyed, Is.EqualTo(1));
            pool.Return(active);
            Assert.That(destroyed, Is.EqualTo(2));
            Assert.That(pool.CountAll, Is.Zero);
            Assert.Throws<ObjectDisposedException>(() => pool.Rent());
        }

        [Test]
        public void Clear_WhenDestroyFails_AttemptsAllOwnedInactiveObjects()
        {
            int attempts = 0;
            using (IObjectPool<object> pool = _factory.Create(
                () => new object(),
                onDestroy: item =>
                {
                    if (++attempts == 1)
                    {
                        throw new InvalidOperationException();
                    }
                },
                initialCapacity: 3))
            {
                Assert.Throws<AggregateException>(() => pool.Clear());
                Assert.That(attempts, Is.EqualTo(3));
                Assert.That(pool.CountAll, Is.Zero);
                pool.Clear();
            }
        }

        [Test]
        public void Create_WhenFactoryReturnsNullOrOwnedReference_RejectsInvalidOwnership()
        {
            using (IObjectPool<object> pool = _factory.Create<object>(() => null))
            {
                Assert.Throws<InvalidOperationException>(() => pool.Rent());
                Assert.That(pool.CountAll, Is.Zero);
            }
            object shared = new object();
            using (IObjectPool<object> pool = _factory.Create(() => shared))
            {
                pool.Rent();
                Assert.Throws<InvalidOperationException>(() => pool.Rent());
                Assert.That(pool.CountAll, Is.EqualTo(1));
            }
        }

        [Test]
        public void Create_WhenCapacityInvalid_RejectsBeforeCreation()
        {
            int creations = 0;
            Func<object> create = () =>
            {
                creations++;
                return new object();
            };
            Assert.Throws<ArgumentNullException>(() => _factory.Create<object>(null));
            Assert.Throws<ArgumentOutOfRangeException>(() => _factory.Create(create, initialCapacity: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => _factory.Create(create, maximumSize: 0));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                _factory.Create(create, initialCapacity: 2, maximumSize: 1));
            Assert.That(creations, Is.Zero);
        }
    }
}
