using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Game.Editor;
using Game.Persistent;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using TestCloud = Game.Tests.PlayerProgressCloudConfigTests.TestCloudConfig;
using TestLogin = Game.Tests.PlayerProgressCloudConfigTests.TestLoginConfig;

namespace Game.Tests
{
    public sealed class PlayerCloudPlatformEditorTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
        private readonly List<UnityEngine.Object> _objects = new List<UnityEngine.Object>();
        private EditorWindow _previousFocus;
        private object _previousDebugView;
        private bool _isDebugging;

        [SetUp]
        public void SetUp() => _previousFocus = EditorWindow.focusedWindow;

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
            if (_previousFocus != null)
            {
                _previousFocus.Focus();
            }
        }

        [Test]
        public void Inspector_WhenDefaultProvider_ListsWebglWithoutGrantingSupport()
        {
            TestCloud cloud = Cloud(Asset<UnityPlayerAccountsLoginConfig>());
            cloud.SupportedId = "unity.player.accounts";
            PlayerProgressCloudConfigEditor editor = Inspect(cloud);
            Assert.That(Rows(editor), Has.Count.EqualTo(7));
            Assert.That(Rows(editor)[6].Id, Is.EqualTo("webgl"));
            Assert.That(Support(editor)[6], Is.False);
            Assert.That(Support(editor)[0], Is.True);
        }

        [Test]
        public void Inspector_WhenCustomCatalog_DiscoversConsumerRowWithoutManagerRegistration()
        {
            TestLogin login = Asset<TestLogin>();
            login.SupportedHosts = new[] { "test.console" };
            TestCloud cloud = Cloud(login, "test.console");
            cloud.Catalog = PlayerLoginPlatformCatalogTests.CustomCatalog();
            PlayerProgressCloudConfigEditor editor = Inspect(cloud);
            Assert.That(Rows(editor), Has.Count.EqualTo(8));
            Assert.That(Rows(editor)[7].DisplayName, Is.EqualTo("Test Console"));
            Assert.That(Support(editor)[7], Is.True);
            Assert.That(Field<string>(editor, "_validationError"), Is.Null);
            Assert.That(GameLoginProviderSelection.ResolveHost(false, RuntimePlatform.Switch, cloud.PlatformCatalog),
                Is.EqualTo(Rows(editor)[7].Id));
            Assert.That(cloud.CaptureLogins("test.console"), Is.EqualTo(new[] { login }));
            Assert.That(login.Creations, Is.Zero);
        }

        [Test]
        public void Inspector_WhenProviderChangesInSerializedEvent_RefreshesUnappliedReference()
        {
            TestLogin first = Asset<TestLogin>();
            TestLogin second = Asset<TestLogin>();
            second.SupportedHosts = new[] { "webgl" };
            TestCloud cloud = Cloud(first);
            PlayerProgressCloudConfigEditor editor = Inspect(cloud);
            SerializedProperty entry = editor.serializedObject.FindProperty("logins").GetArrayElementAtIndex(0);
            entry.FindPropertyRelative("provider").objectReferenceValue = second;
            Invoke(editor, "RefreshPlatforms");
            Assert.That(Support(editor)[0], Is.False);
            Assert.That(Support(editor)[6], Is.True);
            Assert.That(cloud.CaptureLogins("editor"), Is.Empty);
            Assert.That(first.Creations + second.Creations, Is.Zero);
        }

        [Test]
        public void Inspector_WhenEntryChanges_UsesSelectedProviderInstance()
        {
            TestLogin first = Asset<TestLogin>();
            TestLogin second = Asset<TestLogin>();
            second.SupportedHosts = new[] { "webgl" };
            TestCloud cloud = Cloud(first);
            PlayerProgressCloudConfigEditor editor = Inspect(cloud);
            SerializedProperty entries = editor.serializedObject.FindProperty("logins");
            entries.arraySize = 2;
            entries.GetArrayElementAtIndex(1).FindPropertyRelative("provider").objectReferenceValue = second;
            typeof(PlayerProgressCloudConfigEditor).GetField("_selectedLogin", PrivateInstance).SetValue(editor, 1);
            Invoke(editor, "RefreshPlatforms");
            Assert.That(Support(editor)[0], Is.False);
            Assert.That(Support(editor)[6], Is.True);
        }

        [Test]
        public void Inspector_WhenUnknownOrUnsupportedSelection_PreservesSerializedIdsForRepair()
        {
            TestCloud cloud = Cloud(Asset<TestLogin>(), "future.console", "webgl");
            string before = EditorJsonUtility.ToJson(cloud);
            PlayerProgressCloudConfigEditor editor = Inspect(cloud);
            Assert.That(Field<string>(editor, "_validationError"), Is.Not.Empty);
            Assert.That(EditorJsonUtility.ToJson(cloud), Is.EqualTo(before));
            Assert.That(Support(editor)[6], Is.False);
        }

        [Test]
        public void Inspector_WhenProviderOrCatalogUnavailable_DisplaysErrorWithoutThrowing()
        {
            TestLogin login = Asset<TestLogin>();
            TestCloud cloud = Cloud(login);
            PlayerProgressCloudConfigEditor editor = Inspect(cloud);
            login.ThrowOnSupport = true;
            Assert.DoesNotThrow(() => Invoke(editor, "RefreshValidation"));
            Assert.That(Field<string>(editor, "_platformError"), Does.Contain("capability"));
            Assert.That(Support(editor), Has.All.False);
            cloud.Catalog = null;
            Assert.DoesNotThrow(() => Invoke(editor, "RefreshValidation"));
            Assert.That(Rows(editor), Is.Empty);
            Assert.That(Field<string>(editor, "_platformError"), Does.Contain("catalog"));
            cloud.Catalog = PlayerLoginPlatformCatalog.Default;
            PlayerLoginPlatformCatalogTests.SetEntries(cloud, null);
            Assert.DoesNotThrow(() => Invoke(editor, "RefreshValidation"));
            Assert.That(Support(editor), Has.All.False);
            Assert.That(Field<string>(editor, "_validationError"), Does.Contain("provider"));
        }

        [UnityTest]
        public IEnumerator Inspector_WhenReferencedProviderEditedOrUndone_InvalidatesCachedSupport()
        {
            TestLogin login = Asset<TestLogin>();
            PlayerProgressCloudConfigEditor editor = Inspect(Cloud(login));
            using (SerializedObject serialized = new SerializedObject(login))
            {
                serialized.FindProperty("supportedHosts").arraySize = 0;
                serialized.ApplyModifiedProperties();
            }
            Undo.FlushUndoRecordObjects();
            Assert.That(login.SupportedHosts, Is.Empty, "The provider's serialized list must be applied.");
            yield return WaitForSupport(editor, 0, false);
            Assert.That(Support(editor), Has.All.False);
            Undo.PerformUndo();
            yield return WaitForSupport(editor, 0, true);
            Undo.PerformRedo();
            yield return WaitForSupport(editor, 0, false);
            Assert.That(Support(editor), Has.All.False);
        }

        [UnityTest]
        public IEnumerator Inspector_WhenDestroyedWithQueuedRefresh_RemovesDelayedWork()
        {
            TestLogin login = Asset<TestLogin>();
            PlayerProgressCloudConfigEditor editor = Inspect(Cloud(login));
            Invoke(editor, "QueueValidation");
            Assert.That(Field<bool>(editor, "_isQueued"), Is.True);
            UnityEngine.Object.DestroyImmediate(editor);
            int checks = login.SupportChecks;
            yield return null;
            yield return null;
            Assert.That(login.SupportChecks, Is.EqualTo(checks));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator Manager_WhenNarrow_NativeCustomPlatformToggleAndUndoWork() => NativeWorkflow(340f);

        [UnityTest]
        public IEnumerator Manager_WhenWide_NativeCustomPlatformToggleAndUndoWork() => NativeWorkflow(720f);

        private IEnumerator NativeWorkflow(float width)
        {
            TestLogin login = Asset<TestLogin>();
            login.name = "Test Login";
            login.SupportedHosts = new[] { "test.console" };
            TestCloud cloud = Cloud(login);
            cloud.Catalog = PlayerLoginPlatformCatalogTests.CustomCatalog();
            PlayerProgressManagerWindow window = Asset<PlayerProgressManagerWindow>();
            window.AssignCloud(cloud);
            window.ShowUtility();
            window.position = new Rect(40f, 40f, width, 900f);
            window.Focus();
            StartDebugging(window);
            yield return WaitForDraw(window, "Test Console");
            Rect toggle = FindDrawRect("Test Console");
            Assert.That(toggle.width, Is.GreaterThan(0f));
            Assert.That(toggle.xMin, Is.GreaterThanOrEqualTo(0f));
            Assert.That(toggle.xMax, Is.LessThanOrEqualTo(window.position.width));
            Assert.That(toggle.yMax, Is.LessThanOrEqualTo(window.position.height));
            int checks = login.SupportChecks;
            string before = EditorJsonUtility.ToJson(cloud);
            window.Repaint();
            yield return null;
            yield return null;
            Assert.That(login.SupportChecks, Is.EqualTo(checks), "Repaint must use cached instance capabilities.");
            Assert.That(EditorJsonUtility.ToJson(cloud), Is.EqualTo(before), "Drawing must not rewrite configuration.");
            Click(window, toggle.center);
            Undo.FlushUndoRecordObjects();
            yield return null;
            yield return null;
            Assert.That(cloud.CaptureLogins("test.console"), Has.Count.EqualTo(1), "Native toggle must select the ID.");
            Undo.PerformUndo();
            yield return null;
            yield return null;
            Assert.That(cloud.CaptureLogins("test.console"), Is.Empty);
            Undo.PerformRedo();
            yield return null;
            yield return null;
            Assert.That(cloud.CaptureLogins("test.console"), Has.Count.EqualTo(1));
            Assert.That(login.Creations, Is.Zero);
            using (SerializedObject serialized = new SerializedObject(login))
            {
                serialized.FindProperty("supportedHosts").arraySize = 0;
                serialized.ApplyModifiedProperties();
            }
            Undo.FlushUndoRecordObjects();
            yield return null;
            yield return null;
            PlayerProgressCloudConfigEditor editor = Field<PlayerProgressCloudConfigEditor>(window, "_cloudEditor");
            yield return WaitForSupport(editor, 7, false);
            Assert.Throws<InvalidOperationException>(cloud.Validate);
            yield return WaitForDraw(window, "Test Console");
            Click(window, FindDrawRect("Test Console").center);
            yield return null;
            yield return null;
            Assert.That(cloud.CaptureLogins("test.console"), Is.Empty,
                "A selected platform must remain removable after the provider stops supporting it.");
            TestContext.WriteLine("Manager native toggle, Undo/Redo and unsupported removal passed " +
                $"at width {width}; " +
                $"row {toggle}.");
        }

        private static IEnumerator WaitForSupport(PlayerProgressCloudConfigEditor editor, int index, bool expected)
        {
            double deadline = EditorApplication.timeSinceStartup + 5d;
            while (Support(editor)[index] != expected && EditorApplication.timeSinceStartup < deadline)
            {
                yield return null;
            }
            Assert.That(Support(editor)[index], Is.EqualTo(expected),
                "The debounced callback must refresh capabilities after the serialized change.");
        }

        private void StartDebugging(EditorWindow window)
        {
            foreach (EditorWindow existing in Resources.FindObjectsOfTypeAll<EditorWindow>())
            {
                if (existing.GetType().FullName == "UnityEditor.GUIViewDebuggerWindow")
                {
                    _previousDebugView = existing.GetType().GetField("m_Inspected", PrivateInstance)?
                        .GetValue(existing);
                    break;
                }
            }
            object view = typeof(EditorWindow).GetField("m_Parent", PrivateInstance).GetValue(window);
            DebugCall("DebugWindow", view);
            _isDebugging = true;
        }

        private static IEnumerator WaitForDraw(EditorWindow window, string label)
        {
            double deadline = EditorApplication.timeSinceStartup + 5d;
            do
            {
                window.Repaint();
                yield return null;
                if (TryFindDrawRect(label, out _))
                {
                    yield break;
                }
            }
            while (EditorApplication.timeSinceStartup < deadline);
            Assert.Fail($"The production Manager did not repaint '{label}' before the deadline.");
        }

        private static Rect FindDrawRect(string label)
        {
            Assert.That(TryFindDrawRect(label, out Rect rect), Is.True,
                $"The production Manager must draw '{label}'.");
            return rect;
        }

        private static bool TryFindDrawRect(string label, out Rect rect)
        {
            Type instructionType = typeof(UnityEditor.Editor).Assembly.GetType(
                "UnityEditor.IMGUIDrawInstruction", true);
            IList instructions = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(instructionType));
            DebugCall("GetDrawInstructions", instructions, false);
            foreach (object instruction in instructions)
            {
                GUIContent content = (GUIContent)instructionType.GetField("usedGUIContent").GetValue(instruction);
                if (content != null && content.text == label)
                {
                    rect = (Rect)instructionType.GetField("rect").GetValue(instruction);
                    return true;
                }
            }
            rect = default;
            return false;
        }

        private static void DebugCall(string method, params object[] arguments)
        {
            Type helper = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.GUIViewDebuggerHelper", true);
            helper.GetMethod(method, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
                .Invoke(null, arguments);
        }

        private static void Click(EditorWindow window, Vector2 position)
        {
            window.SendEvent(new Event { type = EventType.MouseDown, mousePosition = position, button = 0 });
            window.SendEvent(new Event { type = EventType.MouseUp, mousePosition = position, button = 0 });
        }

        private static IReadOnlyList<PlayerLoginPlatformDescriptor> Rows(PlayerProgressCloudConfigEditor editor) =>
            Field<IReadOnlyList<PlayerLoginPlatformDescriptor>>(editor, "_platforms");
        private static bool[] Support(PlayerProgressCloudConfigEditor editor) =>
            Field<bool[]>(editor, "_supportedPlatforms");
        private static T Field<T>(object target, string name) =>
            (T)target.GetType().GetField(name, PrivateInstance).GetValue(target);
        private static void Invoke(object target, string name) =>
            target.GetType().GetMethod(name, PrivateInstance).Invoke(target, null);

        private PlayerProgressCloudConfigEditor Inspect(TestCloud cloud)
        {
            PlayerProgressCloudConfigEditor editor =
                (PlayerProgressCloudConfigEditor)UnityEditor.Editor.CreateEditor(cloud);
            _objects.Add(editor);
            return editor;
        }

        private TestCloud Cloud(PlayerLoginProviderConfig login, params string[] platforms)
        {
            TestCloud cloud = Asset<TestCloud>();
            cloud.Id = "test.cloud";
            cloud.name = "R4 Test Cloud";
            PlayerLoginPlatformCatalogTests.SetEntries(cloud, login, platforms);
            return cloud;
        }

        private T Asset<T>() where T : ScriptableObject
        {
            T asset = ScriptableObject.CreateInstance<T>();
            _objects.Add(asset);
            return asset;
        }
    }
}
