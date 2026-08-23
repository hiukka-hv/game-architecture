using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;

namespace UnityArchitect.Core.Tests
{
    [Timeout(5000)]
    public sealed class CoreApplicationContractTests
    {
        [Test]
        public void Constructor_ExposesStableConfigurationCollections()
        {
            ApplicationBuilder builder = new ApplicationBuilder();

            Assert.That(builder.Services, Is.Not.Null);
            Assert.That(builder.Modules, Is.Not.Null);
            Assert.That(builder.Services, Is.SameAs(builder.Services));
            Assert.That(builder.Modules, Is.SameAs(builder.Modules));
        }

        [Test]
        public void Build_WhenSuccessful_SealsBuilderAndConfiguration()
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new EmptyModule());

            using (IApplication application = builder.Build())
            {
                Assert.That(application.Services, Is.Not.Null);
                Assert.Throws<InvalidOperationException>(
                    () => builder.Build());
                Assert.Throws<InvalidOperationException>(
                    () => builder.Services.AddSingleton<ProbeService>());
                Assert.Throws<InvalidOperationException>(
                    () => builder.Modules.Add(new OtherEmptyModule()));
            }
        }

        [Test]
        public void Build_WhenModuleConfigurationFails_SealsPartialState()
        {
            InvalidOperationException failure =
                new InvalidOperationException("configuration failed");
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new FailingModule(failure));

            InvalidOperationException exception =
                Assert.Throws<InvalidOperationException>(
                    () => builder.Build());

            Assert.That(
                exception.Message,
                Does.Contain(typeof(FailingModule).FullName));
            Assert.That(exception.InnerException, Is.SameAs(failure));
            Assert.Throws<InvalidOperationException>(
                () => builder.Build());
            Assert.Throws<InvalidOperationException>(
                () => builder.Services.AddSingleton<ProbeService>());
            Assert.Throws<InvalidOperationException>(
                () => builder.Modules.Add(new EmptyModule()));
        }

        [Test]
        public async Task Shutdown_WhenNoHandlersExist_CompletesAndCanRepeat()
        {
            ApplicationBuilder builder = new ApplicationBuilder();

            using (IApplication application = builder.Build())
            {
                await application.ShutdownAsync();
                await application.ShutdownAsync();
            }
        }

        [Test]
        public void Dispose_WhenRepeated_IsIdempotentAndClosesApplication()
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ProbeService>();
            IApplication application = builder.Build();
            application.Services.GetRequiredService<ProbeService>();

            application.Dispose();

            Assert.DoesNotThrow(() => application.Dispose());
            Assert.Throws<ObjectDisposedException>(
                () => application.Services.GetService(typeof(ProbeService)));
            Assert.Throws<ObjectDisposedException>(
                () => application.ShutdownAsync());
        }

        [Test]
        public void CompositionValidator_IsAResolvableOrderedContract()
        {
            List<string> calls = new List<string>();
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingletonToCollection<
                IApplicationCompositionValidator>(
                new RecordingValidator("first", calls));
            builder.Services.AddSingletonToCollection<
                IApplicationCompositionValidator>(
                new RecordingValidator("second", calls));

            using (IApplication application = builder.Build())
            {
                IReadOnlyList<IApplicationCompositionValidator> validators =
                    application.Services.GetServices<
                        IApplicationCompositionValidator>();

                for (int index = 0; index < validators.Count; index++)
                {
                    validators[index].Validate();
                }

                Assert.That(calls, Is.EqualTo(new[] { "first", "second" }));
            }
        }

        private sealed class ProbeService
        {
        }

        private sealed class EmptyModule : IModule
        {
            public IReadOnlyList<Type> Dependencies => Array.Empty<Type>();

            public void ConfigureServices(ServiceCollection services)
            {
            }
        }

        private sealed class OtherEmptyModule : IModule
        {
            public IReadOnlyList<Type> Dependencies => Array.Empty<Type>();

            public void ConfigureServices(ServiceCollection services)
            {
            }
        }

        private sealed class FailingModule : IModule
        {
            private readonly Exception _failure;

            public IReadOnlyList<Type> Dependencies => Array.Empty<Type>();

            public FailingModule(Exception failure)
            {
                _failure = failure;
            }

            public void ConfigureServices(ServiceCollection services)
            {
                throw _failure;
            }
        }

        private sealed class RecordingValidator :
            IApplicationCompositionValidator
        {
            private readonly string _name;
            private readonly List<string> _calls;

            public RecordingValidator(
                string name,
                List<string> calls)
            {
                _name = name;
                _calls = calls;
            }

            public void Validate()
            {
                _calls.Add(_name);
            }
        }
    }
}
