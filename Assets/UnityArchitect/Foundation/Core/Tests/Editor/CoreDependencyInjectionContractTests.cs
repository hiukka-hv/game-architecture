using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Core.Tests
{
    public sealed class CoreDependencyInjectionContractTests
    {
        [Test]
        public void SingleRegistrationOverloads_ResolveDeclaredLifetimes()
        {
            SingletonInstance callerOwned = new SingletonInstance();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ISingleton, SingletonService>();
            builder.Services.AddSingleton<ConcreteSingleton>();
            builder.Services.AddSingleton<ISingletonInstance>(callerOwned);
            builder.Services.AddSingleton<ISingletonFactory>(
                _ => new SingletonFactory());
            builder.Services.AddTransient<ITransient, TransientService>();
            builder.Services.AddTransient<ConcreteTransient>();
            builder.Services.AddTransient<ITransientFactory>(
                _ => new TransientFactory());

            using (IApplication application = builder.Build())
            {
                AssertSingleton<ISingleton>(application.Services);
                AssertSingleton<ConcreteSingleton>(application.Services);
                Assert.That(
                    application.Services
                        .GetRequiredService<ISingletonInstance>(),
                    Is.SameAs(callerOwned));
                AssertSingleton<ISingletonFactory>(application.Services);
                AssertTransient<ITransient>(application.Services);
                AssertTransient<ConcreteTransient>(application.Services);
                AssertTransient<ITransientFactory>(application.Services);
            }
        }

        [Test]
        public void CollectionRegistrationOverloads_PreserveOrderAndLifetimes()
        {
            CollectionInstance callerOwned = new CollectionInstance();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingletonToCollection<
                ICollectionService,
                CollectionSingleton>();
            builder.Services.AddSingletonToCollection<ICollectionService>(
                callerOwned);
            builder.Services.AddSingletonToCollection<ICollectionService>(
                _ => new CollectionFactorySingleton());
            builder.Services.AddTransientToCollection<
                ICollectionService,
                CollectionTransient>();
            builder.Services.AddTransientToCollection<ICollectionService>(
                _ => new CollectionFactoryTransient());

            using (IApplication application = builder.Build())
            {
                IReadOnlyList<ICollectionService> first =
                    application.Services.GetServices<ICollectionService>();
                IReadOnlyList<ICollectionService> second =
                    application.Services.GetServices<ICollectionService>();

                Assert.That(first.Count, Is.EqualTo(5));
                Assert.That(
                    first,
                    Is.TypeOf<ICollectionService[]>());
                Assert.That(first[0], Is.TypeOf<CollectionSingleton>());
                Assert.That(first[1], Is.SameAs(callerOwned));
                Assert.That(
                    first[2],
                    Is.TypeOf<CollectionFactorySingleton>());
                Assert.That(first[3], Is.TypeOf<CollectionTransient>());
                Assert.That(
                    first[4],
                    Is.TypeOf<CollectionFactoryTransient>());
                Assert.That(second[0], Is.SameAs(first[0]));
                Assert.That(second[1], Is.SameAs(first[1]));
                Assert.That(second[2], Is.SameAs(first[2]));
                Assert.That(second[3], Is.Not.SameAs(first[3]));
                Assert.That(second[4], Is.Not.SameAs(first[4]));
            }
        }

        [Test]
        public void Registration_WhenArgumentsAreInvalid_RejectsBeforeMutation()
        {
            ServiceCollection missingCollection = null;
            ServiceCollection services = new ServiceCollection();
            Func<IServiceProvider, ISingleton> missingFactory = null;

            Assert.Throws<ArgumentNullException>(
                () => missingCollection.AddSingleton<ConcreteSingleton>());
            Assert.Throws<ArgumentNullException>(
                () => services.AddSingleton<ISingleton>(
                    (ISingleton)null));
            Assert.Throws<ArgumentNullException>(
                () => services.AddSingleton<ISingleton>(missingFactory));
            Assert.Throws<ArgumentNullException>(
                () => services.AddTransient<ISingleton>(missingFactory));
            Assert.Throws<ArgumentNullException>(
                () => services.AddSingletonToCollection<ISingleton>(
                    (ISingleton)null));
            Assert.Throws<ArgumentNullException>(
                () => services.AddTransientToCollection<ISingleton>(
                    missingFactory));

            services.AddSingleton<ConcreteSingleton>();

            using (IServiceResolver resolver = services.Build())
            {
                Assert.That(
                    resolver.GetRequiredService<ConcreteSingleton>(),
                    Is.Not.Null);
            }
        }

        [Test]
        public void Registration_WhenDuplicateOrConflicting_Rejects()
        {
            ServiceCollection duplicateSingle = new ServiceCollection();
            duplicateSingle.AddSingleton<ISingleton, SingletonService>();

            Assert.Throws<InvalidOperationException>(
                () => duplicateSingle.AddTransient<
                    ISingleton,
                    SingletonService>());

            ServiceCollection singleThenCollection =
                new ServiceCollection();
            singleThenCollection.AddSingleton<
                ICollectionService,
                CollectionSingleton>();

            Assert.Throws<InvalidOperationException>(
                () => singleThenCollection.AddSingletonToCollection<
                    ICollectionService,
                    CollectionSingleton>());

            ServiceCollection collectionThenSingle =
                new ServiceCollection();
            collectionThenSingle.AddSingletonToCollection<
                ICollectionService,
                CollectionSingleton>();

            Assert.Throws<InvalidOperationException>(
                () => collectionThenSingle.AddSingleton<
                    ICollectionService,
                    CollectionSingleton>());
            Assert.Throws<InvalidOperationException>(
                () => collectionThenSingle.AddSingletonToCollection<
                    ICollectionService,
                    CollectionSingleton>());
        }

        [Test]
        public void CollectionRegistration_WhenSameFactoryIsAddedTwice_Rejects()
        {
            Func<IServiceProvider, ICollectionService> factory =
                _ => new CollectionSingleton();
            ServiceCollection singletons = new ServiceCollection();
            singletons.AddSingletonToCollection<ICollectionService>(factory);
            ServiceCollection transients = new ServiceCollection();
            transients.AddTransientToCollection<ICollectionService>(factory);

            Assert.Throws<InvalidOperationException>(
                () => singletons.AddSingletonToCollection<ICollectionService>(factory));
            Assert.Throws<InvalidOperationException>(
                () => transients.AddTransientToCollection<ICollectionService>(factory));
            Assert.DoesNotThrow(
                () => singletons.AddSingletonToCollection<ICollectionService>(
                    _ => new CollectionSingleton()));
        }

        [Test]
        public void ProviderExtensions_ValidateArgumentsAndMissingServices()
        {
            IServiceProvider missingProvider = null;
            IServiceProvider emptyProvider = new EmptyServiceProvider();

            Assert.Throws<ArgumentNullException>(
                () => missingProvider.GetService<ISingleton>());
            Assert.Throws<ArgumentNullException>(
                () => missingProvider.GetRequiredService<ISingleton>());
            Assert.Throws<ArgumentNullException>(
                () => missingProvider.GetServices<ISingleton>());
            Assert.Throws<ArgumentNullException>(
                () => emptyProvider.GetRequiredService(null));
            Assert.That(emptyProvider.GetService<ISingleton>(), Is.Null);
            Assert.That(
                emptyProvider.GetServices<ISingleton>(),
                Is.Empty);
            Assert.Throws<InvalidOperationException>(
                () => emptyProvider.GetRequiredService<ISingleton>());
            Assert.Throws<InvalidOperationException>(
                () => emptyProvider.GetRequiredService(typeof(ISingleton)));
        }

        [Test]
        public void Factory_WhenResultIsNull_ReportsFailureAndAllowsRetry()
        {
            int attempts = 0;
            ServiceCollection services = new ServiceCollection();
            services.AddSingleton<ISingleton>(
                _ =>
                {
                    attempts++;
                    return null;
                });

            using (IServiceResolver resolver = services.Build())
            {
                InvalidOperationException first =
                    Assert.Throws<InvalidOperationException>(
                        () => resolver.GetRequiredService<ISingleton>());
                InvalidOperationException second =
                    Assert.Throws<InvalidOperationException>(
                        () => resolver.GetRequiredService<ISingleton>());

                Assert.That(first.Message, Does.Contain("returned null"));
                Assert.That(second.Message, Does.Contain("returned null"));
                Assert.That(attempts, Is.EqualTo(2));
            }
        }

        [Test]
        public void Constructor_WhenShapeIsInvalid_ReportsActionableFailure()
        {
            AssertResolutionFailure<NoPublicConstructor>(
                "does not have a public constructor");
            AssertResolutionFailure<MultiplePublicConstructors>(
                "multiple public constructors");
            AssertResolutionFailure<MissingDependencyConsumer>(
                typeof(IMissingDependency).FullName);
        }

        [Test]
        public void CollectionInjection_SupportsAllReadOnlyContracts()
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingletonToCollection<
                ICollectionService,
                CollectionSingleton>();
            builder.Services.AddSingletonToCollection<ICollectionService>(
                new CollectionInstance());
            builder.Services.AddTransient<CollectionConsumer>();

            using (IApplication application = builder.Build())
            {
                CollectionConsumer consumer = application.Services
                    .GetRequiredService<CollectionConsumer>();

                Assert.That(consumer.Enumerable.Count, Is.EqualTo(2));
                Assert.That(consumer.Collection.Count, Is.EqualTo(2));
                Assert.That(consumer.List.Count, Is.EqualTo(2));
                Assert.That(
                    consumer.Enumerable[0],
                    Is.SameAs(consumer.Collection[0]));
                Assert.That(
                    consumer.Collection[1],
                    Is.SameAs(consumer.List[1]));
            }
        }

        [Test]
        public void Resolution_ExposesProviderAndSharedProviderContracts()
        {
            SharedProvider sharedProvider = new SharedProvider();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ISharedServiceProvider>(
                sharedProvider);

            using (IApplication application = builder.Build())
            {
                Assert.That(
                    application.Services
                        .GetRequiredService<IServiceProvider>(),
                    Is.SameAs(application.Services));
                Assert.That(
                    application.Services
                        .GetRequiredService<ISharedServiceProvider>(),
                    Is.SameAs(sharedProvider));
            }
        }

        [Test]
        public void Resolver_WhenDisposed_RejectsResolutionAndRepeatsCleanup()
        {
            ServiceCollection services = new ServiceCollection();
            services.AddSingleton<ConcreteSingleton>();
            IServiceResolver resolver = services.Build();
            resolver.GetRequiredService<ConcreteSingleton>();

            resolver.Dispose();

            Assert.Throws<ObjectDisposedException>(
                () => resolver.GetService(typeof(ConcreteSingleton)));
            Assert.Throws<ArgumentNullException>(
                () => resolver.GetService(null));
            Assert.DoesNotThrow(() => resolver.Dispose());
        }

        private static void AssertSingleton<TService>(
            IServiceProvider provider)
            where TService : class
        {
            Assert.That(
                provider.GetRequiredService<TService>(),
                Is.SameAs(provider.GetRequiredService<TService>()));
        }

        private static void AssertTransient<TService>(
            IServiceProvider provider)
            where TService : class
        {
            Assert.That(
                provider.GetRequiredService<TService>(),
                Is.Not.SameAs(provider.GetRequiredService<TService>()));
        }

        private static void AssertResolutionFailure<TService>(
            string expectedMessage)
            where TService : class
        {
            ServiceCollection services = new ServiceCollection();
            services.AddTransient<TService>();

            using (IServiceResolver resolver = services.Build())
            {
                InvalidOperationException exception =
                    Assert.Throws<InvalidOperationException>(
                        () => resolver.GetRequiredService<TService>());

                Assert.That(
                    exception.ToString(),
                    Does.Contain(expectedMessage));
            }
        }

        private interface ISingleton
        {
        }

        private interface ISingletonInstance
        {
        }

        private interface ISingletonFactory
        {
        }

        private interface ITransient
        {
        }

        private interface ITransientFactory
        {
        }

        private interface ICollectionService
        {
        }

        private interface IMissingDependency
        {
        }

        private sealed class SingletonService : ISingleton
        {
        }

        private sealed class ConcreteSingleton
        {
        }

        private sealed class SingletonInstance : ISingletonInstance
        {
        }

        private sealed class SingletonFactory : ISingletonFactory
        {
        }

        private sealed class TransientService : ITransient
        {
        }

        private sealed class ConcreteTransient
        {
        }

        private sealed class TransientFactory : ITransientFactory
        {
        }

        private sealed class CollectionSingleton : ICollectionService
        {
        }

        private sealed class CollectionInstance : ICollectionService
        {
        }

        private sealed class CollectionFactorySingleton :
            ICollectionService
        {
        }

        private sealed class CollectionTransient : ICollectionService
        {
        }

        private sealed class CollectionFactoryTransient :
            ICollectionService
        {
        }

        private sealed class NoPublicConstructor
        {
            private NoPublicConstructor()
            {
            }
        }

        private sealed class MultiplePublicConstructors
        {
            public MultiplePublicConstructors()
            {
            }

            public MultiplePublicConstructors(ISingleton singleton)
            {
            }
        }

        private sealed class MissingDependencyConsumer
        {
            public MissingDependencyConsumer(IMissingDependency dependency)
            {
            }
        }

        private sealed class CollectionConsumer
        {
            public IReadOnlyList<ICollectionService> Enumerable { get; }
            public IReadOnlyList<ICollectionService> Collection { get; }
            public IReadOnlyList<ICollectionService> List { get; }

            public CollectionConsumer(
                IEnumerable<ICollectionService> enumerable,
                IReadOnlyCollection<ICollectionService> collection,
                IReadOnlyList<ICollectionService> list)
            {
                Enumerable = new List<ICollectionService>(enumerable);
                Collection = new List<ICollectionService>(collection);
                List = list;
            }
        }

        private sealed class SharedProvider : ISharedServiceProvider
        {
            public object GetService(Type serviceType)
            {
                return null;
            }
        }

        private sealed class EmptyServiceProvider : IServiceProvider
        {
            public object GetService(Type serviceType)
            {
                return null;
            }
        }
    }
}
