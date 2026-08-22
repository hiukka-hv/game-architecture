using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

namespace UnityArchitect.Core.Tests
{
    public sealed class ModuleCollectionTests
    {
        [Test]
        public void Build_OrdersDependenciesBeforeDependents()
        {
            List<string> calls = new List<string>();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new DependentModule(calls));
            builder.Modules.Add(new RootModule(calls));

            using (IApplication application = builder.Build())
            {
                Assert.That(calls, Is.EqualTo(new[] { "root", "dependent" }));
            }
        }

        [Test]
        public void Build_ReportsMissingDependencies()
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new MissingDependencyModule());
            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(
                    () => builder.Build());

            Assert.That(exception.Message, Does.Contain("depends on missing module"));
            Assert.That(exception.Message, Does.Contain(nameof(UnregisteredModule)));
        }

        [Test]
        public void Build_ReportsCircularDependencyPath()
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new CircularModuleA());
            builder.Modules.Add(new CircularModuleB());
            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(
                    () => builder.Build());

            Assert.That(
                exception.Message,
                Does.Contain(
                    "CircularModuleA -> CircularModuleB -> " +
                    "CircularModuleA"));
        }

        [Test]
        public void Build_CapturesOnceAndPublishesImmutableCatalog()
        {
            MutableDependenciesModule mutableModule =
                new MutableDependenciesModule();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(mutableModule);
            builder.Modules.Add(new CatalogRootModule());

            using (IApplication application = builder.Build())
            {
                IModuleCatalog catalog = application.Services
                    .GetRequiredService<IModuleCatalog>();
                Assert.That(mutableModule.DependencyReadCount, Is.EqualTo(1));
                Assert.That(catalog.Modules, Has.Count.EqualTo(2));
                Assert.That(
                    catalog.Modules[0].ModuleType,
                    Is.EqualTo(typeof(CatalogRootModule)));
                Assert.That(
                    catalog.Modules[1].ModuleType,
                    Is.EqualTo(typeof(MutableDependenciesModule)));

                IList<ModuleRegistration> modules =
                    catalog.Modules as IList<ModuleRegistration>;
                IList<Type> dependencies =
                    catalog.Modules[1].Dependencies as IList<Type>;
                Assert.That(modules, Is.Not.Null);
                Assert.That(dependencies, Is.Not.Null);
                Assert.Throws<NotSupportedException>(
                    () => modules.Add(catalog.Modules[0]));
                Assert.Throws<NotSupportedException>(
                    () => dependencies.Add(typeof(UnregisteredModule)));
            }
        }

        private sealed class RootModule : IModule
        {
            private readonly List<string> _calls;
            public IReadOnlyList<Type> Dependencies => Array.Empty<Type>();

            public RootModule(List<string> calls)
            {
                _calls = calls;
            }

            public void ConfigureServices(ServiceCollection services)
            {
                _calls.Add("root");
            }
        }

        private sealed class DependentModule : IModule
        {
            private readonly List<string> _calls;
            public IReadOnlyList<Type> Dependencies =>
                new[] { typeof(RootModule) };

            public DependentModule(List<string> calls)
            {
                _calls = calls;
            }

            public void ConfigureServices(ServiceCollection services)
            {
                _calls.Add("dependent");
            }
        }

        private sealed class MissingDependencyModule : IModule
        {
            public IReadOnlyList<Type> Dependencies =>
                new[] { typeof(UnregisteredModule) };

            public void ConfigureServices(ServiceCollection services)
            {
            }
        }

        private sealed class UnregisteredModule : IModule
        {
            public IReadOnlyList<Type> Dependencies => Array.Empty<Type>();

            public void ConfigureServices(ServiceCollection services)
            {
            }
        }

        private sealed class CircularModuleA : IModule
        {
            public IReadOnlyList<Type> Dependencies =>
                new[] { typeof(CircularModuleB) };

            public void ConfigureServices(ServiceCollection services)
            {
            }
        }

        private sealed class CircularModuleB : IModule
        {
            public IReadOnlyList<Type> Dependencies =>
                new[] { typeof(CircularModuleA) };

            public void ConfigureServices(ServiceCollection services)
            {
            }
        }

        private sealed class CatalogRootModule : IModule
        {
            public IReadOnlyList<Type> Dependencies => Array.Empty<Type>();

            public void ConfigureServices(ServiceCollection services)
            {
            }
        }

        private sealed class MutableDependenciesModule : IModule
        {
            private readonly IReadOnlyList<Type> _dependencies =
                new[] { typeof(CatalogRootModule) };

            public int DependencyReadCount { get; private set; }

            public IReadOnlyList<Type> Dependencies
            {
                get
                {
                    DependencyReadCount++;
                    return _dependencies;
                }
            }

            public void ConfigureServices(ServiceCollection services)
            {
            }
        }
    }
}
