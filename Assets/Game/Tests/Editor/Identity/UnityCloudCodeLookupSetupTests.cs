using System;
using System.Collections;
using System.Collections.Generic;
using Game.Editor;
using Game.Persistent;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityArchitect.Platforms.Unity.Authentication;

namespace Game.Tests
{
    public sealed class UnityCloudCodeLookupSetupTests
    {
        private readonly List<UnityEngine.Object> _objects = new List<UnityEngine.Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object value in _objects)
            {
                if (value != null)
                {
                    UnityEngine.Object.DestroyImmediate(value);
                }
            }
            _objects.Clear();
        }

        [Test]
        public void Refresh_WhenUnassigned_ExplainsAssignmentWithoutClaimingRemoteAccess()
        {
            using (UnityCloudCodeLookupSetup setup = new UnityCloudCodeLookupSetup(Lookup(),
                () => Array.Empty<PlayerProgressCloudConfig>(), () => string.Empty))
            {
                Assert.That(setup.HasLocalErrors, Is.True);
                Assert.That(setup.Summary, Does.Contain("Assign"));
                Assert.That(setup.Owners, Is.Empty);
                Assert.That(UnityCloudCodeLookupSetup.RemoteStatus, Does.Contain("not verified"));
            }
        }

        [Test]
        public void Refresh_WhenSharedByClouds_CapturesEachEnvironmentAndIgnoresUnrelatedAssets()
        {
            UnityCloudCodeProgressLookupConfig lookup = Lookup();
            UnityPlayerProgressCloudConfig first = Cloud(lookup, "sandbox");
            UnityPlayerProgressCloudConfig second = Cloud(lookup, "production");
            UnityPlayerProgressCloudConfig unrelated = Cloud(Lookup(), "other");
            using (UnityCloudCodeLookupSetup setup = new UnityCloudCodeLookupSetup(lookup,
                () => new PlayerProgressCloudConfig[] { first, unrelated, second }, () => "project-id"))
            {
                Assert.That(setup.Owners, Is.EqualTo(new[] { first, second }));
                Assert.That(setup.OwnerDetails[0], Does.Contain("sandbox"));
                Assert.That(setup.OwnerDetails[1], Does.Contain("production"));
                Assert.That(setup.HasLocalErrors, Is.False);
                Assert.That(setup.ProjectId, Is.EqualTo("project-id"));
            }
        }

        [TestCase("")]
        [TestCase("../lookup")]
        public void Refresh_WhenScriptInvalid_ReportsError(string script)
        {
            UnityCloudCodeProgressLookupConfig lookup = Lookup();
            JsonUtility.FromJsonOverwrite("{\"moduleName\":\"" + script + "\"}", lookup);
            using (UnityCloudCodeLookupSetup setup = new UnityCloudCodeLookupSetup(lookup,
                () => Array.Empty<PlayerProgressCloudConfig>(), () => "project-id"))
            {
                Assert.That(setup.ScriptError, Is.Not.Empty);
                Assert.That(setup.HasLocalErrors, Is.True);
            }
        }

        [Test]
        public void Refresh_WhenCloudMissingAuthentication_ReportsRepair()
        {
            UnityCloudCodeProgressLookupConfig lookup = Lookup();
            UnityPlayerProgressCloudConfig cloud = Asset<UnityPlayerProgressCloudConfig>();
            Assign(cloud, "lookupProvider", lookup);
            using (UnityCloudCodeLookupSetup setup = new UnityCloudCodeLookupSetup(lookup,
                () => new PlayerProgressCloudConfig[] { cloud }, () => "project-id"))
            {
                Assert.That(setup.HasLocalErrors, Is.True);
                Assert.That(setup.OwnerDetails[0], Does.Contain("Assign an Authentication config"));
            }
        }

        [Test]
        public void Refresh_WhenProjectMissing_DoesNotReportValidLocalSetup()
        {
            UnityCloudCodeProgressLookupConfig lookup = Lookup();
            UnityPlayerProgressCloudConfig cloud = Cloud(lookup, "sandbox");
            using (UnityCloudCodeLookupSetup setup = new UnityCloudCodeLookupSetup(lookup,
                () => new PlayerProgressCloudConfig[] { cloud }, () => string.Empty))
            {
                Assert.That(setup.HasLocalErrors, Is.True);
            }
        }

        [Test]
        public void Refresh_WhenReadsRepeat_ReusesSnapshotAndCoalescesInvalidation()
        {
            UnityCloudCodeProgressLookupConfig lookup = Lookup();
            UnityPlayerProgressCloudConfig cloud = Cloud(lookup, "sandbox");
            int discoveries = 0;
            using (UnityCloudCodeLookupSetup setup = new UnityCloudCodeLookupSetup(lookup, () =>
                {
                    discoveries++;
                    return new PlayerProgressCloudConfig[] { cloud };
                }, () => "project-id"))
            {
                PlayerProgressCloudConfig[] snapshot = setup.Owners;
                Assert.That(setup.Owners, Is.SameAs(snapshot));
                Assert.That(discoveries, Is.EqualTo(1));
                setup.Invalidate();
                setup.Invalidate();
                Assert.That(discoveries, Is.EqualTo(1));
                setup.Refresh();
                Assert.That(discoveries, Is.EqualTo(2));
                Assert.That(setup.Owners, Is.Not.SameAs(snapshot));
                setup.Invalidate();
                setup.Dispose();
                setup.Dispose();
                setup.Refresh();
                Assert.That(discoveries, Is.EqualTo(2));
            }
        }

        [Test]
        public void Refresh_WhenOwnerReassigned_UpdatesSnapshot()
        {
            UnityCloudCodeProgressLookupConfig lookup = Lookup();
            UnityPlayerProgressCloudConfig cloud = Cloud(lookup, "sandbox");
            using (UnityCloudCodeLookupSetup setup = new UnityCloudCodeLookupSetup(lookup,
                () => new PlayerProgressCloudConfig[] { cloud }, () => "project-id"))
            {
                Assign(cloud, "lookupProvider", null);
                setup.Refresh();
                Assert.That(setup.Owners, Is.Empty);
                Assert.That(setup.HasLocalErrors, Is.True);
            }
        }

        [Test]
        public void ModuleName_WhenSerializedEditUndone_RestoresConfig()
        {
            UnityCloudCodeProgressLookupConfig lookup = Lookup();
            using (UnityCloudCodeLookupSetup setup = new UnityCloudCodeLookupSetup(lookup,
                () => Array.Empty<PlayerProgressCloudConfig>(), () => "project-id"))
            {
                Undo.IncrementCurrentGroup();
                using (SerializedObject serialized = new SerializedObject(lookup))
                {
                    serialized.FindProperty("moduleName").stringValue = "../invalid";
                    serialized.ApplyModifiedProperties();
                }
                Undo.FlushUndoRecordObjects();
                setup.Refresh();
                Assert.That(setup.ScriptError, Is.Not.Null);
                Undo.PerformUndo();
                setup.Refresh();
                Assert.That(lookup.ModuleName, Is.EqualTo("Lookup"));
                Assert.That(setup.ScriptError, Is.Null);
                Undo.ClearUndo(lookup);
            }
        }

        [UnityTest]
        public IEnumerator Inspector_WhenHostedAtNarrowAndWideWidths_RendersWithoutMutatingConfig()
        {
            UnityCloudCodeProgressLookupConfig lookup = Lookup();
            InspectorHost host = Asset<InspectorHost>();
            host.Inspector = UnityEditor.Editor.CreateEditor(lookup);
            Assert.That(host.Inspector, Is.TypeOf<UnityCloudCodeProgressLookupConfigEditor>());
            _objects.Add(host.Inspector);
            host.Show();
            foreach (int width in new[] { 240, 280, 320, 480, 680, 780 })
            {
                host.position = new Rect(30, 30, width, 700);
                host.Repaint();
                yield return null;
            }
            Assert.That(lookup.ModuleName, Is.EqualTo("Lookup"));
            host.Close();
        }

        private UnityCloudCodeProgressLookupConfig Lookup()
        {
            UnityCloudCodeProgressLookupConfig config = Asset<UnityCloudCodeProgressLookupConfig>();
            JsonUtility.FromJsonOverwrite("{\"moduleName\":\"Lookup\"}", config);
            return config;
        }

        private UnityPlayerProgressCloudConfig Cloud(UnityCloudCodeProgressLookupConfig lookup, string environment)
        {
            UnityPlayerProgressCloudConfig cloud = Asset<UnityPlayerProgressCloudConfig>();
            UnityPlayerAuthenticationConfig auth = Asset<UnityPlayerAuthenticationConfig>();
            JsonUtility.FromJsonOverwrite("{\"environmentName\":\"" + environment + "\"}", auth);
            Assign(cloud, "authentication", auth);
            Assign(cloud, "lookupProvider", lookup);
            return cloud;
        }

        private static void Assign(UnityEngine.Object owner, string field, UnityEngine.Object value)
        {
            using (SerializedObject serialized = new SerializedObject(owner))
            {
                serialized.FindProperty(field).objectReferenceValue = value;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private T Asset<T>() where T : ScriptableObject
        {
            T value = ScriptableObject.CreateInstance<T>();
            _objects.Add(value);
            return value;
        }

        private sealed class InspectorHost : EditorWindow
        {
            internal UnityEditor.Editor Inspector;
            private Vector2 _scroll;

            private void OnGUI()
            {
                _scroll = EditorGUILayout.BeginScrollView(_scroll);
                Inspector?.OnInspectorGUI();
                EditorGUILayout.EndScrollView();
            }
        }
    }
}
