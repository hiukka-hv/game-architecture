using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;

namespace UnityArchitect.Core.Tests
{
    public sealed class DependencyInjectionTests
    {
        [Test]
        public void Resolution_HonorsSingletonAndTransientLifetimes()
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<SingletonService>();
            builder.Services.AddTransient<TransientService>();

            using (IApplication application = builder.Build())
            {
                SingletonService singleton = application.Services
                    .GetRequiredService<SingletonService>();
                TransientService transient = application.Services
                    .GetRequiredService<TransientService>();

                Assert.That(application.Services.GetRequiredService<SingletonService>(), Is.SameAs(singleton));
                Assert.That(application.Services.GetRequiredService<TransientService>(), Is.Not.SameAs(transient));
            }
        }

        [Test]
        public void Resolution_WhenChildDefinesService_PrefersChildRegistration()
        {
            ServiceCollection parentServices = new ServiceCollection();
            parentServices.AddSingleton<IHierarchyService>(new ParentHierarchyService());
            ServiceCollection childServices = new ServiceCollection();
            childServices.AddSingleton<IHierarchyService>(new ChildHierarchyService());

            using (IServiceResolver parent = parentServices.Build())
            using (IServiceResolver child = childServices.Build(parent))
            {
                Assert.That(child.GetRequiredService<IHierarchyService>(), Is.TypeOf<ChildHierarchyService>());
            }
        }

        [Test]
        public void CollectionFromAllScopes_WhenChildAndParentBothRegister_ReturnsChildThenParentItems()
        {
            var parentItem = new ParentHierarchyService();
            var childItem = new ChildHierarchyService();
            ServiceCollection parentServices = new ServiceCollection();
            parentServices.AddSingletonToCollection<IHierarchyService>(parentItem);
            ServiceCollection childServices = new ServiceCollection();
            childServices.AddSingletonToCollection<IHierarchyService>(childItem);

            using (IServiceResolver parent = parentServices.Build())
            using (IServiceResolver child = childServices.Build(parent))
            {
                Assert.That(child.GetServices<IHierarchyService>(), Is.EqualTo(new IHierarchyService[] { childItem }));
                Assert.That(child.GetServicesFromAllScopes<IHierarchyService>(),
                    Is.EqualTo(new IHierarchyService[] { childItem, parentItem }));
            }
        }

        [Test]
        public void CollectionFromAllScopes_InsideAFactory_SeesParentItems()
        {
            var parentItem = new ParentHierarchyService();
            ServiceCollection parentServices = new ServiceCollection();
            parentServices.AddSingletonToCollection<IHierarchyService>(parentItem);
            ServiceCollection childServices = new ServiceCollection();
            childServices.AddSingletonToCollection<IHierarchyService>(new ChildHierarchyService());
            childServices.AddSingleton<HierarchyCount>(provider =>
                new HierarchyCount(provider.GetServicesFromAllScopes<IHierarchyService>().Count));

            using (IServiceResolver parent = parentServices.Build())
            using (IServiceResolver child = childServices.Build(parent))
            {
                Assert.That(child.GetRequiredService<HierarchyCount>().Value, Is.EqualTo(2));
            }
        }

        [Test]
        public void CollectionFromAllScopes_WhenNothingIsRegistered_IsEmpty()
        {
            using (IServiceResolver resolver = new ServiceCollection().Build())
            {
                Assert.That(resolver.GetServicesFromAllScopes<IHierarchyService>(), Is.Empty);
            }
        }

        [Test]
        public void Resolution_WhenChildDoesNotDefineService_FallsBackToParent()
        {
            ParentHierarchyService parentService =
                new ParentHierarchyService();
            ServiceCollection parentServices = new ServiceCollection();
            parentServices.AddSingleton<IHierarchyService>(parentService);
            ServiceCollection childServices = new ServiceCollection();

            using (IServiceResolver parent = parentServices.Build())
            using (IServiceResolver child = childServices.Build(parent))
            {
                Assert.That(child.GetRequiredService<IHierarchyService>(), Is.SameAs(parentService));
            }
        }

