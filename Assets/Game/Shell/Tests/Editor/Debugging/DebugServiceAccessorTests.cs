using System;
using System.Reflection;
using Game.Bootstrap;
using NUnit.Framework;
using UnityArchitect.Core.DependencyInjection;

namespace Game.Debugging.Tests
{
    [TestFixture]
    [Property("UnityArchitect.NUnitContract", "ContextFree")]
    public sealed class DebugServiceAccessorTests
    {
        private const string AccessorTypeName =
            "Game.Debugging.DebugServiceAccessor";

        [Test]
        public void GetServices_WhenBothScopesContainType_ReturnsOwnedInstances()
        {
            TestService applicationService =
                new TestService("application");
            TestService sharedService =
                new TestService("shared");
            AccessorProxy accessor = new AccessorProxy(
                new TestServiceProvider(applicationService),
                new TestServiceProvider(sharedService));

            Assert.That(
                accessor.GetApplication<ITestService>(),
                Is.SameAs(applicationService));
            Assert.That(
                accessor.GetShared<ITestService>(),
                Is.SameAs(sharedService));
        }

        [Test]
        public void TryGet_WhenOnlyOtherScopeContainsType_DoesNotFallback()
        {
            TestService applicationService =
                new TestService("application");
            TestService sharedService =
                new TestService("shared");

            AccessorProxy applicationMissing = new AccessorProxy(
                new TestServiceProvider(),
                new TestServiceProvider(sharedService));
            AccessorProxy sharedMissing = new AccessorProxy(
                new TestServiceProvider(applicationService),
                new TestServiceProvider());

            Assert.That(
                applicationMissing.TryGetApplication<ITestService>(),
                Is.Null);
            Assert.That(
                sharedMissing.TryGetShared<ITestService>(),
                Is.Null);
        }

        [TestCase("GetApplication", "application")]
        [TestCase("GetShared", "shared")]
        public void Get_WhenScopeIsMissing_ReportsOwningScope(
            string methodName,
            string scopeName)
        {
            AccessorProxy accessor = new AccessorProxy(
                new TestServiceProvider(),
                new TestServiceProvider());

            InvalidOperationException exception = Assert.Throws<
                InvalidOperationException>(
                () => accessor.InvokeRequired<ITestService>(methodName));

            Assert.That(
                exception.Message,
                Does.Contain($"{scopeName} scope"));
        }

        private interface ITestService
        {
            string Scope { get; }
        }

        private sealed class TestService : ITestService
        {
            public string Scope { get; }

            public TestService(string scope)
            {
                Scope = scope;
            }
        }

        private sealed class TestServiceProvider : ISharedServiceProvider
        {
            private readonly ITestService _service;

            public TestServiceProvider(ITestService service = null)
            {
                _service = service;
            }

            public object GetService(Type serviceType)
            {
                return serviceType == typeof(ITestService)
                    ? _service
                    : null;
            }
        }

        private sealed class AccessorProxy
        {
            private readonly Type _accessorType;
            private readonly object _accessor;

            public AccessorProxy(
                IServiceProvider applicationServices,
                ISharedServiceProvider sharedServices)
            {
                _accessorType = typeof(DebugFeatureInstaller).Assembly.GetType(
                    AccessorTypeName,
                    throwOnError: true);
                _accessor = Activator.CreateInstance(
                    _accessorType,
                    BindingFlags.Instance |
                    BindingFlags.Public |
                    BindingFlags.NonPublic,
                    binder: null,
                    args: new object[]
                    {
                        applicationServices,
                        sharedServices,
                    },
                    culture: null);
            }

            public TService GetApplication<TService>()
                where TService : class
            {
                return Invoke<TService>("GetApplication");
            }

            public TService TryGetApplication<TService>()
                where TService : class
            {
                return Invoke<TService>("TryGetApplication");
            }

            public TService GetShared<TService>()
                where TService : class
            {
                return Invoke<TService>("GetShared");
            }

            public TService TryGetShared<TService>()
                where TService : class
            {
                return Invoke<TService>("TryGetShared");
            }

            public TService InvokeRequired<TService>(
                string methodName)
                where TService : class
            {
                return Invoke<TService>(methodName);
            }

            private TService Invoke<TService>(string methodName)
                where TService : class
            {
                MethodInfo method = _accessorType.GetMethod(
                    methodName,
                    BindingFlags.Instance |
                    BindingFlags.Public |
                    BindingFlags.NonPublic);

                Assert.That(method, Is.Not.Null);

                try
                {
                    return method.MakeGenericMethod(typeof(TService))
                        .Invoke(_accessor, null) as TService;
                }
                catch (TargetInvocationException exception)
                    when (exception.InnerException != null)
                {
                    throw exception.InnerException;
                }
            }
        }
    }
}
