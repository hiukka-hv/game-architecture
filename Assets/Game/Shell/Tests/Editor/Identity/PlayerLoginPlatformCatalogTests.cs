using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game.Persistent;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Core.Modules;
using UnityArchitect.Systems.Threading;
using TestCloud = Game.Tests.PlayerProgressCloudConfigTests.TestCloudConfig;
using TestLogin = Game.Tests.PlayerProgressCloudConfigTests.TestLoginConfig;

namespace Game.Tests
{
    public sealed class PlayerLoginPlatformCatalogTests
    {
        private readonly List<UnityEngine.Object> _objects = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object item in _objects)
            {
                UnityEngine.Object.DestroyImmediate(item);
            }
            _objects.Clear();
        }

        [TestCase(RuntimePlatform.Android, "android")]
        [TestCase(RuntimePlatform.IPhonePlayer, "ios")]
        [TestCase(RuntimePlatform.WindowsPlayer, "windows")]
        [TestCase(RuntimePlatform.OSXPlayer, "macos")]
        [TestCase(RuntimePlatform.LinuxPlayer, "linux")]
        [TestCase(RuntimePlatform.WebGLPlayer, "webgl")]
        public void Resolve_WhenDefaultCatalog_PreservesPlayerAndEditorIdentities(RuntimePlatform runtime, string id)
        {
            PlayerLoginPlatformCatalog catalog = PlayerLoginPlatformCatalog.Default;
            Assert.That(catalog.Resolve(false, runtime).Id, Is.EqualTo(id));
            Assert.That(catalog.Resolve(true, runtime).Id, Is.EqualTo("editor"));
            Assert.That(catalog.GetRequired(id), Is.SameAs(catalog.Resolve(false, runtime)));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("Bad.Id")]
        [TestCase("bad..id")]
        [TestCase("bad ")]
        public void Descriptor_WhenIdMalformed_RejectsBeforePublication(string id)
        {
            Assert.Throws<ArgumentException>(() => new PlayerLoginPlatformDescriptor(id, "Platform"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" padded")]
        public void Descriptor_WhenLabelMalformed_RejectsBeforePublication(string label)
        {
            Assert.Throws<ArgumentException>(() => new PlayerLoginPlatformDescriptor("test", label));
        }

        [Test]
        public void Descriptor_WhenLabelTooLong_RejectsBeforePublication()
        {
            Assert.Throws<ArgumentException>(() => new PlayerLoginPlatformDescriptor("test", new string('x', 129)));
        }

        [TestCase(RuntimePlatform.OSXEditor)]
        [TestCase(RuntimePlatform.WindowsEditor)]
        [TestCase(RuntimePlatform.LinuxEditor)]
        [TestCase((RuntimePlatform)9999)]
        public void Descriptor_WhenMappingIsNotAPlayer_RejectsAmbiguousExecution(RuntimePlatform runtime)
        {
            Assert.Throws<ArgumentException>(() => new PlayerLoginPlatformDescriptor("test", "Test", runtime));
        }

        [Test]
        public void Constructor_WhenInputMutates_OrderedSnapshotAndLookupsRemainImmutable()
        {
            List<PlayerLoginPlatformDescriptor> source = new List<PlayerLoginPlatformDescriptor>(
                PlayerLoginPlatformCatalog.Default.Platforms);
            PlayerLoginPlatformCatalog catalog = new PlayerLoginPlatformCatalog(source);
            source.Clear();
            Assert.That(catalog.Platforms, Has.Count.EqualTo(7));
            Assert.That(catalog.Platforms[0].IsEditor, Is.True);
            Assert.That(catalog.Resolve(false, RuntimePlatform.Android).Id, Is.EqualTo("android"));
            Assert.Throws<NotSupportedException>(() =>
                ((IList<PlayerLoginPlatformDescriptor>)catalog.Platforms).Clear());
        }

        [Test]
        public void Constructor_WhenMissingInputOrEditor_RejectsIncompleteCatalog()
        {
            Assert.Throws<ArgumentNullException>(() => new PlayerLoginPlatformCatalog(null));
            Assert.Throws<ArgumentException>(() => new PlayerLoginPlatformCatalog(
                Array.Empty<PlayerLoginPlatformDescriptor>()));
            Assert.Throws<ArgumentException>(() => new PlayerLoginPlatformCatalog(
                new PlayerLoginPlatformDescriptor[] { null }));
            Assert.Throws<ArgumentException>(() => new PlayerLoginPlatformCatalog(new[]
            {
                new PlayerLoginPlatformDescriptor("android", "Android", RuntimePlatform.Android)
            }));
        }

        [TestCase("editor", null)]
        [TestCase("another.editor", null)]
        [TestCase("another.android", RuntimePlatform.Android)]
        public void Constructor_WhenIdentityOrExecutionRepeats_RejectsAmbiguity(string id, RuntimePlatform? runtime)
        {
            List<PlayerLoginPlatformDescriptor> source = new List<PlayerLoginPlatformDescriptor>(
                PlayerLoginPlatformCatalog.Default.Platforms)
            {
                new PlayerLoginPlatformDescriptor(id, "Test", runtime)
            };
            Assert.Throws<ArgumentException>(() => new PlayerLoginPlatformCatalog(source));
        }

        [Test]
        public void Lookup_WhenUnknownOrInvalid_DoesNotInventFallback()
        {
            PlayerLoginPlatformCatalog catalog = PlayerLoginPlatformCatalog.Default;
            Assert.That(catalog.TryGet(null, out PlayerLoginPlatformDescriptor missing), Is.False);
            Assert.That(missing, Is.Null);
            Assert.That(catalog.TryGet("future.console", out _), Is.False);
            Assert.That(catalog.TryGet("editor", out PlayerLoginPlatformDescriptor editor), Is.True);
            Assert.That(editor, Is.SameAs(catalog.Platforms[0]));
            Assert.Throws<ArgumentException>(() => catalog.GetRequired(""));
            Assert.Throws<InvalidOperationException>(() => catalog.GetRequired("future.console"));
            Assert.Throws<NotSupportedException>(() => catalog.Resolve(false, (RuntimePlatform)9999));
            Assert.That(catalog.Resolve(true, (RuntimePlatform)9999).Id, Is.EqualTo("editor"));
            Assert.Throws<ArgumentNullException>(() => GameLoginProviderSelection.ResolveHost(true,
                RuntimePlatform.Android, null));
        }

        [Test]
        public void CustomCloud_WhenPlatformRegistered_SharesValidationAndRuntimeMapping()
        {
            TestLogin login = Asset<TestLogin>();
            login.SupportedHosts = new[] { "test.console" };
            TestCloud cloud = Cloud(login, "test.console");
            Assert.Throws<InvalidOperationException>(cloud.Validate);
            cloud.Catalog = CustomCatalog();
            Assert.DoesNotThrow(cloud.Validate);
            string host = GameLoginProviderSelection.ResolveHost(false, RuntimePlatform.Switch, cloud.PlatformCatalog);
            Assert.That(host, Is.EqualTo("test.console"));
            Assert.That(cloud.CaptureLogins(host), Is.EqualTo(new[] { login }));
            Assert.That(cloud.CaptureLogins("editor"), Is.Empty);
            Assert.That(login.Creations, Is.Zero);
        }

        [Test]
        public void Cloud_WhenCatalogMissingOrRequestUnregistered_FailsBeforeSdkCreation()
        {
            TestLogin login = Asset<TestLogin>();
            TestCloud cloud = Cloud(login, "editor");
            Assert.Throws<InvalidOperationException>(() => cloud.CaptureLogins("future.console"));
            cloud.Catalog = null;
            Assert.Throws<InvalidOperationException>(cloud.Validate);
            Assert.Throws<InvalidOperationException>(() => cloud.CaptureLogins("editor"));
            Assert.That(login.Creations, Is.Zero);
        }

        [Test]
        public async Task Installer_WhenCloudDefinesEditorIdentity_UsesItsCatalogForRuntimeComposition()
        {
            TestLogin login = Asset<TestLogin>();
            login.SupportedHosts = new[] { "test.editor" };
            TestCloud cloud = Cloud(login, "test.editor");
            cloud.Catalog = new PlayerLoginPlatformCatalog(new[]
            {
                new PlayerLoginPlatformDescriptor("test.editor", "Test Editor")
            });
            PlayerCloudConfig selection = Asset<PlayerCloudConfig>();
            using (SerializedObject serialized = new SerializedObject(selection))
            {
                serialized.FindProperty("selectedCloud").objectReferenceValue = cloud;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            GameObject host = new GameObject(nameof(PlayerLoginPlatformCatalogTests));
            _objects.Add(host);
            PlayerAccountInstaller installer = host.AddComponent<PlayerAccountInstaller>();
            using (SerializedObject serialized = new SerializedObject(installer))
            {
                serialized.FindProperty("cloud").objectReferenceValue = selection;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<IMainThreadDispatcher>(new PlayerProgressCloudConfigTests.Dispatcher());
            ((IModule)installer).ConfigureServices(builder.Services);
            Assert.That(login.Creations, Is.Zero);
            using (IApplication application = builder.Build())
            {
                PlayerCloudRuntime runtime = application.Services.GetRequiredService<PlayerCloudRuntime>();
                try
                {
                    Assert.That(runtime.CloudId, Is.EqualTo("test.cloud"));
                    Assert.That(login.Creations, Is.EqualTo(1));
                }
                finally
                {
                    await runtime.CloseAsync();
                }
            }
        }

        [Test]
        public void Legacy_WhenCustomHostRegistered_PreservesGenericValidationAndSelection()
        {
            TestLogin login = Asset<TestLogin>();
            login.SupportedHosts = new[] { "test.console" };
            JsonUtility.FromJsonOverwrite("{\"enabledHosts\":[\"test.console\"]}", login);
            TestCloud cloud = Asset<TestCloud>();
            cloud.Id = "test.cloud";
            using (SerializedObject serialized = new SerializedObject(cloud))
            {
                SerializedProperty list = serialized.FindProperty("loginProviders");
                list.arraySize = 1;
                list.GetArrayElementAtIndex(0).objectReferenceValue = login;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            Assert.DoesNotThrow(login.Validate);
            Assert.Throws<InvalidOperationException>(cloud.Validate);
            cloud.Catalog = CustomCatalog();
            Assert.That(cloud.CaptureLogins("test.console"), Is.EqualTo(new[] { login }));
            Assert.That(login.Creations, Is.Zero);
        }

        [Test]
        public void Cloud_WhenSharedProvider_KeepsEnablementAndCatalogsIndependent()
        {
            TestLogin login = Asset<TestLogin>();
            login.SupportedHosts = new[] { "test.console", "editor" };
            TestCloud custom = Cloud(login, "test.console");
            custom.Catalog = CustomCatalog();
            TestCloud standard = Cloud(login, "editor");
            Assert.That(custom.CaptureLogins("editor"), Is.Empty);
            Assert.That(standard.CaptureLogins("editor"), Has.Count.EqualTo(1));
            Assert.Throws<InvalidOperationException>(() => standard.CaptureLogins("test.console"));
            Assert.That(custom.CaptureLogins("test.console"), Has.Count.EqualTo(1));
            Assert.That(login.Creations, Is.Zero);
        }

        [Test]
        public void Webgl_WhenMetadataRegistered_StillRequiresProviderCapability()
        {
            UnityPlayerAccountsLoginConfig unity = Asset<UnityPlayerAccountsLoginConfig>();
            Assert.That(unity.SupportsHost(PlayerLoginPlatformCatalog.WebglId), Is.False);
            TestCloud cloud = Cloud(unity, "webgl");
            cloud.SupportedId = unity.ProviderId;
            Assert.Throws<InvalidOperationException>(cloud.Validate);
            TestLogin supported = Asset<TestLogin>();
            supported.SupportedHosts = new[] { "webgl" };
            TestCloud supportedCloud = Cloud(supported, "webgl");
            Assert.That(supportedCloud.CaptureLogins("webgl"), Has.Count.EqualTo(1));
            Assert.That(supported.Creations, Is.Zero);
        }

        internal static PlayerLoginPlatformCatalog CustomCatalog()
        {
            List<PlayerLoginPlatformDescriptor> entries = new List<PlayerLoginPlatformDescriptor>(
                PlayerLoginPlatformCatalog.Default.Platforms)
            {
                new PlayerLoginPlatformDescriptor("test.console", "Test Console", RuntimePlatform.Switch)
            };
            return new PlayerLoginPlatformCatalog(entries);
        }

        internal static void SetEntries(PlayerProgressCloudConfig cloud, PlayerLoginProviderConfig provider,
            params string[] platforms)
        {
            using (SerializedObject serialized = new SerializedObject(cloud))
            {
                SerializedProperty entries = serialized.FindProperty("logins");
                entries.arraySize = 1;
                SerializedProperty entry = entries.GetArrayElementAtIndex(0);
                entry.FindPropertyRelative("provider").objectReferenceValue = provider;
                SerializedProperty hosts = entry.FindPropertyRelative("platforms");
                hosts.arraySize = platforms.Length;
                for (int index = 0; index < platforms.Length; index++)
                {
                    hosts.GetArrayElementAtIndex(index).stringValue = platforms[index];
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private TestCloud Cloud(PlayerLoginProviderConfig login, string platform)
        {
            TestCloud cloud = Asset<TestCloud>();
            cloud.Id = "test.cloud";
            SetEntries(cloud, login, platform);
            return cloud;
        }

        private T Asset<T>() where T : ScriptableObject
        {
            T value = ScriptableObject.CreateInstance<T>();
            _objects.Add(value);
            return value;
        }
    }
}
