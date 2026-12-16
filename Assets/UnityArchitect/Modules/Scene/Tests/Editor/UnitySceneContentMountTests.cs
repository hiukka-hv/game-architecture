using System;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Lifecycle;
using UnityArchitect.Systems.Scene;

namespace UnityArchitect.Platforms.Unity.Scene.Tests
{
    [TestFixture]
    [Timeout(5000)]
    public sealed class UnitySceneContentMountTests
    {
        private GameObject _rootObject;
        private GameObject _template;
        private IApplication _application;

        [SetUp]
        public void SetUp()
        {
            _rootObject = new GameObject("SceneRoot");
            _template = new GameObject("Content");
            _template.SetActive(false);
            _application = BuildApplication();
        }

        [TearDown]
        public async Task TearDown()
        {
            await _application.ShutdownAsync();
            _application.Dispose();
            UnityEngine.Object.DestroyImmediate(_rootObject);
            UnityEngine.Object.DestroyImmediate(_template);
        }

        [Test]
        public async Task InitializeAsync_MountsSelectedPrefab_AndShutdownRemovesIt()
        {
            UnitySceneRoot root = _rootObject.AddComponent<UnitySceneRoot>();
            StubMount mount = AddMount(_template, false);

            await root.InitializeAsync(_application.Services);

            Assert.That(mount.Instance, Is.Not.Null);
            Assert.That(mount.Instance.transform.parent, Is.EqualTo(mount.transform));
            Assert.That(mount.Instance.name, Is.EqualTo("Content"));

            await root.ShutdownAsync();

            Assert.That(mount.Instance, Is.Null);
            Assert.That(mount.transform.childCount, Is.EqualTo(0));
        }

        [Test]
        public async Task InitializeAsync_RunsLifecycleOfMountedParticipant()
        {
            CountingParticipant template = _template.AddComponent<CountingParticipant>();
            UnitySceneRoot root = _rootObject.AddComponent<UnitySceneRoot>();
            StubMount mount = AddMount(_template, true);

            await root.InitializeAsync(_application.Services);
            await root.EnterAsync();
            CountingParticipant mounted = mount.Instance.GetComponent<CountingParticipant>();

            Assert.That(mounted, Is.Not.SameAs(template));
            Assert.That(mounted.Initialized, Is.EqualTo(1));
            Assert.That(mounted.Entered, Is.EqualTo(1));
            Assert.That(template.Initialized, Is.EqualTo(0));

            await root.ShutdownAsync();

            Assert.That(mounted.Disposed, Is.EqualTo(1));
        }

        [Test]
        public async Task InitializeAsync_RunsOnlyOutermostParticipantsOfChildren()
        {
            GameObject outer = new GameObject("Outer");
            outer.transform.SetParent(_template.transform, false);
            outer.AddComponent<CountingParticipant>();
            GameObject inner = new GameObject("Inner");
            inner.transform.SetParent(outer.transform, false);
            inner.AddComponent<CountingParticipant>();
            UnitySceneRoot root = _rootObject.AddComponent<UnitySceneRoot>();
            StubMount mount = AddMount(_template, true);

            await root.InitializeAsync(_application.Services);

            Assert.That(mount.Instance.transform.Find("Outer").GetComponent<CountingParticipant>().Initialized, Is.EqualTo(1));
            Assert.That(mount.Instance.transform.Find("Outer/Inner").GetComponent<CountingParticipant>().Initialized, Is.EqualTo(0));

            await root.ShutdownAsync();
        }

        [Test]
        public void InitializeAsync_RejectsPrefabWithInstaller()
        {
            _template.AddComponent<StubInstaller>();
            UnitySceneRoot root = _rootObject.AddComponent<UnitySceneRoot>();
            StubMount mount = AddMount(_template, false);

            Assert.That(
                async () => await root.InitializeAsync(_application.Services),
                Throws.InvalidOperationException.With.Message.Contains(nameof(UnitySceneServiceInstaller)));
            Assert.That(mount.Instance, Is.Null);
        }

        [Test]
        public void InitializeAsync_WithoutPrefab_Throws()
        {
            UnitySceneRoot root = _rootObject.AddComponent<UnitySceneRoot>();
            AddMount(null, false);

            Assert.That(
                async () => await root.InitializeAsync(_application.Services),
                Throws.InvalidOperationException.With.Message.Contains("no prefab"));
        }

        private StubMount AddMount(GameObject prefab, bool participates)
        {
            GameObject mountObject = new GameObject("Mount");
            mountObject.transform.SetParent(_rootObject.transform, false);
            StubMount mount = mountObject.AddComponent<StubMount>();
            mount.Configure(prefab, participates);
            return mount;
        }

        private static IApplication BuildApplication()
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Modules.Add(new SceneModule(new SceneRegistry()));
            builder.Modules.Add(new UnitySceneModule());
            return builder.Build();
        }

        private sealed class StubMount : UnitySceneContentMount
        {
            private GameObject _prefab;

            public void Configure(GameObject prefab, bool participates)
            {
                _prefab = prefab;
                typeof(UnitySceneContentMount)
                    .GetField("participatesInLifecycle",
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .SetValue(this, participates);
            }

            protected override GameObject SelectPrefab(IServiceProvider applicationServices) =>
                _prefab;
        }

        private sealed class CountingParticipant : MonoBehaviour, IScopeLifecycleParticipant
        {
            public int Initialized { get; private set; }
            public int Entered { get; private set; }
            public int Disposed { get; private set; }

            public void Initialize(IServiceProvider serviceProvider) => Initialized++;
            public void Enter() => Entered++;
            public void Exit() { }
            public void Dispose() => Disposed++;
        }

        private sealed class StubInstaller : UnitySceneServiceInstaller
        {
            protected override void ConfigureServices(ServiceCollection services)
            {
            }
        }
    }
}