        [Test]
        public void Dispose_WhenChildOwnsServices_LeavesParentServicesUsable()
        {
            ServiceCollection parentServices = new ServiceCollection();
            parentServices.AddSingleton<ParentOwnedDisposable>(_ => new ParentOwnedDisposable());
            ServiceCollection childServices = new ServiceCollection();
            childServices.AddSingleton<ChildOwnedDisposable>(_ => new ChildOwnedDisposable());
            IServiceResolver parent = parentServices.Build();
            IServiceResolver child = childServices.Build(parent);
            ParentOwnedDisposable parentOwned = parent
                .GetRequiredService<ParentOwnedDisposable>();
            ChildOwnedDisposable childOwned = child
                .GetRequiredService<ChildOwnedDisposable>();

            try
            {
                child.Dispose();

                Assert.That(childOwned.DisposeCount, Is.EqualTo(1));
                Assert.That(parentOwned.DisposeCount, Is.Zero);
                Assert.That(parent.GetRequiredService<ParentOwnedDisposable>(), Is.SameAs(parentOwned));
            }
            finally
            {
                child.Dispose();
                parent.Dispose();
            }

            Assert.That(parentOwned.DisposeCount, Is.EqualTo(1));
        }

        [Test]
        public void Resolution_WhenSingletonFactoryFails_AllowsRetryWithoutCachingFailure()
        {
            int attempts = 0;
            ServiceCollection services = new ServiceCollection();
            services.AddSingleton<RetryableSingleton>(
                _ =>
                {
                    attempts++;

                    if (attempts == 1)
                    {
                        throw new InvalidOperationException("first attempt failed");
                    }

                    return new RetryableSingleton();
                });

            using (IServiceResolver resolver = services.Build())
            {
                Assert.Throws<InvalidOperationException>(() => resolver.GetRequiredService<RetryableSingleton>());
                Assert.That(attempts, Is.EqualTo(1));

                RetryableSingleton resolved = resolver
                    .GetRequiredService<RetryableSingleton>();

                Assert.That(attempts, Is.EqualTo(2));
                Assert.That(resolver.GetRequiredService<RetryableSingleton>(), Is.SameAs(resolved));
                Assert.That(attempts, Is.EqualTo(2));
            }
        }

        [Test]
        public void Registration_WhenTransientImplementationIsDisposable_Rejects()
        {
            ServiceCollection services = new ServiceCollection();

            ArgumentException exception = Assert.Throws<ArgumentException>(
                () => services.AddTransient<RollbackDisposable>());

            Assert.That(exception.Message, Does.Contain(typeof(RollbackDisposable).FullName));
            Assert.That(services.ContainsCollection<RollbackDisposable>(), Is.False);
        }

        [Test]
        public void Resolution_WhenTransientFactoryReturnsDisposable_RejectsWithoutRetainingInstance()
        {
            List<RollbackDisposable> created = new List<RollbackDisposable>();
            ServiceCollection services = new ServiceCollection();
            services.AddTransient<RollbackDisposable>(
                _ =>
                {
                    RollbackDisposable instance = new RollbackDisposable();
                    created.Add(instance);
                    return instance;
                });
            IServiceResolver resolver = services.Build();

            try
            {
                InvalidOperationException exception = Assert.Throws<InvalidOperationException>(
                    () => resolver.GetRequiredService<RollbackDisposable>());

                Assert.That(exception.Message, Does.Contain("Transient factory"));
                Assert.That(created.Count, Is.EqualTo(1));
            }
            finally
            {
                resolver.Dispose();
            }

            // The rejected instance is disposed once on rejection and never again by the resolver.
            Assert.That(created[0].DisposeCount, Is.EqualTo(1));
        }

        [Test]
        public void BuildScope_WhenParentIsProvided_ResolvesOwnServicesFirstAndKeepsParentAlive()
        {
            ParentHierarchyService parentService = new ParentHierarchyService();
            ServiceCollection parentServices = new ServiceCollection();
            parentServices.AddSingleton<IHierarchyService>(parentService);
            parentServices.AddSingleton<ParentOwnedDisposable>(_ => new ParentOwnedDisposable());
            ServiceCollection scopeServices = new ServiceCollection();
            scopeServices.AddSingleton<ChildOwnedDisposable>(_ => new ChildOwnedDisposable());

            using (IServiceResolver parent = parentServices.Build())
            {
                ParentOwnedDisposable parentOwned =
                    parent.GetRequiredService<ParentOwnedDisposable>();
                IServiceScope scope = scopeServices.BuildScope(parent);
                ChildOwnedDisposable scopeOwned =
                    scope.GetRequiredService<ChildOwnedDisposable>();

                Assert.That(scope.GetRequiredService<IHierarchyService>(), Is.SameAs(parentService));

                scope.Dispose();

                Assert.That(scopeOwned.DisposeCount, Is.EqualTo(1));
                Assert.That(parentOwned.DisposeCount, Is.Zero);
            }
        }

