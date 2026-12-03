using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Resource;

namespace UnityArchitect.Platforms.Unity.Resource.Tests
{
    [TestFixture]
    public sealed class ResourceServiceTests
    {
        private IApplication _application;

        [TearDown]
        public void TearDown()
        {
            _application?.Dispose();
            _application = null;
        }

        [Test]
        public async Task ExistsAsync_ForwardsKeyToLoaderAndReturnsItsAnswer()
        {
            StubResourceLoader loader = new StubResourceLoader(null) { Exists = true };
            IResourceService service = CreateService(loader);

            Assert.That(await service.ExistsAsync<string>("catalog/item"), Is.True);
            Assert.That(loader.LastExistsKey, Is.EqualTo("catalog/item"));

            loader.Exists = false;
            Assert.That(await service.ExistsAsync<string>("catalog/missing"), Is.False);
        }

        [Test]
        public void ExistsAsync_WhenKeyIsBlank_Throws()
        {
            IResourceService service = CreateService(new StubResourceLoader(null));

            Assert.That(() => service.ExistsAsync<string>(" "), Throws.ArgumentException);
        }

        [Test]
        public async Task LoadAsync_WhenLoaderReturnsOwnedHandle_ReturnsSameHandle()
        {
            StubResourceHandle<string> handle =
                new StubResourceHandle<string>("catalog/item", "value");
            StubResourceLoader loader = new StubResourceLoader(handle);
            IResourceService service = CreateService(loader);

            IResourceHandle<string> result =
                await service.LoadAsync<string>("catalog/item");

            Assert.That(result, Is.SameAs(handle));
            Assert.That(result.Key, Is.EqualTo("catalog/item"));
            Assert.That(result.ResourceType, Is.EqualTo(typeof(string)));
            Assert.That(result.Value, Is.EqualTo("value"));
            Assert.That(((IResourceHandle)result).Value, Is.EqualTo("value"));
            Assert.That(loader.LastKey, Is.EqualTo("catalog/item"));

            result.Dispose();
            result.Release();
            Assert.That(handle.ReleaseCount, Is.EqualTo(1));
            Assert.That(handle.IsReleased, Is.True);
        }

        [Test]
        public void LoadAsync_WhenKeyIsInvalid_RejectsBeforeCallingLoader()
        {
            StubResourceLoader loader = new StubResourceLoader(null);
            IResourceService service = CreateService(loader);

            Assert.That(async () => await service.LoadAsync<object>(" "), Throws.ArgumentException);
            Assert.That(loader.LoadCount, Is.Zero);
        }

        [Test]
        public void LoadAsync_WhenLoaderReturnsNullOrReleasedHandle_RejectsResult()
        {
            StubResourceLoader loader = new StubResourceLoader(null);
            IResourceService service = CreateService(loader);

            Assert.That(
                async () => await service.LoadAsync<object>("missing"),
                Throws.InvalidOperationException.With.Message.Contains("null"));

            StubResourceHandle<object> released =
                new StubResourceHandle<object>("released", new object());
            released.Release();
            loader.NextHandle = released;

            Assert.That(
                async () => await service.LoadAsync<object>("released"),
                Throws.InvalidOperationException.With.Message.Contains("released"));
        }

        [Test]
        public void LoadAsync_WhenCancellationArrivesAfterAcquisition_ReleasesOnce()
        {
            using CancellationTokenSource cancellationSource =
                new CancellationTokenSource();
            StubResourceHandle<object> handle =
                new StubResourceHandle<object>("level", new object());
            StubResourceLoader loader = new StubResourceLoader(handle)
            {
                BeforeReturn = cancellationSource.Cancel
            };
            IResourceService service = CreateService(loader);

            Assert.That(
                async () => await service.LoadAsync<object>("level", cancellationSource.Token),
                Throws.InstanceOf<OperationCanceledException>());
            Assert.That(handle.ReleaseCount, Is.EqualTo(1));
        }

        [Test]
        public void Module_WhenServiceCollectionIsMissing_RejectsConfiguration()
        {
            ResourceModule module = new ResourceModule();

            Assert.That(module.Dependencies, Is.Empty);
            Assert.That(() => module.ConfigureServices(null), Throws.ArgumentNullException);
        }

        private IResourceService CreateService(IResourceLoader loader)
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<IResourceLoader>(loader);
            builder.Modules.Add(new ResourceModule());
            _application = builder.Build();
            return _application.Services.GetRequiredService<IResourceService>();
        }

        private sealed class StubResourceLoader : IResourceLoader
        {
            public bool Exists { get; set; }

            public string LastExistsKey { get; private set; }

            public Task<bool> ExistsAsync<TResource>(string key, CancellationToken cancellationToken = default)
            {
                LastExistsKey = key;
                return Task.FromResult(Exists);
            }

            public StubResourceLoader(object nextHandle)
            {
                NextHandle = nextHandle;
            }

            public object NextHandle { get; set; }

            public Action BeforeReturn { get; set; }

            public int LoadCount { get; private set; }

            public string LastKey { get; private set; }

            public Task<IResourceHandle<TResource>> LoadAsync<TResource>(
                string key,
                CancellationToken cancellationToken = default)
            {
                LoadCount++;
                LastKey = key;
                BeforeReturn?.Invoke();
                return Task.FromResult((IResourceHandle<TResource>)NextHandle);
            }
        }

        private sealed class StubResourceHandle<TResource> :
            IResourceHandle<TResource>
        {
            public StubResourceHandle(string key, TResource value)
            {
                Key = key;
                Value = value;
            }

            public string Key { get; }

            public Type ResourceType => typeof(TResource);

            public bool IsReleased { get; private set; }

            public TResource Value { get; }

            object IResourceHandle.Value => Value;

            public int ReleaseCount { get; private set; }

            public void Release()
            {
                if (IsReleased)
                {
                    return;
                }

                IsReleased = true;
                ReleaseCount++;
            }

            public void Dispose()
            {
                Release();
            }
        }
    }
}
