using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Game.Editor;
using Game.Persistent;
using NUnit.Framework;
using Unity.Services.Authentication;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityArchitect.Platforms.Unity.Authentication;
using UnityArchitect.Systems.Authentication;
using UnityArchitect.Systems.Threading;

namespace Game.Tests
{
    public sealed class UnityCloudLoginExchangeTests
    {
        private readonly List<UnityEngine.Object> _assets = new List<UnityEngine.Object>();
        private readonly PlayerProgressCloudConfigTests.Dispatcher _dispatcher =
            new PlayerProgressCloudConfigTests.Dispatcher();

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object asset in _assets.AsEnumerable().Reverse())
            {
                if (asset != null)
                {
                    Undo.ClearUndo(asset);
                    UnityEngine.Object.DestroyImmediate(asset);
                }
            }
            _assets.Clear();
        }

        [Test]
        public void Exchange_WhenCallbackReturnsNull_RejectsMissingOperation()
        {
            UnityCloudLoginExchangeRegistration registration = new UnityCloudLoginExchangeRegistration(
                "test.login", "access.token", new[] { "editor" }, (_, __) => null);
            using (PlayerLoginCredential credential = new PlayerLoginCredential("test.login", "access.token", "test"))
            {
                Assert.Throws<InvalidOperationException>(() => registration.ExchangeAsync(Sdk(), credential));
            }
        }

        [Test]
        public void Capture_WhenLegacyCloud_HasBuiltInWithoutAssetMigration()
        {
            UnityPlayerProgressCloudConfig cloud = Cloud();
            Assert.DoesNotThrow(cloud.Validate);
            Assert.That(cloud.SupportsLogin("unity.player.accounts"), Is.True);
            Assert.That(cloud.SupportsLogin(null), Is.False);
            Assert.That(cloud.SupportsLogin("other.login"), Is.False);
            Assert.That(cloud.CaptureExchanges().Count, Is.EqualTo(1));
            Assert.That(cloud.CaptureExchanges()["unity.player.accounts"].CredentialKind, Is.EqualTo("access.token"));
        }

        [Test]
        public void Capture_WhenConfigChanges_PreviousRegistrationAndHostsRemainCaptured()
        {
            ExchangeConfig config = Asset<ExchangeConfig>();
            UnityPlayerProgressCloudConfig cloud = Cloud(config);
            IReadOnlyDictionary<string, UnityCloudLoginExchangeRegistration> snapshot = cloud.CaptureExchanges();
            config.Hosts[0] = "android";
            config.Id = "changed.login";
            Assert.That(snapshot["test.login"].SupportsHost("editor"), Is.True);
            Assert.That(snapshot["test.login"].SupportsHost("android"), Is.False);
            Assert.That(cloud.SupportsLogin("changed.login"), Is.True);
            Assert.Throws<NotSupportedException>(() =>
                ((IDictionary<string, UnityCloudLoginExchangeRegistration>)snapshot).Clear());
            Assert.Throws<NotSupportedException>(() =>
                ((IList<string>)snapshot["test.login"].SupportedHosts)[0] = "ios");
        }

        [TestCase("test.login")]
        [TestCase("unity.player.accounts")]
        public void Capture_WhenDuplicateRegistration_RejectsRatherThanOverwriting(string id)
        {
            ExchangeConfig first = Asset<ExchangeConfig>();
            first.Id = id;
            ExchangeConfig second = Asset<ExchangeConfig>();
            second.Id = id;
            UnityPlayerProgressCloudConfig cloud = id == "test.login" ? Cloud(first, second) : Cloud(first);
            Assert.Throws<InvalidOperationException>(() => cloud.CaptureExchanges());
        }

        [Test]
        public void Capture_WhenMissingOrThrowingConfig_RejectsBeforeFactories()
        {
            UnityPlayerProgressCloudConfig cloud = Cloud((ExchangeConfig)null);
            Assert.Throws<InvalidOperationException>(() => cloud.CaptureExchanges());
            ExchangeConfig config = Asset<ExchangeConfig>();
            ConfigureExchanges(cloud, config);
            config.ReturnNull = true;
            Assert.Throws<InvalidOperationException>(() => cloud.CaptureExchanges());
            config.ReturnNull = false;
            config.ThrowOnCapture = true;
            Assert.Throws<InvalidOperationException>(() => cloud.CaptureExchanges());
            Assert.That(config.Calls, Is.Zero);
        }

        [TestCase("")]
        [TestCase(" editor")]
        [TestCase("unknown.host")]
        public void Capture_WhenInvalidOrUnknownHost_Rejects(string host)
        {
            ExchangeConfig config = Asset<ExchangeConfig>();
            config.Hosts = new[] { host };
            UnityPlayerProgressCloudConfig cloud = Cloud(config);
            Assert.That(() => cloud.CaptureExchanges(), Throws.Exception);
        }

        [Test]
        public void Registration_WhenInvalidMetadata_RejectsIncompleteContract()
        {
            Func<IAuthenticationService, PlayerLoginCredential, Task> exchange = (_, __) => Task.CompletedTask;
            Assert.That(() => new UnityCloudLoginExchangeRegistration("", "token", new[] { "editor" }, exchange),
                Throws.Exception);
            Assert.That(() => new UnityCloudLoginExchangeRegistration("test", "", new[] { "editor" }, exchange),
                Throws.Exception);
            Assert.Throws<ArgumentNullException>(() =>
                new UnityCloudLoginExchangeRegistration("test", "token", null, exchange));
            Assert.Throws<ArgumentException>(() =>
                new UnityCloudLoginExchangeRegistration("test", "token", Array.Empty<string>(), exchange));
            Assert.Throws<ArgumentException>(() =>
                new UnityCloudLoginExchangeRegistration("test", "token", new[] { "editor", "editor" }, exchange));
            Assert.Throws<ArgumentNullException>(() =>
                new UnityCloudLoginExchangeRegistration("test", "token", new[] { "editor" }, null));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Validate_WhenExchangeRejectsEnabledPlatform_RejectsBeforeRuntime(bool useCloudEntry)
        {
            ExchangeConfig exchange = Asset<ExchangeConfig>();
            exchange.Hosts = new[] { "android" };
            UnityPlayerProgressCloudConfig cloud = Cloud(exchange);
            PlayerProgressCloudConfigTests.TestLoginConfig login = Login(cloud);
            if (useCloudEntry)
            {
                using (SerializedObject serialized = new SerializedObject(cloud))
                {
                    SerializedProperty list = serialized.FindProperty("logins");
                    list.arraySize = 1;
                    SerializedProperty entry = list.GetArrayElementAtIndex(0);
                    entry.FindPropertyRelative("provider").objectReferenceValue = login;
                    SerializedProperty platforms = entry.FindPropertyRelative("platforms");
                    platforms.arraySize = 1;
                    platforms.GetArrayElementAtIndex(0).stringValue = "editor";
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            Assert.That(cloud.SupportsLoginOnPlatform(login, "editor"), Is.False);
            Assert.Throws<InvalidOperationException>(() => cloud.Validate());
            exchange.Hosts = new[] { "editor" };
            Assert.That(cloud.SupportsLoginOnPlatform(login, "editor"), Is.True);
            Assert.DoesNotThrow(() => cloud.Validate());
            Assert.That(login.Creations, Is.Zero);
            Assert.That(exchange.Calls, Is.Zero);
        }

        [Test]
        public void CreateRuntime_WhenExchangeCannotUseHost_RejectsBeforeLoginFactory()
        {
            ExchangeConfig exchange = Asset<ExchangeConfig>();
            exchange.Hosts = new[] { "android" };
            UnityPlayerProgressCloudConfig cloud = Cloud(exchange);
            PlayerProgressCloudConfigTests.TestLoginConfig login = Login(cloud);
            Assert.Throws<InvalidOperationException>(() => cloud.CreateRuntime("editor", _dispatcher));
            Assert.That(login.Creations, Is.Zero);
            Assert.That(exchange.Calls, Is.Zero);
        }

        [Test]
        public async Task CreateRuntime_WhenCustomExchange_UsesCapturedFactoryAndSharesLoginWithAnotherCloud()
        {
            ExchangeConfig exchange = Asset<ExchangeConfig>();
            UnityPlayerProgressCloudConfig cloud = Cloud(exchange);
            PlayerProgressCloudConfigTests.TestLoginConfig login = Login(cloud);
            PlayerCloudRuntime runtime = cloud.CreateRuntime("editor", _dispatcher);
            exchange.Hosts[0] = "android";
            IUnityAuthenticationSignInProvider adapter = CaptureAdapters(runtime).Single();
            try
            {
                await adapter.SignInAsync(Sdk(), default);
                Assert.That(exchange.Calls, Is.EqualTo(1));
                Assert.That(exchange.SeenSecret, Is.EqualTo("synthetic"));
                Assert.That(adapter.Id, Is.EqualTo(login.ProviderId));
            }
            finally
            {
                await adapter.CloseAsync();
                await runtime.CloseAsync();
            }
            PlayerProgressCloudConfigTests.TestCloudConfig other =
                Asset<PlayerProgressCloudConfigTests.TestCloudConfig>();
            other.Id = "second.cloud";
            SetLogins(other, login);
            PlayerCloudRuntime second = other.CreateRuntime("editor", _dispatcher);
            try
            {
                Assert.That((await second.SignInAsync(login.ProviderId)).Outcome,
                    Is.EqualTo(PlayerAuthenticationOutcome.SignedIn));
                Assert.That(second.CurrentSession.Authority, Is.EqualTo("second.cloud"));
            }
            finally
            {
                await second.CloseAsync();
            }
            Assert.That(login.Creations, Is.EqualTo(2));
        }

        [TestCase("other.login", "access.token")]
        [TestCase("test.login", "wrong.kind")]
        public void Exchange_WhenCredentialMismatch_DoesNotCallSdk(string id, string kind)
        {
            ExchangeConfig config = Asset<ExchangeConfig>();
            using (PlayerLoginCredential credential = new PlayerLoginCredential(id, kind, "synthetic"))
            {
                Assert.Throws<InvalidOperationException>(() => config.Capture().ExchangeAsync(Sdk(), credential));
            }
            Assert.That(config.Calls, Is.Zero);
        }

        [Test]
        public void Exchange_WhenMissingOrDisposedInput_RejectsBeforeCallback()
        {
            ExchangeConfig config = Asset<ExchangeConfig>();
            UnityCloudLoginExchangeRegistration exchange = config.Capture();
            using (PlayerLoginCredential credential = new PlayerLoginCredential("test.login", "access.token", "test"))
            {
                Assert.Throws<ArgumentNullException>(() => exchange.ExchangeAsync(null, credential));
                Assert.Throws<ArgumentNullException>(() => exchange.ExchangeAsync(Sdk(), null));
                credential.Dispose();
                Assert.Throws<ObjectDisposedException>(() => exchange.ExchangeAsync(Sdk(), credential));
            }
            Assert.That(config.Calls, Is.Zero);
        }

        [Test]
        public async Task Adapter_WhenExchangeFails_DrainsAndAllowsOwnedClose()
        {
            ExchangeConfig exchange = Asset<ExchangeConfig>();
            exchange.Fail = true;
            UnityPlayerProgressCloudConfig cloud = Cloud(exchange);
            Login(cloud);
            PlayerCloudRuntime runtime = cloud.CreateRuntime("editor", _dispatcher);
            IUnityAuthenticationSignInProvider adapter = CaptureAdapters(runtime).Single();
            try
            {
                await AsyncAssert.ThrowsAsync<InvalidOperationException>(async () => await adapter.SignInAsync(Sdk(), default).ConfigureAwait(false));
                Assert.That(adapter.HasPendingWork, Is.False);
                await adapter.CloseAsync();
                await adapter.CloseAsync();
            }
            finally
            {
                await adapter.CloseAsync();
                await runtime.CloseAsync();
            }
        }

        [Test]
        public async Task Adapter_WhenCanceledDuringExchange_CloseWaitsForDrain()
        {
            ExchangeConfig exchange = Asset<ExchangeConfig>();
            TaskCompletionSource<bool> gate = new TaskCompletionSource<bool>();
            exchange.Operation = gate.Task;
            UnityPlayerProgressCloudConfig cloud = Cloud(exchange);
            Login(cloud);
            PlayerCloudRuntime runtime = cloud.CreateRuntime("editor", _dispatcher);
            IUnityAuthenticationSignInProvider adapter = CaptureAdapters(runtime).Single();
            using (CancellationTokenSource cancellation = new CancellationTokenSource())
            {
                Task signIn = adapter.SignInAsync(Sdk(), cancellation.Token);
                cancellation.Cancel();
                Task close = adapter.CloseAsync();
                Assert.That(close.IsCompleted, Is.False);
                gate.SetResult(true);
                try
                {
                    await signIn;
                    Assert.Fail("Canceled exchange must not report success.");
                }
                catch (OperationCanceledException)
                {
                    await close;
                    Assert.That(adapter.HasPendingWork, Is.False);
                }
                finally
                {
                    gate.TrySetResult(true);
                    await adapter.CloseAsync();
                    await runtime.CloseAsync();
                }
            }
        }

        [UnityTest]
        public IEnumerator Inspector_WhenNarrow_AuthorsExchangeWithUndo() => Inspector(340f);

        [UnityTest]
        public IEnumerator Inspector_WhenWide_AuthorsExchangeWithUndo() => Inspector(720f);

        private IEnumerator Inspector(float width)
        {
            ExchangeConfig exchange = Asset<ExchangeConfig>();
            exchange.name = "Exchange Fixture";
            UnityPlayerProgressCloudConfig cloud = Cloud(exchange);
            UnityEngine.Object[] previousSelection = Selection.objects;
            EditorWindow previousFocus = EditorWindow.focusedWindow;
            HashSet<int> windows = new HashSet<int>(Resources.FindObjectsOfTypeAll<EditorWindow>()
                .Select(window => window.GetInstanceID()));
            EditorWindow host = null;
            object previousDebugView = null;
            bool debugging = false;
            try
            {
                EditorUtility.OpenPropertyEditor(cloud);
                host = Resources.FindObjectsOfTypeAll<EditorWindow>()
                    .Single(window => !windows.Contains(window.GetInstanceID()));
                host.position = new Rect(40f, 40f, width, 900f);
                host.Focus();
                ActiveEditorTracker tracker = (ActiveEditorTracker)host.GetType()
                    .GetProperty("tracker", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .GetValue(host);
                double deadline = EditorApplication.timeSinceStartup + 5d;
                while (!tracker.activeEditors.Any(item => item is PlayerProgressCloudConfigEditor) &&
                    EditorApplication.timeSinceStartup < deadline)
                {
                    yield return null;
                }
                PlayerProgressCloudConfigEditor editor = tracker.activeEditors
                    .OfType<PlayerProgressCloudConfigEditor>().Single();
                editor.serializedObject.FindProperty("exchanges").isExpanded = true;
                foreach (EditorWindow window in Resources.FindObjectsOfTypeAll<EditorWindow>())
                {
                    if (window.GetType().FullName == "UnityEditor.GUIViewDebuggerWindow")
                    {
                        previousDebugView = Field(window, "m_Inspected");
                    }
                }
                DebugCall("DebugWindow", typeof(EditorWindow)
                    .GetField("m_Parent", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(host));
                debugging = true;
                Rect rect = default;
                deadline = EditorApplication.timeSinceStartup + 5d;
                do
                {
                    host.Repaint();
                    yield return null;
                    if (FindExchangeRect(out rect))
                    {
                        break;
                    }
                }
                while (EditorApplication.timeSinceStartup < deadline);
                Assert.That(rect.width, Is.GreaterThan(0f), "The existing cloud Inspector must expose the exchange.");
                Assert.That(rect.xMax, Is.LessThanOrEqualTo(host.position.width));
                host.SendEvent(new Event
                {
                    type = EventType.MouseDown, mousePosition = rect.center, button = 0, clickCount = 1
                });
                host.SendEvent(new Event
                {
                    type = EventType.MouseUp, mousePosition = rect.center, button = 0, clickCount = 1
                });
                host.SendEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.Delete });
                Undo.FlushUndoRecordObjects();
                yield return null;
                Assert.Throws<InvalidOperationException>(() => cloud.CaptureExchanges(),
                    "Deleting the reference through the native ObjectField must leave an actionable invalid entry.");
                Undo.PerformUndo();
                yield return null;
                Assert.That(cloud.SupportsLogin("test.login"), Is.True);
                Undo.PerformRedo();
                yield return null;
                Assert.Throws<InvalidOperationException>(() => cloud.CaptureExchanges());
                TestContext.WriteLine($"Native cloud Inspector width {width}: " +
                    "exchange reference Delete, Undo/Redo passed.");
            }
            finally
            {
                if (debugging)
                {
                    DebugCall("StopDebugging");
                    if (previousDebugView != null)
                    {
                        DebugCall("DebugWindow", previousDebugView);
                    }
                }
                if (host != null)
                {
                    host.Close();
                }
                Selection.objects = previousSelection;
                if (previousFocus != null)
                {
                    previousFocus.Focus();
                }
            }
        }

        private static bool FindExchangeRect(out Rect rect)
        {
            Type type = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.IMGUIDrawInstruction", true);
            IList instructions = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(type));
            DebugCall("GetDrawInstructions", instructions, false);
            foreach (object instruction in instructions)
            {
                GUIContent content = (GUIContent)type.GetField("usedGUIContent").GetValue(instruction);
                if (content?.text != null && content.text.Contains("Exchange Fixture"))
                {
                    rect = (Rect)type.GetField("rect").GetValue(instruction);
                    return true;
                }
            }
            rect = default;
            return false;
        }

        private static void DebugCall(string method, params object[] arguments)
        {
            typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GUIViewDebuggerHelper", true)
                .GetMethod(method, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                .Invoke(null, arguments);
        }

        private T Asset<T>() where T : ScriptableObject
        {
            T asset = ScriptableObject.CreateInstance<T>();
            _assets.Add(asset);
            return asset;
        }

        private UnityPlayerProgressCloudConfig Cloud(params ExchangeConfig[] exchanges)
        {
            UnityPlayerProgressCloudConfig cloud = Asset<UnityPlayerProgressCloudConfig>();
            using (SerializedObject serialized = new SerializedObject(cloud))
            {
                serialized.FindProperty("authentication").objectReferenceValue =
                    Asset<UnityPlayerAuthenticationConfig>();
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            ConfigureExchanges(cloud, exchanges);
            return cloud;
        }

        private PlayerProgressCloudConfigTests.TestLoginConfig Login(PlayerProgressCloudConfig cloud)
        {
            PlayerProgressCloudConfigTests.TestLoginConfig login =
                Asset<PlayerProgressCloudConfigTests.TestLoginConfig>();
            JsonUtility.FromJsonOverwrite("{\"enabledHosts\":[\"editor\"]}", login);
            SetLogins(cloud, login);
            return login;
        }

        private static void SetLogins(PlayerProgressCloudConfig cloud, PlayerLoginProviderConfig login)
        {
            using (SerializedObject serialized = new SerializedObject(cloud))
            {
                SerializedProperty list = serialized.FindProperty("loginProviders");
                list.arraySize = 1;
                list.GetArrayElementAtIndex(0).objectReferenceValue = login;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void ConfigureExchanges(UnityPlayerProgressCloudConfig cloud, params ExchangeConfig[] configs)
        {
            using (SerializedObject serialized = new SerializedObject(cloud))
            {
                SerializedProperty list = serialized.FindProperty("exchanges");
                list.arraySize = configs.Length;
                for (int index = 0; index < configs.Length; index++)
                {
                    list.GetArrayElementAtIndex(index).objectReferenceValue = configs[index];
                }
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static IEnumerable<IUnityAuthenticationSignInProvider> CaptureAdapters(PlayerCloudRuntime runtime)
        {
            // Exercise the exact production composition delegate without initializing real Unity Services.
            object authentication = Field(runtime, "_authentication");
            object host = Field(authentication, "_host");
            return ((Func<IAuthenticationService, IEnumerable<IUnityAuthenticationSignInProvider>>)
                Field(host, "_createProviders"))(Sdk());
        }

        private static object Field(object target, string name) => target.GetType()
            .GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(target);

        private static IAuthenticationService Sdk() => DispatchProxy.Create<IAuthenticationService, SdkProxy>();

        public class SdkProxy : DispatchProxy
        {
            protected override object Invoke(MethodInfo targetMethod, object[] args) =>
                throw new InvalidOperationException("The isolated exchange must not access real SDK state.");
        }

        public sealed class ExchangeConfig : UnityCloudLoginExchangeConfig
        {
            internal string Id = "test.login";
            internal string[] Hosts = { "editor" };
            internal int Calls;
            internal string SeenSecret;
            internal bool ReturnNull;
            internal bool ThrowOnCapture;
            internal bool Fail;
            internal Task Operation = Task.CompletedTask;

            public override UnityCloudLoginExchangeRegistration Capture()
            {
                if (ThrowOnCapture)
                {
                    throw new InvalidOperationException("Synthetic capture failure.");
                }
                if (ReturnNull)
                {
                    return null;
                }
                bool fail = Fail;
                Task operation = Operation;
                return new UnityCloudLoginExchangeRegistration(Id, "access.token", Hosts, (sdk, credential) =>
                {
                    Calls++;
                    SeenSecret = credential.Secret;
                    if (fail)
                    {
                        throw new InvalidOperationException("Synthetic exchange failure.");
                    }
                    return operation;
                });
            }
        }
    }
}