        [Test]
        public void BuildScope_WhenParentIsNull_RejectsBeforeBuilding()
        {
            ServiceCollection services = new ServiceCollection();

            Assert.Throws<ArgumentNullException>(() => services.BuildScope(null));

            services.AddSingleton<ParentHierarchyService>();
            Assert.That(services.ContainsCollection<IHierarchyService>(), Is.False);
        }

        [Test]
        public void Resolution_WhenSingletonDependencyBelongsToFailedGraph_RemovesCacheAndDisposes()
        {
            List<GraphSingletonDisposable> instances =
                new List<GraphSingletonDisposable>();
            ServiceCollection services = new ServiceCollection();
            services.AddSingleton<GraphSingletonDisposable>(
                _ =>
                {
                    GraphSingletonDisposable instance =
                        new GraphSingletonDisposable();
                    instances.Add(instance);
                    return instance;
                });
            services.AddTransient<FailingSingletonDependentService>();
            IServiceResolver resolver = services.Build();

            try
            {
                Assert.Throws<InvalidOperationException>(
                    () => resolver
                        .GetRequiredService<FailingSingletonDependentService>());
                Assert.That(instances.Count, Is.EqualTo(1));
                Assert.That(instances[0].DisposeCount, Is.EqualTo(1));

                GraphSingletonDisposable retry = resolver
                    .GetRequiredService<GraphSingletonDisposable>();

                Assert.That(instances.Count, Is.EqualTo(2));
                Assert.That(retry, Is.SameAs(instances[1]));
                Assert.That(retry, Is.Not.SameAs(instances[0]));
                Assert.That(retry.DisposeCount, Is.Zero);
            }
            finally
            {
                resolver.Dispose();
            }

            Assert.That(instances[0].DisposeCount, Is.EqualTo(1));
            Assert.That(instances[1].DisposeCount, Is.EqualTo(1));
        }

        [Test]
        public void Resolution_WhenRollbackCleanupFails_ContinuesAndAggregatesFailures()
        {
            List<string> calls = new List<string>();
            RollbackFailureContext context =
                new RollbackFailureContext(calls);
            ServiceCollection services = new ServiceCollection();
            services.AddSingleton(context);
            services.AddSingleton<FirstRollbackFailingDisposable>();
            services.AddSingleton<SecondRollbackFailingDisposable>();
            services.AddTransient<FailingCleanupService>();
            IServiceResolver resolver = services.Build();

            AggregateException exception;

            try
            {
                exception = Assert.Throws<AggregateException>(
                    () => resolver.GetRequiredService<FailingCleanupService>());
            }
            finally
            {
                resolver.Dispose();
            }

            Assert.That(calls, Is.EqualTo(new[] { "second", "first" }));
            Assert.That(exception.InnerExceptions.Count, Is.EqualTo(3));
            Assert.That(exception.InnerExceptions[0], Is.SameAs(context.ResolutionFailure));
            Assert.That(exception.InnerExceptions[1], Is.SameAs(context.SecondCleanupFailure));
            Assert.That(exception.InnerExceptions[2], Is.SameAs(context.FirstCleanupFailure));
        }
        [Test]
        public void Dispose_WhenOwnedServicesFail_ContinuesInReverseOrderAndAggregatesFailures()
        {
            List<string> calls = new List<string>();
            InvalidOperationException firstFailure =
                new InvalidOperationException("first failed");
            InvalidOperationException lastFailure =
                new InvalidOperationException("last failed");
            ServiceCollection services = new ServiceCollection();
            services.AddSingletonToCollection<DisposalProbe>(_ => new DisposalProbe("first", calls, firstFailure));
            services.AddSingletonToCollection<DisposalProbe>(_ => new DisposalProbe("middle", calls));
            services.AddSingletonToCollection<DisposalProbe>(_ => new DisposalProbe("last", calls, lastFailure));
            IServiceResolver resolver = services.Build();
            resolver.GetServices<DisposalProbe>();

            AggregateException exception =
                Assert.Throws<AggregateException>(() => resolver.Dispose());

            Assert.That(calls, Is.EqualTo(new[] { "last", "middle", "first" }));
            Assert.That(exception.InnerExceptions.Count, Is.EqualTo(2));
            Assert.That(exception.InnerExceptions[0], Is.SameAs(lastFailure));
            Assert.That(exception.InnerExceptions[1], Is.SameAs(firstFailure));

            Assert.DoesNotThrow(() => resolver.Dispose());
        }

