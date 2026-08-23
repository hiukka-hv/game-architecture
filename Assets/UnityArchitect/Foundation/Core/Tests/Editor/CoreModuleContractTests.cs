using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

namespace UnityArchitect.Core.Tests
{
    public sealed class CoreModuleContractTests
    {
        [Test]
        public void Add_WhenNullOrDuplicate_RejectsBeforeBuild()
        {
            ModuleCollection modules = new ModuleCollection();

            Assert.Throws<ArgumentNullException>(() => modules.Add(null));

            modules.Add(new RootModule());

            Assert.Throws<InvalidOperationException>(
                () => modules.Add(new RootModule()));
        }

        [Test]
        public void Build_WhenModulesAreIndependent_PreservesAuthoredOrder()
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new SecondIndependentModule());
            builder.Modules.Add(new FirstIndependentModule());

            using (IApplication application = builder.Build())
            {
                IModuleCatalog catalog = application.Services
                    .GetRequiredService<IModuleCatalog>();

                Assert.That(catalog.Modules, Has.Count.EqualTo(2));
                Assert.That(
                    catalog.Modules[0].ModuleType,
                    Is.EqualTo(typeof(SecondIndependentModule)));
                Assert.That(
                    catalog.Modules[1].ModuleType,
                    Is.EqualTo(typeof(FirstIndependentModule)));
                Assert.That(catalog.Modules[0].Order, Is.EqualTo(0));
                Assert.That(catalog.Modules[1].Order, Is.EqualTo(1));
            }
        }

        [Test]
        public void Catalog_ContainsValidatesAndReportsMembership()
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new RootModule());

            using (IApplication application = builder.Build())
            {
                IModuleCatalog catalog = application.Services
                    .GetRequiredService<IModuleCatalog>();

                Assert.That(catalog.Contains(typeof(RootModule)), Is.True);
                Assert.That(
                    catalog.Contains(typeof(FirstIndependentModule)),
                    Is.False);
                Assert.Throws<ArgumentNullException>(
                    () => catalog.Contains(null));
            }
        }

        [Test]
        public void Build_WhenDependencyCollectionIsNull_ReportsOwner()
        {
            AssertBuildFailure(
                new NullDependenciesModule(),
                "does not provide a dependency collection");
        }

        [Test]
        public void Build_WhenDependencyCollectionThrows_PreservesCause()
        {
            InvalidOperationException failure =
                new InvalidOperationException("dependency read failed");
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new ThrowingDependenciesModule(failure));

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(
                    () => builder.Build());

            Assert.That(
                exception.Message,
                Does.Contain(typeof(ThrowingDependenciesModule).FullName));
            Assert.That(exception.InnerException, Is.SameAs(failure));
        }

        [Test]
        public void Build_WhenDependencyEntryIsNull_ReportsIndex()
        {
            AssertBuildFailure(
                new NullDependencyEntryModule(),
                "null dependency at index 0");
        }

        [Test]
        public void Build_WhenDependencyIsDuplicated_ReportsDependency()
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new RootModule());
            builder.Modules.Add(new DuplicateDependencyModule());

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(
                    () => builder.Build());

            Assert.That(
                exception.Message,
                Does.Contain(typeof(DuplicateDependencyModule).FullName));
            Assert.That(
                exception.Message,
                Does.Contain(typeof(RootModule).FullName));
            Assert.That(exception.Message, Does.Contain("more than once"));
        }

        [Test]
        public void Build_WhenModuleDependsOnItself_ReportsCycle()
        {
            AssertBuildFailure(
                new SelfDependentModule(),
                "SelfDependentModule -> SelfDependentModule");
        }

        private static void AssertBuildFailure(
            IModule module,
            string expectedMessage)
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(module);

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(
                    () => builder.Build());

            Assert.That(
                exception.ToString(),
                Does.Contain(expectedMessage));
        }

        private sealed class RootModule : IModule
        {
            public IReadOnlyList<Type> Dependencies => Array.Empty<Type>();

            public void ConfigureServices(ServiceCollection services)
            {
            }
        }

        private sealed class FirstIndependentModule : IModule
        {
            public IReadOnlyList<Type> Dependencies => Array.Empty<Type>();

            public void ConfigureServices(ServiceCollection services)
            {
            }
        }

        private sealed class SecondIndependentModule : IModule
        {
            public IReadOnlyList<Type> Dependencies => Array.Empty<Type>();

            public void ConfigureServices(ServiceCollection services)
            {
            }
        }

        private sealed class NullDependenciesModule : IModule
        {
            public IReadOnlyList<Type> Dependencies => null;

            public void ConfigureServices(ServiceCollection services)
            {
            }
        }

        private sealed class ThrowingDependenciesModule : IModule
        {
            private readonly Exception _failure;

            public IReadOnlyList<Type> Dependencies => throw _failure;

            public ThrowingDependenciesModule(Exception failure)
            {
                _failure = failure;
            }

            public void ConfigureServices(ServiceCollection services)
            {
            }
        }

        private sealed class NullDependencyEntryModule : IModule
        {
            public IReadOnlyList<Type> Dependencies => new Type[] { null };

            public void ConfigureServices(ServiceCollection services)
            {
            }
        }

        private sealed class DuplicateDependencyModule : IModule
        {
            public IReadOnlyList<Type> Dependencies =>
                new[] { typeof(RootModule), typeof(RootModule) };

            public void ConfigureServices(ServiceCollection services)
            {
            }
        }

        private sealed class SelfDependentModule : IModule
        {
            public IReadOnlyList<Type> Dependencies =>
                new[] { typeof(SelfDependentModule) };

            public void ConfigureServices(ServiceCollection services)
            {
            }
        }
    }
}
