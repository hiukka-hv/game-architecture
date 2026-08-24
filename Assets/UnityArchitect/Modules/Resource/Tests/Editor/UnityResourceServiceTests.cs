using System;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Threading;
using UnityArchitect.Systems.Resource;

namespace UnityArchitect.Platforms.Unity.Resource.Tests
{
    [TestFixture]
    public sealed class UnityResourceServiceTests
    {
        private GameObject _instance;

        [TearDown]
        public void TearDown()
        {
            if (_instance != null)
            {
                UnityEngine.Object.DestroyImmediate(_instance);
            }

            _instance = null;
        }

        [Test]
        public async Task InstantiateExtensions_WhenCalled_ForwardStableDefaults()
        {
            _instance = new GameObject("ResourceInstance");
            RecordingUnityResourceService service =
                new RecordingUnityResourceService(_instance);

            GameObject first = await UnityResourceServiceExtensions.InstantiateAsync(
                service,
                "ui/popup",
                CancellationToken.None);

            Assert.That(first, Is.SameAs(_instance));
            Assert.That(service.LastKey, Is.EqualTo("ui/popup"));
            Assert.That(service.LastParent, Is.Null);
            Assert.That(service.LastInstantiateInWorldSpace, Is.False);

            GameObject parent = new GameObject("Parent");
            try
            {
                await UnityResourceServiceExtensions.InstantiateAsync(
                    service,
                    "ui/popup",
                    parent.transform,
                    CancellationToken.None);
                Assert.That(service.LastParent, Is.SameAs(parent.transform));
                Assert.That(service.LastInstantiateInWorldSpace, Is.False);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(parent);
            }
        }

        [Test]
        public void ReleaseExtension_WhenComponentExists_ForwardsOwningGameObject()
        {
            _instance = new GameObject("ResourceInstance");
            Transform component = _instance.transform;
            RecordingUnityResourceService service =
                new RecordingUnityResourceService(_instance);

            UnityResourceServiceExtensions.ReleaseInstance(service, component);
            UnityResourceServiceExtensions.ReleaseInstance(service, (Component)null);

            Assert.That(service.ReleaseCount, Is.EqualTo(1));
            Assert.That(service.LastReleasedInstance, Is.SameAs(_instance));
            Assert.That(
                () => UnityResourceServiceExtensions.ReleaseInstance(null, component),
                Throws.ArgumentNullException);
        }

        [Test]
        public void Module_WhenInspected_DeclaresDependenciesAndValidatesServices()
        {
            UnityResourceModule module = new UnityResourceModule();

            Assert.That(module.Dependencies, Does.Contain(typeof(ResourceModule)));
            Assert.That(
                module.Dependencies,
                Does.Contain(typeof(UnityMainThreadModule)));
            Assert.That(
                () => module.ConfigureServices(null),
                Throws.ArgumentNullException);
        }

        private sealed class RecordingUnityResourceService :
            IUnityResourceService
        {
            private readonly GameObject _result;

            public RecordingUnityResourceService(GameObject result)
            {
                _result = result;
            }

            public string LastKey { get; private set; }

            public Transform LastParent { get; private set; }

            public bool LastInstantiateInWorldSpace { get; private set; }

            public GameObject LastReleasedInstance { get; private set; }

            public int ReleaseCount { get; private set; }

            public Task<IUnityResourceInstanceHandle> InstantiateHandleAsync(
                string key,
                Transform parent = null,
                bool instantiateInWorldSpace = false,
                CancellationToken cancellationToken = default)
            {
                throw new NotSupportedException();
            }

            public Task<GameObject> InstantiateAsync(
                string key,
                Transform parent = null,
                bool instantiateInWorldSpace = false,
                CancellationToken cancellationToken = default)
            {
                LastKey = key;
                LastParent = parent;
                LastInstantiateInWorldSpace = instantiateInWorldSpace;
                return Task.FromResult(_result);
            }

            public void ReleaseInstance(GameObject instance)
            {
                LastReleasedInstance = instance;
                ReleaseCount++;
            }
        }
    }
}