        [Test]
        public void CollectionResolution_PreservesRegistrationOrder()
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingletonToCollection<IOrderedService>(new FirstOrderedService());
            builder.Services.AddSingletonToCollection<IOrderedService>(new SecondOrderedService());

            using (IApplication application = builder.Build())
            {
                IReadOnlyList<IOrderedService> services =
                    application.Services.GetServices<IOrderedService>();
                Assert.That(services.Count, Is.EqualTo(2));
                Assert.That(services[0], Is.TypeOf<FirstOrderedService>());
                Assert.That(services[1], Is.TypeOf<SecondOrderedService>());
            }
        }

        [Test]
        public void CircularDependencies_ReportResolutionPath()
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddTransient<CircularA>();
            builder.Services.AddTransient<CircularB>();

            using (IApplication application = builder.Build())
            {
                InvalidOperationException exception =
                    Assert.Throws<InvalidOperationException>(
                        () => application.Services
                            .GetRequiredService<CircularA>());
                Assert.That(
                    exception.ToString(),
                    Does.Contain(
                        "Circular dependency detected: " +
                        "CircularA -> CircularB -> CircularA."));
            }
        }

        [Test]
        public void Dispose_UsesReverseOwnershipAndSkipsCallerOwnedInstances()
        {
            List<string> calls = new List<string>();
            CallerOwnedDisposable callerOwned = new CallerOwnedDisposable();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<FirstDisposable>(_ => new FirstDisposable(calls));
            builder.Services.AddSingleton<SecondDisposable>(_ => new SecondDisposable(calls));
            builder.Services.AddSingleton(callerOwned);
            IApplication application = builder.Build();

            application.Services.GetRequiredService<FirstDisposable>();
            application.Services.GetRequiredService<SecondDisposable>();
            application.Services.GetRequiredService<CallerOwnedDisposable>();
            application.Dispose();

            Assert.That(calls, Is.EqualTo(new[] { "second", "first" }));
            Assert.That(callerOwned.DisposeCount, Is.Zero);
            callerOwned.Dispose();
        }

        [Test]
        public void FactoryProvider_CanResolveServicesAfterFactoryReturns()
        {
            IServiceProvider retainedProvider = null;
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ProviderCapture>(
                provider =>
                {
                    retainedProvider = provider;
                    return new ProviderCapture();
                });
            builder.Services.AddTransient<FactoryResolvedService>();

            using (IApplication application = builder.Build())
            {
                application.Services.GetRequiredService<ProviderCapture>();
                Assert.That(retainedProvider, Is.Not.Null);
                FactoryResolvedService first = retainedProvider
                    .GetRequiredService<FactoryResolvedService>();
                FactoryResolvedService second = retainedProvider
                    .GetRequiredService<FactoryResolvedService>();
                Assert.That(second, Is.Not.SameAs(first));
            }
        }

        private interface IOrderedService
        {
        }

        private interface IHierarchyService
        {
        }

        private sealed class SingletonService
        {
            public SingletonService()
            {
            }
        }

        private sealed class TransientService
        {
            public TransientService()
            {
            }
        }

        private sealed class FirstOrderedService : IOrderedService
        {
        }

        private sealed class SecondOrderedService : IOrderedService
        {
        }

        private sealed class HierarchyCount
        {
            public HierarchyCount(int value) => Value = value;
            public int Value { get; }
        }

        private sealed class ParentHierarchyService : IHierarchyService
        {
        }

        private sealed class ChildHierarchyService : IHierarchyService
        {
        }

        private sealed class CircularA
        {
            public CircularA(CircularB dependency)
            {
            }
        }

        private sealed class CircularB
        {
            public CircularB(CircularA dependency)
            {
            }
        }

        private sealed class FirstDisposable : IDisposable
        {
            private readonly List<string> _calls;

            public FirstDisposable(List<string> calls)
            {
                _calls = calls;
            }

            public void Dispose()
            {
                _calls.Add("first");
            }
        }

        private sealed class SecondDisposable : IDisposable
        {
            private readonly List<string> _calls;

            public SecondDisposable(List<string> calls)
            {
                _calls = calls;
            }

            public void Dispose()
            {
                _calls.Add("second");
            }
        }

        private sealed class CallerOwnedDisposable : IDisposable
        {
            public int DisposeCount { get; private set; }

            public void Dispose()
            {
                DisposeCount++;
            }
        }

        private sealed class ParentOwnedDisposable : IDisposable
        {
            public int DisposeCount { get; private set; }

            public void Dispose()
            {
                DisposeCount++;
            }
        }

        private sealed class ChildOwnedDisposable : IDisposable
        {
            public int DisposeCount { get; private set; }

            public void Dispose()
            {
                DisposeCount++;
            }
        }

        private sealed class ProviderCapture
        {
        }

        private sealed class FactoryResolvedService
        {
            public FactoryResolvedService()
            {
            }
        }

        private sealed class RetryableSingleton
        {
        }

        private sealed class RollbackDisposable : IDisposable
        {
            public int DisposeCount { get; private set; }

            public void Dispose()
            {
                DisposeCount++;
            }
        }

        private sealed class FailingDependentService
        {
            public FailingDependentService(RollbackDisposable dependency)
            {
                throw new InvalidOperationException("construction failed");
            }
        }

        private sealed class GraphSingletonDisposable : IDisposable
        {
            public int DisposeCount { get; private set; }

            public void Dispose()
            {
                DisposeCount++;
            }
        }

        private sealed class FailingSingletonDependentService
        {
            public FailingSingletonDependentService(GraphSingletonDisposable dependency)
            {
                throw new InvalidOperationException("construction failed");
            }
        }

        private sealed class RollbackFailureContext
        {
            public RollbackFailureContext(List<string> calls)
            {
                Calls = calls;
                ResolutionFailure =
                    new InvalidOperationException("resolution failed");
                FirstCleanupFailure =
                    new InvalidOperationException("first cleanup failed");
                SecondCleanupFailure =
                    new InvalidOperationException("second cleanup failed");
            }

            public List<string> Calls { get; }

            public InvalidOperationException ResolutionFailure { get; }

            public InvalidOperationException FirstCleanupFailure { get; }

            public InvalidOperationException SecondCleanupFailure { get; }
        }

        private sealed class FirstRollbackFailingDisposable : IDisposable
        {
            private readonly RollbackFailureContext _context;

            public FirstRollbackFailingDisposable(RollbackFailureContext context)
            {
                _context = context;
            }

            public void Dispose()
            {
                _context.Calls.Add("first");
                throw _context.FirstCleanupFailure;
            }
        }

        private sealed class SecondRollbackFailingDisposable : IDisposable
        {
            private readonly RollbackFailureContext _context;

            public SecondRollbackFailingDisposable(RollbackFailureContext context)
            {
                _context = context;
            }

            public void Dispose()
            {
                _context.Calls.Add("second");
                throw _context.SecondCleanupFailure;
            }
        }

        private sealed class FailingCleanupService
        {
            public FailingCleanupService(
                FirstRollbackFailingDisposable first,
                SecondRollbackFailingDisposable second,
                RollbackFailureContext context)
            {
                throw context.ResolutionFailure;
            }
        }
        private sealed class DisposalProbe : IDisposable
        {
            private readonly string _name;
            private readonly List<string> _calls;
            private readonly Exception _failure;

            public DisposalProbe(string name, List<string> calls, Exception failure = null)
            {
                _name = name;
                _calls = calls;
                _failure = failure;
            }

            public void Dispose()
            {
                _calls.Add(_name);

                if (_failure != null)
                {
                    throw _failure;
                }
            }
        }
    }
}
