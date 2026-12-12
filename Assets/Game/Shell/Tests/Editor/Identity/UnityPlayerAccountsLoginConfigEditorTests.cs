using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Game.Editor;
using Game.Persistent;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Game.Tests
{
    public sealed class UnityPlayerAccountsLoginConfigEditorTests
    {
        private const BindingFlags InstanceFields = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly List<UnityEngine.Object> _objects = new List<UnityEngine.Object>();
        private EditorWindow _previousFocus;
        private UnityEngine.Object[] _previousSelection;
        private object _previousDebugView;
        private bool _isDebugging;

        [SetUp]
        public void SetUp()
        {
            _previousFocus = EditorWindow.focusedWindow;
            _previousSelection = Selection.objects;
        }

        [TearDown]
        public void TearDown()
        {
            if (_isDebugging)
            {
                DebugCall("StopDebugging");
                if (_previousDebugView != null)
                {
                    DebugCall("DebugWindow", _previousDebugView);
                }
                _isDebugging = false;
            }
            for (int index = _objects.Count - 1; index >= 0; index--)
            {
                UnityEngine.Object item = _objects[index];
                if (item == null)
                {
                    continue;
                }
                Undo.ClearUndo(item);
                if (item is EditorWindow window)
                {
                    window.Close();
                }
                else
                {
                    UnityEngine.Object.DestroyImmediate(item);
                }
            }
            _objects.Clear();
            Selection.objects = _previousSelection;
            if (_previousFocus != null)
            {
                _previousFocus.Focus();
            }
        }

        [Test]
        public void EditorSelection_WhenProviderDiffers_RetainsSpecificAndGenericInspectors()
        {
            Assert.That(Inspect(Asset<UnityPlayerAccountsLoginConfig>()),
                Is.TypeOf<UnityPlayerAccountsLoginConfigEditor>());
            Assert.That(Inspect(Asset<PlayerProgressCloudConfigTests.TestLoginConfig>()),
                Is.TypeOf<PlayerLoginProviderConfigEditor>());
        }

        [TestCase(null, "Missing Client ID")]
        [TestCase("", "Missing Client ID")]
        [TestCase("  ", "Missing Client ID")]
        [TestCase(" padded", "Invalid Client ID")]
        [TestCase("padded ", "Invalid Client ID")]
        [TestCase("test-client", "Configured locally")]
        public void Refresh_WhenClientIdChanges_ReportsLocalConfigurationOnly(string clientId, string expected)
        {
            UnityPlayerAccountsLoginConfig provider = Asset<UnityPlayerAccountsLoginConfig>();
            string before = EditorJsonUtility.ToJson(provider);
            UnityPlayerAccountsLoginConfigEditor editor = (UnityPlayerAccountsLoginConfigEditor)Inspect(provider);
            Set(editor, "_readClientId", new Func<string>(() => clientId));
            Invoke(editor, "RefreshDetails");
            Assert.That(Field<string>(editor, "_status"), Is.EqualTo(expected));
            Assert.That(Field<string>(editor, "_providerId"), Is.EqualTo(provider.ProviderId));
            Assert.That(Field<string>(editor, "_providerName"), Is.EqualTo(provider.DisplayName));
            if (expected == "Configured locally")
            {
                Assert.That(Field<string>(editor, "_message"), Does.Contain("does not verify"));
            }
            Assert.That(EditorJsonUtility.ToJson(provider), Is.EqualTo(before));
        }

        [Test]
        public void Refresh_WhenSettingsReadFails_ClearsStaleClientIdAndRecovers()
        {
            UnityPlayerAccountsLoginConfigEditor editor = CreateEditor();
            Set(editor, "_readClientId", new Func<string>(() => "old-client"));
            Invoke(editor, "RefreshDetails");
            Set(editor, "_readClientId", new Func<string>(() => throw new InvalidOperationException("synthetic")));
            Assert.DoesNotThrow(() => Invoke(editor, "RefreshDetails"));
            Assert.That(Field<string>(editor, "_clientId"), Is.Empty);
            Assert.That(Field<string>(editor, "_status"), Is.EqualTo("Configuration unavailable"));
            Set(editor, "_readClientId", new Func<string>(() => "new-client"));
            Invoke(editor, "RefreshDetails");
            Assert.That(Field<string>(editor, "_clientId"), Is.EqualTo("new-client"));
        }

        [Test]
        public void Platforms_WhenDefaultCatalog_ShowsProviderCapabilitiesWithoutEnablingThem()
        {
            UnityPlayerAccountsLoginConfig provider = Asset<UnityPlayerAccountsLoginConfig>();
            string before = EditorJsonUtility.ToJson(provider);
            UnityPlayerAccountsLoginConfigEditor editor = (UnityPlayerAccountsLoginConfigEditor)Inspect(provider);
            string[] rows = Field<string[]>(editor, "_platformRows");
            Assert.That(rows.Length, Is.EqualTo(PlayerLoginPlatformCatalog.Default.Platforms.Count));
            for (int index = 0; index < rows.Length; index++)
            {
                PlayerLoginPlatformDescriptor platform = PlayerLoginPlatformCatalog.Default.Platforms[index];
                Assert.That(rows[index], Is.EqualTo(platform.DisplayName +
                    (provider.SupportsHost(platform.Id) ? " — Supported" : " — Not supported")));
            }
            Assert.That(rows.Last(), Is.EqualTo("WebGL — Not supported"));
            Assert.That(EditorJsonUtility.ToJson(provider), Is.EqualTo(before));
        }

        [Test]
        public void Platforms_WhenCapabilityThrows_KeepsInspectorUsableAndClearsStaleRows()
        {
            UnityPlayerAccountsLoginConfigEditor editor = CreateEditor();
            Set(editor, "_supportsHost", new Func<string, bool>(_ => throw new InvalidOperationException("synthetic")));
            Assert.DoesNotThrow(() => Invoke(editor, "RefreshDetails"));
            Assert.That(Field<string[]>(editor, "_platformRows"), Is.Empty);
            Assert.That(Field<string>(editor, "_platformError"), Does.Contain("Refresh"));
            Set(editor, "_supportsHost", null);
            Invoke(editor, "RefreshDetails");
            Assert.That(Field<string[]>(editor, "_platformRows"), Has.Length.EqualTo(7));
            Assert.That(Field<string>(editor, "_platformError"), Is.Null);
        }

        [Test]
        public void Settings_WhenOpened_UsesInstalledSdkDestinationAndContainsNavigationFailure()
        {
            UnityPlayerAccountsLoginConfigEditor editor = CreateEditor();
            string destination = null;
            Set(editor, "_openSettings", new Action<string>(path => destination = path));
            Invoke(editor, "OpenSettings");
            Assert.That(destination, Is.EqualTo("Project/Services/Unity Player Accounts"));
            Set(editor, "_openSettings", new Action<string>(_ => throw new InvalidOperationException("synthetic")));
            Assert.DoesNotThrow(() => Invoke(editor, "OpenSettings"));
            Assert.That(Field<string>(editor, "_navigationError"), Does.Contain("Services > Unity Player Accounts"));
        }

        [UnityTest]
        public IEnumerator Refresh_WhenQueuedRepeatedly_CoalescesReadsAndStopsAfterDisposal()
        {
            UnityPlayerAccountsLoginConfigEditor editor = CreateEditor();
            int reads = 0;
            Set(editor, "_readClientId", new Func<string>(() => { reads++; return "test-client"; }));
            Invoke(editor, "QueueRefresh");
            Invoke(editor, "QueueRefresh");
            yield return WaitFor(() => !Field<bool>(editor, "_isQueued"));
            Assert.That(reads, Is.EqualTo(1));
            Invoke(editor, "QueueRefresh");
            UnityEngine.Object.DestroyImmediate(editor);
            for (int index = 0; index < 4; index++)
            {
                yield return null;
            }
            Assert.That(reads, Is.EqualTo(1));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator Refresh_WhenSerializedSettingsChangeOrUndoOccurs_UpdatesAfterDebounce()
        {
            UnityPlayerAccountsLoginConfigEditor editor = CreateEditor();
            PlayerProgressCloudConfigTests.TestLoginConfig settings =
                Asset<PlayerProgressCloudConfigTests.TestLoginConfig>();
            Set(editor, "_readClientId",
                new Func<string>(() => settings.SupportedHosts.Length == 0 ? "" : "test-client"));
            Invoke(editor, "RefreshDetails");
            using (SerializedObject serialized = new SerializedObject(settings))
            {
                serialized.FindProperty("supportedHosts").arraySize = 0;
                serialized.ApplyModifiedProperties();
            }
            Undo.FlushUndoRecordObjects();
            yield return WaitFor(() => Field<string>(editor, "_status") == "Missing Client ID");
            Undo.PerformUndo();
            yield return WaitFor(() => Field<string>(editor, "_status") == "Configured locally");
            Undo.PerformRedo();
            yield return WaitFor(() => Field<string>(editor, "_status") == "Missing Client ID");
        }

        [UnityTest]
        public IEnumerator Inspector_WhenNarrow_ReadOnlyFieldsAndNativeButtonsWork() => NativeInspector(340f);

        [UnityTest]
        public IEnumerator Inspector_WhenWide_ReadOnlyFieldsAndNativeButtonsWork() => NativeInspector(720f);

        private IEnumerator NativeInspector(float width)
        {
            UnityPlayerAccountsLoginConfig provider = Asset<UnityPlayerAccountsLoginConfig>();
            provider.name = "Login Editor Test";
            string before = EditorJsonUtility.ToJson(provider);
            HashSet<int> previousWindows = new HashSet<int>(Resources.FindObjectsOfTypeAll<EditorWindow>()
                .Select(window => window.GetInstanceID()));
            EditorUtility.OpenPropertyEditor(provider);
            EditorWindow host = Resources.FindObjectsOfTypeAll<EditorWindow>()
                .Single(window => !previousWindows.Contains(window.GetInstanceID()));
            _objects.Add(host);
            host.position = new Rect(40f, 40f, width, 900f);
            host.Focus();
            ActiveEditorTracker tracker = (ActiveEditorTracker)host.GetType()
                .GetProperty("tracker", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .GetValue(host);
            yield return WaitFor(() => tracker.activeEditors.Any(item => item is UnityPlayerAccountsLoginConfigEditor));
            UnityPlayerAccountsLoginConfigEditor editor = tracker.activeEditors
                .OfType<UnityPlayerAccountsLoginConfigEditor>().Single();
            int reads = 0;
            string clientId = "initial-client";
            string destination = null;
            Set(editor, "_readClientId", new Func<string>(() => { reads++; return clientId; }));
            Set(editor, "_openSettings", new Action<string>(path => destination = path));
            Invoke(editor, "RefreshDetails");
            StartDebugging(host);
            yield return WaitForDraw(host, "Refresh");
            Assert.That(FindRect("Refresh").xMax, Is.LessThanOrEqualTo(host.position.width));
            Assert.That(FindRect("Open Unity Player Accounts Settings").xMax,
                Is.LessThanOrEqualTo(host.position.width));
            int capturedReads = reads;
            host.Repaint();
            yield return null;
            yield return null;
            Assert.That(reads, Is.EqualTo(capturedReads), "Repaint must not reload SDK configuration.");
            clientId = "updated-client";
            Click(host, FindRect("Refresh").center);
            yield return WaitFor(() => Field<string>(editor, "_clientId") == clientId);
            Assert.That(reads, Is.EqualTo(capturedReads + 1));
            yield return WaitForDraw(host, "updated-client");
            Click(host, FindRect("updated-client").center);
            host.SendEvent(new Event { type = EventType.KeyDown, keyCode = KeyCode.X, character = 'x' });
            Assert.That(Field<string>(editor, "_clientId"), Is.EqualTo(clientId));
            Assert.That(EditorJsonUtility.ToJson(provider), Is.EqualTo(before));
            yield return WaitForDraw(host, "Open Unity Player Accounts Settings");
            Click(host, FindRect("Open Unity Player Accounts Settings").center);
            Assert.That(destination, Is.EqualTo("Project/Services/Unity Player Accounts"));
            Assert.That(EditorJsonUtility.ToJson(provider), Is.EqualTo(before));
            TestContext.WriteLine($"Native {host.GetType().Name} at width {width}: read-only Client ID, " +
                "cached repaint, Refresh and settings navigation callback passed.");
        }

        private static IEnumerator WaitFor(Func<bool> ready)
        {
            double deadline = EditorApplication.timeSinceStartup + 5d;
            while (!ready() && EditorApplication.timeSinceStartup < deadline)
            {
                yield return null;
            }
            Assert.That(ready(), Is.True, "Editor state did not settle before the deadline.");
        }

        private void StartDebugging(EditorWindow window)
        {
            foreach (EditorWindow existing in Resources.FindObjectsOfTypeAll<EditorWindow>())
            {
                if (existing.GetType().FullName == "UnityEditor.GUIViewDebuggerWindow")
                {
                    _previousDebugView = existing.GetType().GetField("m_Inspected", InstanceFields)?.GetValue(existing);
                    break;
                }
            }
            DebugCall("DebugWindow", typeof(EditorWindow).GetField("m_Parent", InstanceFields).GetValue(window));
            _isDebugging = true;
        }

        private static IEnumerator WaitForDraw(EditorWindow window, string text)
        {
            double deadline = EditorApplication.timeSinceStartup + 5d;
            do
            {
                window.Repaint();
                yield return null;
                if (TryFindRect(text, out _))
                {
                    yield break;
                }
            }
            while (EditorApplication.timeSinceStartup < deadline);
            Assert.Fail($"Inspector did not draw '{text}' before the deadline.");
        }

        private static Rect FindRect(string text)
        {
            Assert.That(TryFindRect(text, out Rect rect), Is.True, $"Inspector must draw '{text}'.");
            return rect;
        }

        private static bool TryFindRect(string text, out Rect rect)
        {
            Type type = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.IMGUIDrawInstruction", true);
            IList instructions = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(type));
            DebugCall("GetDrawInstructions", instructions, false);
            foreach (object instruction in instructions)
            {
                GUIContent content = (GUIContent)type.GetField("usedGUIContent").GetValue(instruction);
                if (content?.text == text)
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

        private static void Click(EditorWindow window, Vector2 point)
        {
            window.SendEvent(new Event { type = EventType.MouseDown, mousePosition = point, button = 0 });
            window.SendEvent(new Event { type = EventType.MouseUp, mousePosition = point, button = 0 });
        }

        private UnityPlayerAccountsLoginConfigEditor CreateEditor() =>
            (UnityPlayerAccountsLoginConfigEditor)Inspect(Asset<UnityPlayerAccountsLoginConfig>());
        private UnityEditor.Editor Inspect(UnityEngine.Object target)
        {
            UnityEditor.Editor editor = UnityEditor.Editor.CreateEditor(target);
            _objects.Add(editor);
            return editor;
        }

        private T Asset<T>() where T : ScriptableObject
        {
            T value = ScriptableObject.CreateInstance<T>();
            _objects.Add(value);
            return value;
        }

        private static T Field<T>(object target, string name) =>
            (T)target.GetType().GetField(name, InstanceFields).GetValue(target);
        private static void Set(object target, string name, object value) =>
            target.GetType().GetField(name, InstanceFields).SetValue(target, value);
        private static void Invoke(object target, string name) =>
            target.GetType().GetMethod(name, InstanceFields).Invoke(target, null);
    }
}
