using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Game.Settings;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Platforms.Unity.Diagnostics;
using UnityArchitect.Systems.Save;
using Game.Tests;

namespace Game.Debugging.Tests
{
    [TestFixture]
    public sealed class UnityRuntimeDebugHostTests
    {
        [TestCase(0f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void ConfirmationDuration_WhenInvalid_IsRejected(float duration)
        {
            DiagnosticsUiConfig config = Own(ScriptableObject.CreateInstance<DiagnosticsUiConfig>());
            typeof(DiagnosticsUiConfig).GetField("destructiveConfirmationSeconds",
                BindingFlags.Instance | BindingFlags.NonPublic).SetValue(config, duration);
            Assert.Throws<InvalidOperationException>(config.Validate);
        }

        [Test]
        public void ConfirmationDuration_PreservesDefaultAndAllowsCustomDuration()
        {
            DiagnosticsUiConfig config = Own(ScriptableObject.CreateInstance<DiagnosticsUiConfig>());
            Assert.That(config.DestructiveConfirmationSeconds, Is.EqualTo(3f));
            typeof(DiagnosticsUiConfig).GetField("destructiveConfirmationSeconds",
                BindingFlags.Instance | BindingFlags.NonPublic).SetValue(config, 7.5f);
            Assert.DoesNotThrow(config.Validate);
            UnityRuntimeDebugHost host = Own(new GameObject("ConfirmationDuration"))
                .AddComponent<UnityRuntimeDebugHost>();
            host.Configure(config, true);
            DebugButton button = new DebugButton("Delete", token => Task.CompletedTask);
            InvokeHost(host, "BeginDestructiveConfirmation", button);
            Assert.That(HostField<float>(host, "_pendingDestructiveUntil") - Time.unscaledTime,
                Is.EqualTo(7.5f).Within(0.05f));
            StringAssert.Contains("7.5", HostField<string>(host, "_status"));
            Assert.That(InvokeHost(host, "IsAwaitingConfirmation", button), Is.True);
            typeof(UnityRuntimeDebugHost).GetField("_pendingDestructiveUntil",
                BindingFlags.Instance | BindingFlags.NonPublic).SetValue(host, Time.unscaledTime - 1f);
            Assert.That(InvokeHost(host, "IsAwaitingConfirmation", button), Is.False);
        }

        private readonly List<UnityEngine.Object> _ownedObjects =
            new List<UnityEngine.Object>();

        [Test]
        public async Task DataPage_WhenOpenedAndSelected_LoadsDataAndEditsOwnedFields()
        {
            GameSettingsDefaults defaults = ScriptableObject.CreateInstance<GameSettingsDefaults>();
            _ownedObjects.Add(defaults);
            JsonUtility.FromJsonOverwrite("{\"languageCode\":\"en\"}", defaults);
            DiagnosticDataServices services = new DiagnosticDataServices(new GameSettings(defaults));
            SaveDataDebugPageProvider provider = new SaveDataDebugPageProvider(
                new DebugServiceAccessor(services, services), RegisterSettings(services));
            DebugPage page = provider.CreatePage();
            await page.OpenAsync(CancellationToken.None);
            Assert.That(services.ReadCount, Is.Zero);
            Assert.That(services.ListCount, Is.Zero);
            DebugChoice keys = (DebugChoice)FindControl(page, "Data key");
            Assert.That(keys.Options(), Is.Not.Empty);
            int settingsIndex = new List<string>(keys.Options()).IndexOf("settings");
            await keys.SelectAsync(settingsIndex, CancellationToken.None);
            DebugTextArea stored = (DebugTextArea)FindControl(page, "Stored snapshot (not live runtime)");
            await ((DebugToggle)FindControl(page, "Show stored snapshot")).SetValueAsync(true, CancellationToken.None);
            Assert.That(services.ReadCount, Is.EqualTo(1));
            StringAssert.Contains("stored-settings", stored.Read());
            DebugTextField draft = (DebugTextField)FindControl(page, "Draft value");
            SelectDataField(page, "MasterVolume");
            Assert.That(draft.VisibleWhen(), Is.True);
            draft.SetValue("0.25");
            DebugButton apply = (DebugButton)FindControl(page, "Apply");
            await apply.ExecuteAsync();
            Assert.That(services.Settings.MasterVolume, Is.EqualTo(0.25f));
            Assert.That(services.SaveCount, Is.Zero);
            await ((DebugButton)FindControl(page, "Apply & Save")).ExecuteAsync();
            Assert.That(services.SaveCount, Is.EqualTo(1));
            await ((DebugChoice)FindControl(page, "Source")).SelectAsync(1, CancellationToken.None);
            int otherIndex = new List<string>(keys.Options()).IndexOf("other");
            await keys.SelectAsync(otherIndex, CancellationToken.None);
            StringAssert.Contains("stored-other", stored.Read());
            Assert.That(draft.VisibleWhen(), Is.False);
            Assert.That(apply.VisibleWhen(), Is.False);
        }

        [Test]
        public async Task DataPage_WhenSettingsKeyNotLoaded_StillOpensStoredKeysReadOnly()
        {
            GameSettingsDefaults defaults = ScriptableObject.CreateInstance<GameSettingsDefaults>();
            _ownedObjects.Add(defaults);
            JsonUtility.FromJsonOverwrite("{\"languageCode\":\"en\"}", defaults);
            DiagnosticDataServices services = new DiagnosticDataServices(new GameSettings(defaults));
            services.SaveKey = null;
            SaveDataDebugPageProvider provider = new SaveDataDebugPageProvider(
                new DebugServiceAccessor(services, services), new DebugDataEditorRegistry());
            DebugPage page = provider.CreatePage();
            await page.OpenAsync(CancellationToken.None);
            Assert.That(((DebugChoice)FindControl(page, "Data key")).Options(), Is.Empty);
            await ((DebugChoice)FindControl(page, "Source")).SelectAsync(1, CancellationToken.None);
            Assert.That(((DebugChoice)FindControl(page, "Data key")).Options(), Is.Not.Empty);
            Assert.That(FindControl(page, "Apply").VisibleWhen(), Is.False);
        }

        [Test]
        public async Task DataPage_WhenStorageUnavailable_StillAppliesRuntimeDraft()
        {
            GameSettingsDefaults defaults = ScriptableObject.CreateInstance<GameSettingsDefaults>();
            _ownedObjects.Add(defaults);
            JsonUtility.FromJsonOverwrite("{\"languageCode\":\"en\"}", defaults);
            DiagnosticDataServices services = new DiagnosticDataServices(new GameSettings(defaults))
            {
                FailStorage = true
            };
            DebugPage page = new SaveDataDebugPageProvider(
                new DebugServiceAccessor(services, services), RegisterSettings(services)).CreatePage();
            await page.OpenAsync(CancellationToken.None);
            DebugTextField draft = (DebugTextField)FindControl(page, "Draft value");
            SelectDataField(page, "MasterVolume");
            Assert.That(draft.VisibleWhen(), Is.True);
            draft.SetValue("0.5");
            await ((DebugButton)FindControl(page, "Apply")).ExecuteAsync();
            Assert.That(services.Settings.MasterVolume, Is.EqualTo(0.5f));
            Assert.That(services.SaveCount, Is.Zero);
        }

        [Test]
        public void Snapshot_WhenContextReplaced_RejectsOldDraftEvenWhenValuesAndRevisionMatch()
        {
            object owner = new object();
            object context = new object();
            DebugDataDocument data = new DebugDataDocument(new EditableData());
            DebugDataSnapshot first = new DebugDataSnapshot(owner, 0, data, context, "Player A");
            DebugDataSnapshot next = new DebugDataSnapshot(owner, 0, data, new object(), "Player B");
            DebugDataSnapshot returned = new DebugDataSnapshot(owner, 0, data, new object(), "Player A");
            Assert.Throws<InvalidOperationException>(() => first.RequireCurrent(next));
            Assert.Throws<InvalidOperationException>(() => first.RequireCurrent(returned));
            DebugDataSnapshot draft = first.WithValue("Coins", "2").WithDocument(data.AddItem("Weapons"));
            Assert.That(draft.Context, Is.SameAs(context));
            Assert.That(draft.ContextLabel, Is.EqualTo("Player A"));
            first.RequireDraft(draft);
        }

        [Test]
        public async Task DataPage_WhenGenericListEdited_AppliesWithoutStorageOrPerFieldAdapter()
        {
            object identity = new object();
            int revision = 0;
            EditableData live = new EditableData { Coins = 100, Weapons = new List<string>() };
            DebugDataSnapshot Read() => new DebugDataSnapshot(identity, revision, new DebugDataDocument(live));
            RuntimeDebugDataEditor<EditableData> owner = new RuntimeDebugDataEditor<EditableData>(
                "player.progress", token => Task.FromResult(Read()),
                (baseline, candidate, persist, token) =>
                {
                    token.ThrowIfCancellationRequested();
                    baseline.RequireCurrent(Read());
                    Assert.That(persist, Is.False);
                    live = candidate;
                    revision++;
                    return Task.FromResult(DebugDataApplyResult.Applied(Read(), false));
                }, () => DebugDataCapabilities.Apply);
            DebugDataEditorRegistry registry = new DebugDataEditorRegistry();
            registry.Register(owner);
            DiagnosticDataServices services = new DiagnosticDataServices(null)
            {
                SaveKey = null,
                FailStorage = true
            };
            DebugPage page = new SaveDataDebugPageProvider(
                new DebugServiceAccessor(services, services), registry).CreatePage();
            await page.OpenAsync(CancellationToken.None);
            DebugChoice fields = (DebugChoice)FindControl(page, "Field");
            int FindField(string prefix) => new List<string>(fields.Options()).FindIndex(
                option => option.StartsWith(prefix + " · ", StringComparison.Ordinal));
            fields.Select(FindField("Weapons"));
            await ((DebugButton)FindControl(page, "Add item / create object")).ExecuteAsync();
            Assert.That(live.Weapons, Is.Empty);
            fields.Select(FindField("Weapons/0"));
            ((DebugTextField)FindControl(page, "Draft value")).SetValue("bow");
            Assert.That(FindControl(page, "Apply & Save").VisibleWhen(), Is.False);
            await ((DebugButton)FindControl(page, "Apply")).ExecuteAsync();
            Assert.That(live.Weapons, Is.EqualTo(new[] { "bow" }));
            Assert.That(live.Coins, Is.EqualTo(100));
            Assert.That(services.SaveCount, Is.Zero);
        }

        [Test]
        public async Task DataPage_WhenDraftDirtyOrSaveUnconfirmed_DoesNotNavigateOrReplayWrite()
        {
            object identity = new object();
            EditableData live = new EditableData();
            int writes = 0;
            int revision = 0;
            DebugDataSnapshot Read() => new DebugDataSnapshot(identity, revision, new DebugDataDocument(live));
            DebugDataEditorRegistry registry = new DebugDataEditorRegistry();
            registry.Register(new RuntimeDebugDataEditor<EditableData>(
                "first", token => Task.FromResult(Read()),
                (baseline, candidate, persist, token) =>
                {
                    baseline.RequireCurrent(Read());
                    live = candidate;
                    revision++;
                    writes++;
                    return Task.FromResult(new DebugDataApplyResult(Read(), true, true, null, "Save interrupted"));
                }, () => DebugDataCapabilities.Apply | DebugDataCapabilities.Save));
            registry.Register(new RuntimeDebugDataEditor<EditableData>(
                "second", token => Task.FromResult(Read()),
                (baseline, data, persist, token) => throw new InvalidOperationException("Read only"),
                () => DebugDataCapabilities.ReadOnly));
            DiagnosticDataServices services = new DiagnosticDataServices(null);
            DebugPage page = new SaveDataDebugPageProvider(
                new DebugServiceAccessor(services, services), registry).CreatePage();
            await page.OpenAsync(CancellationToken.None);
            SelectDataField(page, "Coins");
            ((DebugTextField)FindControl(page, "Draft value")).SetValue("45");
            DebugChoice keys = (DebugChoice)FindControl(page, "Data key");
            await keys.SelectAsync(1, CancellationToken.None);
            Assert.That(keys.Selected(), Is.Zero);
            Assert.That(live.Coins, Is.Zero);
            await ((DebugButton)FindControl(page, "Apply & Save")).ExecuteAsync();
            Assert.That(live.Coins, Is.EqualTo(45));
            Assert.That(writes, Is.EqualTo(1));
            Assert.That(FindControl(page, "Apply & Save").VisibleWhen(), Is.False);
            await AsyncAssert.ThrowsAsync<InvalidOperationException>(async () =>
                await ((DebugButton)FindControl(page, "Apply & Save")).ExecuteAsync());
            Assert.That(writes, Is.EqualTo(1));
            await ((DebugButton)FindControl(page, "Revert Draft / Reload runtime")).ExecuteAsync();
            await keys.SelectAsync(1, CancellationToken.None);
            Assert.That(keys.Selected(), Is.EqualTo(1));
            Assert.That(FindControl(page, "Apply").VisibleWhen(), Is.False);
        }

        [Test]
        public async Task Editor_WhenCapabilityRevoked_RejectsWriteBeforeCallingOwner()
        {
            object identity = new object();
            DebugDataSnapshot snapshot = new DebugDataSnapshot(identity, 0, new DebugDataDocument(new EditableData()));
            DebugDataCapabilities capability = DebugDataCapabilities.Apply;
            int writes = 0;
            RuntimeDebugDataEditor<EditableData> editor = new RuntimeDebugDataEditor<EditableData>(
                "runtime", token => Task.FromResult(snapshot),
                (baseline, data, persist, token) =>
                {
                    writes++;
                    return Task.FromResult(DebugDataApplyResult.Applied(snapshot, persist));
                }, () => capability);
            DebugDataSnapshot baseline = await editor.ReadAsync(CancellationToken.None);
            capability = DebugDataCapabilities.ReadOnly;
            await AsyncAssert.ThrowsAsync<InvalidOperationException>(async () =>
                await editor.WriteAsync(baseline, baseline.WithValue("Coins", "1"), false, CancellationToken.None));
            Assert.That(writes, Is.Zero);
        }

        [Test]
        public async Task DataPage_WhenDirtyOwnerLeaves_CanDiscardDraftAndReloadKeys()
        {
            object identity = new object();
            DebugDataSnapshot snapshot = new DebugDataSnapshot(identity, 0, new DebugDataDocument(new EditableData()));
            RuntimeDebugDataEditor<EditableData> owner = new RuntimeDebugDataEditor<EditableData>(
                "runtime", token => Task.FromResult(snapshot),
                (baseline, data, persist, token) => Task.FromResult(DebugDataApplyResult.Applied(snapshot, persist)),
                () => DebugDataCapabilities.Apply);
            DebugDataEditorRegistry registry = new DebugDataEditorRegistry();
            registry.Register(owner);
            DiagnosticDataServices services = new DiagnosticDataServices(null);
            DebugPage page = new SaveDataDebugPageProvider(
                new DebugServiceAccessor(services, services), registry).CreatePage();
            await page.OpenAsync(CancellationToken.None);
            SelectDataField(page, "Coins");
            ((DebugTextField)FindControl(page, "Draft value")).SetValue("5");
            await registry.UnregisterAsync(owner);
            DebugButton revert = (DebugButton)FindControl(page, "Revert Draft / Reload runtime");
            Assert.That(revert.VisibleWhen(), Is.True);
            await revert.ExecuteAsync();
            await page.OpenAsync(CancellationToken.None);
            Assert.That(((DebugChoice)FindControl(page, "Data key")).Options(), Is.Empty);
        }

        [Test]
        public void Document_WhenNestedDraftChanges_DoesNotMutateOwnerOrPriorSnapshot()
        {
            EditableData source = new EditableData
            {
                Coins = 100,
                Progress = new EditableProgress { Map = "forest" },
                Weapons = new List<string> { "sword" }
            };
            DebugDataDocument original = new DebugDataDocument(source);
            DebugDataDocument draft = original.SetValue("Progress/Map", "desert")
                .SetValue("Coins", "1000").AddItem("Weapons").SetValue("Weapons/1", "bow");
            EditableData changed = draft.ToValue<EditableData>();
            Assert.That(changed.Coins, Is.EqualTo(1000));
            Assert.That(changed.Progress.Map, Is.EqualTo("desert"));
            Assert.That(changed.Weapons, Is.EqualTo(new[] { "sword", "bow" }));
            Assert.That(source.Coins, Is.EqualTo(100));
            Assert.That(source.Progress.Map, Is.EqualTo("forest"));
            Assert.That(original.ToValue<EditableData>().Weapons.Count, Is.EqualTo(1));
            changed.Weapons.Clear();
            Assert.That(draft.ToValue<EditableData>().Weapons.Count, Is.EqualTo(2));
            Assert.That(draft.RemoveItem("Weapons/0").ToValue<EditableData>().Weapons,
                Is.EqualTo(new[] { "bow" }));
        }

        [Test]
        public void Document_WhenNullObjectAndArrayEdited_CreatesDetachedData()
        {
            DebugDataDocument original = new DebugDataDocument(new EditableData());
            DebugDataDocument changed = original.AddItem("Progress").SetValue("Progress/Map", "test")
                .AddItem("Scores").SetValue("Scores/0", "7").AddItem("Scores").RemoveItem("Scores/0");
            Assert.That(changed.ToValue<EditableData>().Scores, Is.EqualTo(new[] { 0 }));
            Assert.That(original.ToValue<EditableData>().Progress, Is.Null);
            Assert.Throws<OverflowException>(() => changed.SetValue("Coins", "999999999999999999999999"));
            Assert.Throws<ArgumentException>(() => changed.SetValue("Ratio", "NaN"));
        }

        [Test]
        public void Document_WhenCyclic_RejectsWithoutChangingData()
        {
            CyclicData source = new CyclicData();
            source.Next = source;
            Assert.Throws<ArgumentException>(() => new DebugDataDocument(source));
            Assert.That(source.Next, Is.SameAs(source));
        }

        [Serializable]
        private sealed class EditableData
        {
            public int Coins = 0;
            public float Ratio = 1f;
            public EditableProgress Progress = null;
            public List<string> Weapons = null;
            public int[] Scores = null;
        }

        [Serializable]
        private sealed class EditableProgress
        {
            public string Map = "";
        }

        [Serializable]
        private sealed class CyclicData
        {
            public CyclicData Next = null;
        }

        private static void SelectDataField(DebugPage page, string name)
        {
            DebugChoice fields = (DebugChoice)FindControl(page, "Field");
            fields.Select(new List<string>(fields.Options()).FindIndex(
                value => value.StartsWith(name + " · ", StringComparison.Ordinal)));
        }

        private static DebugDataEditorRegistry RegisterSettings(DiagnosticDataServices services)
        {
            DebugDataEditorRegistry registry = new DebugDataEditorRegistry();
            int revision = 0;
            DebugDataSnapshot Read() => new DebugDataSnapshot(
                services, revision, new DebugDataDocument(services.Settings.CreateData()));
            registry.Register(new RuntimeDebugDataEditor<GameSettingsData>(
                "settings", token => Task.FromResult(Read()),
                async (baseline, data, persist, token) =>
                {
                    baseline.RequireCurrent(Read());
                    services.Settings.Apply(data);
                    revision++;
                    if (persist)
                    {
                        await services.SaveNowAsync(token);
                    }
                    return DebugDataApplyResult.Applied(Read(), persist);
                }, () => DebugDataCapabilities.Apply | DebugDataCapabilities.Save));
            return registry;
        }

        private static DebugControl FindControl(DebugPage page, string label)
        {
            foreach (DebugControl control in page.Controls)
            {
                if (control.Label == label)
                {
                    return control;
                }
            }
            throw new InvalidOperationException("Missing control " + label);
        }

        [Test]
        public async Task Registry_WhenOwnerLeaves_DrainsWriteAndRejectsStaleEditor()
        {
            DebugDataEditorRegistry registry = new DebugDataEditorRegistry();
            HoldingDataEditor owner = new HoldingDataEditor();
            registry.Register(owner);
            IDebugDataEditor lease = registry.Find(owner.Key);
            DebugDataSnapshot baseline = await lease.ReadAsync(CancellationToken.None);
            Task<DebugDataApplyResult> write = lease.WriteAsync(
                baseline, baseline.WithValue("Value", "1"), false, CancellationToken.None);
            Task stopped = registry.UnregisterAsync(owner);
            Assert.That(stopped.IsCompleted, Is.False);
            owner.Complete();
            await write;
            await stopped;
            Assert.That(registry.Find(owner.Key), Is.Null);
            await AsyncAssert.ThrowsAsync<InvalidOperationException>(async () =>
                await lease.ReadAsync(CancellationToken.None));
            registry.Register(new HoldingDataEditor());
            Assert.That(registry.Find(owner.Key), Is.Not.SameAs(lease));
        }

        [Test]
        public void FpsRect_WhenCornerChanges_RemainsInsideSafeAreaWithFixedSize()
        {
            Rect safe = new Rect(20f, 40f, 1000f, 1800f);
            Rect top = UnityRuntimeDebugHost.GetFpsRect(
                safe, RuntimeDebugCorner.TopLeft, new Vector2(120f, 28f), new Vector2(16f, 16f));
            Rect bottom = UnityRuntimeDebugHost.GetFpsRect(
                safe, RuntimeDebugCorner.BottomRight, new Vector2(120f, 28f), new Vector2(16f, 16f));
            Assert.That(top.size, Is.EqualTo(bottom.size));
            Assert.That(top.x, Is.EqualTo(36f));
            Assert.That(top.y, Is.EqualTo(56f));
            Assert.That(bottom.xMax, Is.EqualTo(safe.xMax - 16f));
            Assert.That(bottom.yMax, Is.EqualTo(safe.yMax - 16f));
            Assert.That(bottom.width, Is.EqualTo(120f));
            Assert.That(bottom.height, Is.EqualTo(28f));
            Rect topRight = UnityRuntimeDebugHost.GetFpsRect(
                safe, RuntimeDebugCorner.TopRight, new Vector2(96f, 24f), new Vector2(16f, 16f));
            Assert.That(topRight.xMax, Is.EqualTo(bottom.xMax));
            Assert.That(topRight.y, Is.EqualTo(top.y));
            Assert.That(topRight.width, Is.EqualTo(96f));
        }

        private sealed class HoldingDataEditor : IDebugDataEditor
        {
            private readonly TaskCompletionSource<bool> _write = new TaskCompletionSource<bool>();
            public string Key => "test.data";
            public DebugDataCapabilities Capabilities => DebugDataCapabilities.Apply;

            public void Complete() => _write.TrySetResult(true);

            public Task<DebugDataSnapshot> ReadAsync(CancellationToken cancellationToken)
            {
                return Task.FromResult(new DebugDataSnapshot(this, 0,
                    new DebugDataField("Value", "0", DebugDataValueKind.Integer)));
            }

            public async Task<DebugDataApplyResult> WriteAsync(
                DebugDataSnapshot baseline, DebugDataSnapshot draft, bool persist, CancellationToken cancellationToken)
            {
                await _write.Task;
                return DebugDataApplyResult.Applied(new DebugDataSnapshot(this, 1,
                    new DebugDataField("Value", draft.GetValue("Value"), DebugDataValueKind.Integer)), persist);
            }
        }

        [Test]
        public void Logs_WhenOpenedFromBadge_SelectErrorsAndKeepSessionCount()
        {
            GameObject owner = new GameObject("TypedLogsTest");
            _ownedObjects.Add(owner);
            UnityRuntimeLogBuffer buffer = owner.AddComponent<UnityRuntimeLogBuffer>();
            MethodInfo receive = typeof(UnityRuntimeLogBuffer).GetMethod("Receive",
                BindingFlags.Instance | BindingFlags.NonPublic);
            foreach (LogType type in new[] { LogType.Log, LogType.Warning, LogType.Error, LogType.Exception, LogType.Assert })
            {
                receive.Invoke(buffer, new object[] { "diagnostic " + type, "stack line", type });
            }
            Assert.That(buffer.ErrorCount, Is.EqualTo(3));
            LogsDebugPageProvider provider = new LogsDebugPageProvider(buffer);
            provider.ShowErrors();
            DebugPage page = provider.CreatePage();
            DebugChoice entries = (DebugChoice)FindControl(page, "Entries");
            Assert.That(entries.Options().Count, Is.EqualTo(3));
            Assert.That(entries.Severity(0), Is.EqualTo(DebugSeverity.Error));
            StringAssert.Contains("Assert", ((DebugTextArea)FindControl(page, "Message")).Read());
            Assert.That(buffer.ErrorCount, Is.EqualTo(3));
            buffer.Clear();
            Assert.That(buffer.ErrorCount, Is.Zero);
        }

        [Test]
        public void ActionRow_WhenCallerMutatesArray_KeepsValidatedButtons()
        {
            DebugButton button = new DebugButton("Run", token => System.Threading.Tasks.Task.CompletedTask);
            DebugButton[] source = { button };
            DebugActionRow row = new DebugActionRow("Actions", source);
            source[0] = null;
            Assert.That(row.Buttons[0], Is.SameAs(button));
            Assert.Throws<ArgumentException>(() => new DebugActionRow("Empty"));
            Assert.Throws<ArgumentException>(() => new DebugActionRow("Null", new DebugButton[] { null }));
        }

        [Test]
        public void SavePreview_WhenEnvelopeValid_ShowsDecodedPayloadAndChecksum()
        {
            byte[] payload = System.Text.Encoding.UTF8.GetBytes("{\"score\":42}");
            string checksum;
            using (System.Security.Cryptography.SHA256 hash = System.Security.Cryptography.SHA256.Create())
            {
                checksum = Convert.ToBase64String(hash.ComputeHash(payload));
            }
            string envelope = "{\"FormatVersion\":2,\"SchemaVersion\":1,\"Payload\":\"" +
                Convert.ToBase64String(payload) + "\",\"PayloadChecksum\":\"" + checksum + "\"}";
            MethodInfo decode = typeof(SaveDataDebugPageProvider).GetMethod("Decode",
                BindingFlags.Static | BindingFlags.NonPublic);
            string preview = (string)decode.Invoke(null,
                new object[] { System.Text.Encoding.UTF8.GetBytes(envelope) });
            StringAssert.Contains("checksum OK", preview);
            StringAssert.Contains("\"score\":42", preview);
            string corrupt = envelope.Replace(checksum, "invalid");
            string corruptPreview = (string)decode.Invoke(null,
                new object[] { System.Text.Encoding.UTF8.GetBytes(corrupt) });
            StringAssert.Contains("checksum INVALID", corruptPreview);
        }

        [Test]
        public void LogBuffer_WhenCapacityExceeded_BoundsSnapshotAndRedactsCredentials()
        {
            GameObject owner = new GameObject("LogBufferTest");
            _ownedObjects.Add(owner);
            UnityRuntimeLogBuffer buffer = owner.AddComponent<UnityRuntimeLogBuffer>();
            MethodInfo receive = typeof(UnityRuntimeLogBuffer).GetMethod("Receive",
                BindingFlags.Instance | BindingFlags.NonPublic);
            for (int index = 0; index < 210; index++)
            {
                receive.Invoke(buffer, new object[] { "message-" + index, string.Empty, LogType.Log });
            }
            string[] snapshot = buffer.Read();
            Assert.That(snapshot.Length, Is.EqualTo(200));
            StringAssert.Contains("message-10", snapshot[0]);
            StringAssert.Contains("message-209", snapshot[199]);
            receive.Invoke(buffer, new object[] { "api_key=test-secret-value", "trace", LogType.Error });
            string entry = buffer.Read()[199];
            StringAssert.DoesNotContain("test-secret-value", entry);
            StringAssert.Contains("redacted", entry);
            buffer.Clear();
            Assert.That(buffer.Read(), Is.Empty);
            Assert.That(snapshot.Length, Is.EqualTo(200));
        }

        [TearDown]
        public void TearDown()
        {
            for (int index = _ownedObjects.Count - 1; index >= 0; index--)
            {
                UnityEngine.Object ownedObject = _ownedObjects[index];

                if (ownedObject != null)
                {
                    try
                    {
                        if (ownedObject is GameObject gameObject &&
                            gameObject.TryGetComponent(out UnityRuntimeDebugHost host))
                        {
                            // Edit Mode does not supply this runtime host's lifecycle callbacks.
                            InvokeOnDestroy(host);
                        }
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(ownedObject);
                    }
                }
            }

            _ownedObjects.Clear();
        }

        [Test]
        public void Registry_OrdersProvidersWithoutCreatingPages()
        {
            TestProvider providerC = new TestProvider("c", "Alpha", 20);
            TestProvider providerB = new TestProvider("b", "Beta", 10);
            TestProvider providerA = new TestProvider("a", "Alpha", 10);

            RuntimeDebugPageRegistry registry =
                new RuntimeDebugPageRegistry(
                    new IDebugPageProvider[]
                    {
                        providerC,
                        providerB,
                        providerA,
                    });

            Assert.That(registry.Count, Is.EqualTo(3));
            Assert.That(registry.GetId(0), Is.EqualTo("a"));
            Assert.That(registry.GetId(1), Is.EqualTo("b"));
            Assert.That(registry.GetId(2), Is.EqualTo("c"));
            Assert.That(providerA.CreateCount, Is.Zero);
            Assert.That(providerB.CreateCount, Is.Zero);
            Assert.That(providerC.CreateCount, Is.Zero);
        }

        [Test]
        public void Registry_GroupsProvidersWithoutBreakingLegacyProviders()
        {
            GroupedTestProvider logs = new GroupedTestProvider(
                "logs",
                "Logs",
                0,
                DebugPageGroup.Logs);
            TestProvider module = new TestProvider(
                "module",
                "Module",
                0);
            GroupedTestProvider overview = new GroupedTestProvider(
                "overview",
                "Overview",
                0,
                DebugPageGroup.Overview);
            GroupedTestProvider data = new GroupedTestProvider(
                "data",
                "Data",
                0,
                DebugPageGroup.Data);

            RuntimeDebugPageRegistry registry =
                new RuntimeDebugPageRegistry(
                    new IDebugPageProvider[]
                    {
                        logs,
                        module,
                        overview,
                        data,
                    });

            Assert.That(registry.GroupCount, Is.EqualTo(4));
            Assert.That(
                registry.GetGroupAt(0),
                Is.EqualTo(DebugPageGroup.Overview));
            Assert.That(
                registry.GetGroup(0),
                Is.EqualTo(DebugPageGroup.Overview));
            Assert.That(
                registry.GetGroup(1),
                Is.EqualTo(DebugPageGroup.Modules));
            Assert.That(
                registry.GetGroup(2),
                Is.EqualTo(DebugPageGroup.Data));
            Assert.That(
                registry.GetGroup(3),
                Is.EqualTo(DebugPageGroup.Logs));
            Assert.That(
                registry.GetPageCount(DebugPageGroup.Modules),
                Is.EqualTo(1));
            Assert.That(
                registry.GetPageIndex(DebugPageGroup.Data, 0),
                Is.EqualTo(2));
            Assert.That(overview.CreateCount, Is.Zero);
            Assert.That(module.CreateCount, Is.Zero);
            Assert.That(data.CreateCount, Is.Zero);
            Assert.That(logs.CreateCount, Is.Zero);
        }

        [Test]
        public void Registry_WhenProviderGroupIsInvalid_RejectsBeforePageCreation()
        {
            GroupedTestProvider provider = new GroupedTestProvider(
                "invalid",
                "Invalid",
                0,
                (DebugPageGroup)999);

            Assert.That(
                () => new RuntimeDebugPageRegistry(
                    new IDebugPageProvider[] { provider }),
                Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(provider.CreateCount, Is.Zero);
        }

        [Test]
        public void Registry_RejectsInvalidProvidersBeforeCreatingAnyPage()
        {
            TestProvider first = new TestProvider("same", "First", 0);
            TestProvider duplicate = new TestProvider("SAME", "Second", 1);

            Assert.That(
                () => new RuntimeDebugPageRegistry(
                    new IDebugPageProvider[] { first, duplicate }),
                Throws.ArgumentException.With.Message.Contains(
                    "Duplicate debug provider id"));
            Assert.That(first.CreateCount, Is.Zero);
            Assert.That(duplicate.CreateCount, Is.Zero);

            Assert.That(
                () => new RuntimeDebugPageRegistry(
                    new IDebugPageProvider[] { null }),
                Throws.ArgumentException);
            Assert.That(
                () => new RuntimeDebugPageRegistry(
                    new IDebugPageProvider[]
                    {
                        new TestProvider(" ", "Missing Id", 0),
                    }),
                Throws.ArgumentException);
            Assert.That(
                () => new RuntimeDebugPageRegistry(
                    new IDebugPageProvider[]
                    {
                        new TestProvider("id", " ", 0),
                    }),
                Throws.ArgumentException);
        }

        [Test]
        public void Registry_CreatesSelectedPageOnceAndCachesIt()
        {
            TestProvider selected = new TestProvider("selected", "Selected", 0);
            TestProvider idle = new TestProvider("idle", "Idle", 1);
            RuntimeDebugPageRegistry registry =
                new RuntimeDebugPageRegistry(
                    new IDebugPageProvider[] { idle, selected });

            DebugPage firstPage = registry.GetOrCreatePage(0);
            DebugPage secondPage = registry.GetOrCreatePage(0);

            Assert.That(secondPage, Is.SameAs(firstPage));
            Assert.That(selected.CreateCount, Is.EqualTo(1));
            Assert.That(idle.CreateCount, Is.Zero);
        }

        [TestCase(FailureMode.Throw)]
        [TestCase(FailureMode.ReturnNull)]
        [TestCase(FailureMode.ReturnMismatchedId)]
        public void Registry_ContainsAndCachesProviderFailure(
            FailureMode failureMode)
        {
            TestProvider provider = new TestProvider(
                "failing",
                "Failing",
                0,
                failureMode);
            List<Exception> reportedExceptions = new List<Exception>();
            RuntimeDebugPageRegistry registry =
                new RuntimeDebugPageRegistry(
                    new IDebugPageProvider[] { provider },
                    reportedExceptions.Add);

            DebugPage firstPage = registry.GetOrCreatePage(0);
            DebugPage secondPage = registry.GetOrCreatePage(0);

            Assert.That(secondPage, Is.SameAs(firstPage));
            Assert.That(firstPage.Id, Is.EqualTo("failing"));
            Assert.That(firstPage.DisplayName, Is.EqualTo("Failing"));
            Assert.That(firstPage.Controls[0], Is.TypeOf<DebugHeader>());
            Assert.That(provider.CreateCount, Is.EqualTo(1));
            Assert.That(reportedExceptions, Has.Count.EqualTo(1));
        }

        [Test]
        public void Host_RepeatedInitializationIsLazyAndDestructionCancelsLifetime()
        {
            DiagnosticsUiConfig config = Own(
                ScriptableObject.CreateInstance<DiagnosticsUiConfig>());
            GameObject gameObject = Own(new GameObject("RuntimeDebugHostTests"));
            UnityRuntimeDebugHost host =
                gameObject.AddComponent<UnityRuntimeDebugHost>();
            TestProvider provider = new TestProvider("test", "Test", 0);
            TestServiceProvider services = new TestServiceProvider(provider);

            host.Configure(config, true);
            host.Initialize(services);
            host.Initialize(services);

            Assert.That(provider.CreateCount, Is.Zero);

            CancellationTokenSource lifetime = GetShutdownSource(host);
            CancellationToken lifetimeToken = lifetime.Token;

            InvokeOnDestroy(host);
            Assert.That(
                () => InvokeOnDestroy(host),
                Throws.Nothing);

            Assert.That(lifetimeToken.IsCancellationRequested, Is.True);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Host_WhenConfigured_RespectsExplicitPermissionWithoutEagerPages(bool expected)
        {
            DiagnosticsUiConfig config = Own(ScriptableObject.CreateInstance<DiagnosticsUiConfig>());
            UnityRuntimeDebugHost host = Own(new GameObject("DebugEnableFlags"))
                .AddComponent<UnityRuntimeDebugHost>();
            TestProvider provider = new TestProvider("test", "Test", 0);
            TestServiceProvider services = new TestServiceProvider(provider);
            host.Configure(config, expected);
            host.Initialize(services);
            host.Initialize(services);
            Assert.That(host.enabled, Is.EqualTo(expected));
            Assert.That(GetShutdownSource(host) != null, Is.EqualTo(expected));
            Assert.That(services.ResolveCount, Is.EqualTo(expected ? 1 : 0));
            Assert.That(provider.CreateCount, Is.Zero);
            if (!expected)
            {
                host.enabled = true;
                int calls = 0;
                InvokeRun(host, "Disabled", token => { calls++; return Task.CompletedTask; });
                Assert.That(calls, Is.Zero);
            }
        }

        [UnityTest]
        public IEnumerator Host_WhenActionPending_SuppressesDuplicateThenAcceptsNextAction()
        {
            UnityRuntimeDebugHost host = CreateActionHost();
            TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>();
            int calls = 0;
            try
            {
                InvokeRun(host, "First", token => { calls++; return completion.Task; });
                Assert.That(HostField<bool>(host, "_busy"), Is.True);
                InvokeRun(host, "Duplicate", token => { calls++; return Task.CompletedTask; });
                Assert.That(calls, Is.EqualTo(1));
                completion.TrySetResult(true);
                yield return WaitForIdle(host);
                Assert.That(HostField<string>(host, "_status"), Is.EqualTo("First: completed"));
                InvokeRun(host, "Next", token => { calls++; return Task.CompletedTask; });
                yield return WaitForIdle(host);
                Assert.That(calls, Is.EqualTo(2));
            }
            finally
            {
                completion.TrySetResult(true);
            }
        }

        [UnityTest]
        public IEnumerator Host_WhenShutdownInvoked_CancelsCooperativeAction()
        {
            UnityRuntimeDebugHost host = CreateActionHost();
            TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>();
            CancellationToken observed = default;
            CancellationTokenRegistration registration = default;
            try
            {
                InvokeRun(host, "Cancelable", token =>
                {
                    observed = token;
                    registration = token.Register(() => completion.TrySetCanceled());
                    return completion.Task;
                });
                InvokeOnDestroy(host);
                Assert.That(observed.IsCancellationRequested, Is.True);
                yield return WaitForIdle(host);
                Assert.That(HostField<bool>(host, "_operationFailed"), Is.False);
                Assert.That(HostField<string>(host, "_status"), Is.EqualTo("Cancelable: canceled"));
            }
            finally
            {
                completion.TrySetCanceled();
                registration.Dispose();
            }
        }

        [UnityTest]
        public IEnumerator ShutdownAsync_WhenActionIsPending_DrainsBeforeCompletingWithHostAlive()
        {
            UnityRuntimeDebugHost host = CreateActionHost();
            UnityRuntimeLogBuffer logs = host.gameObject.AddComponent<UnityRuntimeLogBuffer>();
            host.ConfigureLogShortcut(logs, "logs", () => { });
            TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>();
            CancellationToken observed = default;
            try
            {
                InvokeRun(host, "Pending", token => { observed = token; return completion.Task; });
                Task shutdown = host.ShutdownAsync(new CancellationToken(true));
                Assert.That(shutdown.IsCompleted, Is.False);
                Assert.That(observed.IsCancellationRequested, Is.True);
                Assert.That(host.enabled, Is.False);
                int calls = 0;
                InvokeRun(host, "Rejected", token => { calls++; return Task.CompletedTask; });
                Assert.That(calls, Is.Zero);
                long errors = logs.ErrorCount;
                typeof(UnityRuntimeLogBuffer).GetMethod("Receive",
                    BindingFlags.Instance | BindingFlags.NonPublic).Invoke(logs,
                    new object[] { "late log", "", LogType.Error });
                Assert.That(logs.ErrorCount, Is.EqualTo(errors));
                completion.TrySetResult(true);
                yield return WaitForIdle(host);
                Assert.That(shutdown.IsCompleted, Is.True);
                Assert.That(shutdown.IsFaulted, Is.False);
                Assert.That(host != null, Is.True);
                Assert.That(host.ShutdownAsync(CancellationToken.None).IsCompleted, Is.True);
                Assert.Throws<InvalidOperationException>(() => host.Initialize(new TestServiceProvider()));
            }
            finally
            {
                completion.TrySetResult(true);
            }
        }

        [Test]
        public void Status_WhenExceptionMessageIsLong_BoundsSummaryAndPointsToLogs()
        {
            UnityRuntimeDebugHost host = CreateActionHost();
            typeof(UnityRuntimeDebugHost).GetField("_status",
                BindingFlags.Instance | BindingFlags.NonPublic).SetValue(host, new string('x', 4096));
            typeof(UnityRuntimeDebugHost).GetField("_operationFailed",
                BindingFlags.Instance | BindingFlags.NonPublic).SetValue(host, true);
            string summary = (string)InvokeHost(host, "GetStatusSummary");
            Assert.That(summary.Length, Is.LessThan(200));
            StringAssert.Contains("See Logs", summary);
        }

        [UnityTest]
        public IEnumerator Host_WhenShutdownInvoked_ContainsLateSuccess()
        {
            yield return VerifyLateCompletion(false);
        }

        [UnityTest]
        public IEnumerator Host_WhenShutdownInvoked_ContainsLateFailure()
        {
            yield return VerifyLateCompletion(true);
        }

        [UnityTest]
        public IEnumerator Host_WhenActionFails_ReleasesBusyAndAllowsRecovery()
        {
            UnityRuntimeDebugHost host = CreateActionHost();
            TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>();
            try
            {
                InvokeRun(host, "Failing", token => completion.Task);
                LogAssert.Expect(LogType.Exception, new Regex("InvalidOperationException: expected action failure"));
                completion.TrySetException(new InvalidOperationException("expected action failure"));
                yield return WaitForIdle(host);
                Assert.That(HostField<bool>(host, "_operationFailed"), Is.True);
                StringAssert.Contains("expected action failure", HostField<string>(host, "_status"));
                int recovered = 0;
                InvokeRun(host, "Recovery", token => { recovered++; return Task.CompletedTask; });
                yield return WaitForIdle(host);
                Assert.That(recovered, Is.EqualTo(1));
                Assert.That(HostField<bool>(host, "_operationFailed"), Is.False);
            }
            finally
            {
                completion.TrySetResult(true);
            }
        }

        private IEnumerator VerifyLateCompletion(bool fail)
        {
            UnityRuntimeDebugHost host = CreateActionHost();
            TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>();
            CancellationToken observed = default;
            try
            {
                InvokeRun(host, "Late", token => { observed = token; return completion.Task; });
                InvokeOnDestroy(host);
                Assert.That(observed.IsCancellationRequested, Is.True);
                if (fail)
                {
                    LogAssert.Expect(LogType.Exception, new Regex("InvalidOperationException: expected late failure"));
                    completion.TrySetException(new InvalidOperationException("expected late failure"));
                }
                else
                {
                    completion.TrySetResult(true);
                }
                yield return WaitForIdle(host);
                Assert.That(HostField<bool>(host, "_operationFailed"), Is.EqualTo(fail));
                int calls = 0;
                InvokeRun(host, "After shutdown", token => { calls++; return Task.CompletedTask; });
                Assert.That(calls, Is.Zero);
            }
            finally
            {
                completion.TrySetResult(true);
            }
        }

        [UnityTest]
        public IEnumerator Slider_WhenActionPendingOrHostShutdown_DoesNotMutateValue()
        {
            UnityRuntimeDebugHost host = CreateActionHost();
            TaskCompletionSource<bool> completion = new TaskCompletionSource<bool>();
            float value = 0f;
            int changes = 0;
            DebugSlider slider = new DebugSlider("Test value", 0f, 1f,
                () => value, next => { value = next; changes++; });
            try
            {
                InvokeRun(host, "Pending", token => completion.Task);
                InvokeHost(host, "ApplySliderValue", slider, value, 0.5f);
                Assert.That(value, Is.Zero);
                Assert.That(changes, Is.Zero);

                completion.TrySetResult(true);
                yield return WaitForIdle(host);
                InvokeHost(host, "ApplySliderValue", slider, value, 0.5f);
                Assert.That(value, Is.EqualTo(0.5f));
                Assert.That(changes, Is.EqualTo(1));
                InvokeHost(host, "ApplySliderValue", slider, value, value);
                Assert.That(changes, Is.EqualTo(1));

                InvokeOnDestroy(host);
                InvokeHost(host, "ApplySliderValue", slider, value, 1f);
                Assert.That(value, Is.EqualTo(0.5f));
                Assert.That(changes, Is.EqualTo(1));
            }
            finally
            {
                completion.TrySetResult(true);
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void ControlRead_WhenProviderFails_ReportsOnceAndAllowsRecovery(int kind)
        {
            UnityRuntimeDebugHost host = CreateActionHost();
            bool shouldFail = true;
            Func<string> read = () => shouldFail
                ? throw new InvalidOperationException("expected control read failure")
                : "Recovered";
            DebugControl control = CreateReadControl(kind, read);
            string method = ReadMethod(kind);
            LogAssert.Expect(LogType.Exception, new Regex("expected control read failure"));
            object failed = InvokeHost(host, method, control);
            Assert.That(HostField<bool>(host, "_operationFailed"), Is.True);
            StringAssert.Contains("Test control", HostField<string>(host, "_status"));
            if (kind == 2)
            {
                Assert.That(failed, Is.False);
            }
            else
            {
                StringAssert.Contains("ERROR", (string)failed);
            }

            for (int index = 0; index < 3; index++)
            {
                ClearReadCaches(host);
                InvokeHost(host, method, control);
            }
            LogAssert.NoUnexpectedReceived();
            shouldFail = false;
            ClearReadCaches(host);
            Assert.That(InvokeHost(host, method, control),
                Is.EqualTo(kind == 2 ? (object)true : "Recovered"));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void ControlRead_WhenUnityExitsGui_DoesNotConvertControlFlowToFailure(int kind)
        {
            UnityRuntimeDebugHost host = CreateActionHost();
            DebugControl control = CreateReadControl(kind, () => throw new ExitGUIException());
            TargetInvocationException exception = Assert.Throws<TargetInvocationException>(
                () => InvokeHost(host, ReadMethod(kind), control));
            Assert.That(exception.InnerException, Is.TypeOf<ExitGUIException>());
            Assert.That(HostField<bool>(host, "_operationFailed"), Is.False);
            LogAssert.NoUnexpectedReceived();
        }

        private static DebugControl CreateReadControl(int kind, Func<string> read)
        {
            if (kind == 0)
            {
                return new DebugValue("Test control", read);
            }
            if (kind == 1)
            {
                return new DebugTextArea("Test control", read);
            }
            return new DebugPageBuilder("test", "Test")
                .Header("Test control").When(() => read() == "Recovered")
                .Build().Controls[0];
        }

        private static string ReadMethod(int kind)
        {
            return kind == 0 ? "GetCachedValue" : kind == 1 ? "GetCachedText" : "ControlMatches";
        }

        private static void ClearReadCaches(UnityRuntimeDebugHost host)
        {
            HostField<Dictionary<DebugValue, string>>(host, "_valueCache").Clear();
            HostField<Dictionary<DebugTextArea, string>>(host, "_textCache").Clear();
        }

        private static object InvokeHost(UnityRuntimeDebugHost host, string name, params object[] arguments)
        {
            MethodInfo method = typeof(UnityRuntimeDebugHost).GetMethod(name,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            return method.Invoke(host, arguments);
        }

        private UnityRuntimeDebugHost CreateActionHost()
        {
            DiagnosticsUiConfig config = Own(ScriptableObject.CreateInstance<DiagnosticsUiConfig>());
            UnityRuntimeDebugHost host = Own(new GameObject("DebugActionLifecycle"))
                .AddComponent<UnityRuntimeDebugHost>();
            host.Configure(config, true);
            host.Initialize(new TestServiceProvider());
            return host;
        }

        private static IEnumerator WaitForIdle(UnityRuntimeDebugHost host)
        {
            DateTime deadline = DateTime.UtcNow.AddSeconds(5);
            while (HostField<bool>(host, "_busy") && DateTime.UtcNow < deadline)
            {
                yield return null;
            }
            Assert.That(HostField<bool>(host, "_busy"), Is.False, "The action did not settle within five seconds.");
        }

        private static T HostField<T>(UnityRuntimeDebugHost host, string name)
        {
            FieldInfo field = typeof(UnityRuntimeDebugHost).GetField(name,
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null);
            return (T)field.GetValue(host);
        }

        private static void InvokeRun(
            UnityRuntimeDebugHost host, string label, Func<CancellationToken, Task> action)
        {
            MethodInfo method = typeof(UnityRuntimeDebugHost).GetMethod("RunAsync",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(host, new object[] { label, action });
        }

        [Test]
        public void Navigation_WhenSelectingAndMoving_WrapsWithoutOpeningPages()
        {
            RuntimeDebugNavigationState navigation =
                new RuntimeDebugNavigationState();

            Assert.That(navigation.TogglePicker(3), Is.True);
            Assert.That(navigation.SelectPage(2, 3), Is.True);
            Assert.That(navigation.SelectedPage, Is.EqualTo(2));
            Assert.That(navigation.IsPickerOpen, Is.False);

            Assert.That(navigation.MoveSelection(1, 3), Is.True);
            Assert.That(navigation.SelectedPage, Is.Zero);
            Assert.That(navigation.MoveSelection(-1, 3), Is.True);
            Assert.That(navigation.SelectedPage, Is.EqualTo(2));
        }

        [Test]
        public void Navigation_WhenDismissing_ClosesPickerBeforeHubOwner()
        {
            RuntimeDebugNavigationState navigation =
                new RuntimeDebugNavigationState();

            Assert.That(navigation.DismissPicker(), Is.False);
            Assert.That(navigation.TogglePicker(2), Is.True);
            Assert.That(navigation.DismissPicker(), Is.True);
            Assert.That(navigation.IsPickerOpen, Is.False);
            Assert.That(navigation.DismissPicker(), Is.False);
        }

        [Test]
        public void Navigation_WhenMovingWithinGroup_WrapsInsidePageRange()
        {
            RuntimeDebugNavigationState navigation =
                new RuntimeDebugNavigationState();

            navigation.SelectPage(3, 5);

            Assert.That(
                navigation.MoveSelection(1, 2, 2, 5),
                Is.True);
            Assert.That(navigation.SelectedPage, Is.EqualTo(2));
            Assert.That(
                navigation.MoveSelection(-1, 2, 2, 5),
                Is.True);
            Assert.That(navigation.SelectedPage, Is.EqualTo(3));

            navigation.SelectPage(0, 5);

            Assert.That(
                navigation.MoveSelection(1, 2, 2, 5),
                Is.True);
            Assert.That(navigation.SelectedPage, Is.EqualTo(2));
        }

        [Test]
        public void HostLayout_WhenCompact_PreservesContentSpaceAndTouchTargets()
        {
            float compactHeight =
                UnityRuntimeDebugHost.GetToolsHeight(639f);
            float wideHeight =
                UnityRuntimeDebugHost.GetToolsHeight(640f);

            Assert.That(
                UnityRuntimeDebugHost.MinimumTouchTarget,
                Is.GreaterThanOrEqualTo(56f));
            Assert.That(compactHeight, Is.EqualTo(wideHeight));
            Assert.That(
                UnityRuntimeDebugHost.GetGroupColumnCount(248f),
                Is.EqualTo(4));
            Assert.That(
                UnityRuntimeDebugHost.GetGroupColumnCount(247f),
                Is.EqualTo(2));
            Assert.That(
                UnityRuntimeDebugHost.GetNavigationHeight(247f),
                Is.GreaterThan(
                    UnityRuntimeDebugHost.GetNavigationHeight(248f)));
            Assert.That(
                UnityRuntimeDebugHost.GetPageListContentHeight(12),
                Is.GreaterThan(
                    UnityRuntimeDebugHost.GetPageListContentHeight(3)));
            Assert.That(
                UnityRuntimeDebugHost.GetPageListContentHeight(0),
                Is.Zero);
        }

        private T Own<T>(T ownedObject)
            where T : UnityEngine.Object
        {
            _ownedObjects.Add(ownedObject);
            return ownedObject;
        }

        private static CancellationTokenSource GetShutdownSource(
            UnityRuntimeDebugHost host)
        {
            FieldInfo field = typeof(UnityRuntimeDebugHost).GetField(
                "_shutdownSource",
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(field, Is.Not.Null);
            return (CancellationTokenSource)field.GetValue(host);
        }

        private static void InvokeOnDestroy(
            UnityRuntimeDebugHost host)
        {
            MethodInfo method = typeof(UnityRuntimeDebugHost).GetMethod(
                "OnDestroy",
                BindingFlags.Instance | BindingFlags.NonPublic);

            Assert.That(method, Is.Not.Null);
            method.Invoke(host, null);
        }

        public enum FailureMode
        {
            None,
            Throw,
            ReturnNull,
            ReturnMismatchedId,
        }

        private class TestProvider : IDebugPageProvider
        {
            private readonly FailureMode _failureMode;

            public string Id { get; }
            public string DisplayName { get; }
            public int Order { get; }
            public int CreateCount { get; private set; }

            public TestProvider(
                string id,
                string displayName,
                int order,
                FailureMode failureMode = FailureMode.None)
            {
                Id = id;
                DisplayName = displayName;
                Order = order;
                _failureMode = failureMode;
            }

            public DebugPage CreatePage()
            {
                CreateCount++;

                switch (_failureMode)
                {
                    case FailureMode.Throw:
                        throw new InvalidOperationException("Provider failed.");
                    case FailureMode.ReturnNull:
                        return null;
                    case FailureMode.ReturnMismatchedId:
                        return new DebugPageBuilder("other", "Other").Build();
                    default:
                        return new DebugPageBuilder(Id, DisplayName).Build();
                }
            }
        }

        private sealed class GroupedTestProvider :
            TestProvider,
            IDebugPageGroupProvider
        {
            public DebugPageGroup Group { get; }

            public GroupedTestProvider(
                string id,
                string displayName,
                int order,
                DebugPageGroup group)
                : base(id, displayName, order)
            {
                Group = group;
            }
        }

        private sealed class DiagnosticDataServices : ISharedServiceProvider, ISaveInspection,
            ISaveStorage, IGameSettingsPersistence
        {
            private readonly Dictionary<string, byte[]> _data = new Dictionary<string, byte[]>
            {
                ["settings"] = System.Text.Encoding.UTF8.GetBytes("stored-settings"),
                ["other"] = System.Text.Encoding.UTF8.GetBytes("stored-other")
            };

            public GameSettings Settings { get; }
            public int SaveCount { get; private set; }
            public int ReadCount { get; private set; }
            public int ListCount { get; private set; }
            public bool FailStorage { get; set; }
            public string SaveKey { get; set; } = "settings";
            public GameSettingsPersistenceState State => GameSettingsPersistenceState.Ready;
            public VersionedSaveLoadStatus? LastLoadStatus => VersionedSaveLoadStatus.Succeeded;
            public bool IsDirty => false;
            public bool CanWrite => true;
            public DateTimeOffset? LastSavedAtUtc => null;
            public string LastError => null;
            public event Action Changed { add { } remove { } }

            public DiagnosticDataServices(GameSettings settings) { Settings = settings; }

            public object GetService(Type type)
            {
                if (type == typeof(GameSettings))
                {
                    return Settings;
                }
                return type == typeof(ISaveStorage) || type == typeof(ISaveInspection) ||
                    type == typeof(IGameSettingsPersistence) ? this : null;
            }

            public Task<string[]> ListKeysAsync(CancellationToken cancellationToken = default)
            {
                ListCount++;
                return FailStorage ? throw new InvalidOperationException("Storage unavailable.") :
                    Task.FromResult(new[] { "other", "settings" });
            }
            public Task<byte[]> TryReadAsync(string key, CancellationToken cancellationToken = default)
            {
                ReadCount++;
                return FailStorage ? throw new InvalidOperationException("Storage unavailable.") :
                    Task.FromResult(_data.TryGetValue(key, out byte[] value) ? value : null);
            }
            public Task<byte[]> ReadAsync(string key, CancellationToken cancellationToken = default)
                => TryReadAsync(key, cancellationToken);
            public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
                => Task.FromResult(_data.ContainsKey(key));
            public Task WriteAsync(string key, byte[] data, CancellationToken cancellationToken = default)
            {
                _data[key] = data;
                return Task.CompletedTask;
            }
            public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
            {
                _data.Remove(key);
                return Task.CompletedTask;
            }
            public Task DeleteAllAsync(CancellationToken cancellationToken = default)
            {
                _data.Clear();
                return Task.CompletedTask;
            }
            public Task<VersionedSaveLoadStatus> LoadAsync(string key, CancellationToken cancellationToken = default)
                => Task.FromResult(VersionedSaveLoadStatus.NotFound);
            public Task SaveNowAsync(CancellationToken cancellationToken = default)
            {
                SaveCount++;
                return WriteAsync(SaveKey,
                    System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(Settings.CreateData())), cancellationToken);
            }
            public Task FlushAsync(CancellationToken cancellationToken = default) => SaveNowAsync(cancellationToken);
        }

        private sealed class TestServiceProvider : IServiceProvider
        {
            private readonly IReadOnlyList<IDebugPageProvider> _providers;
            public int ResolveCount { get; private set; }

            public TestServiceProvider(params IDebugPageProvider[] providers)
            {
                _providers = providers;
            }

            public object GetService(Type serviceType)
            {
                ResolveCount++;
                return serviceType == typeof(IReadOnlyList<IDebugPageProvider>)
                    ? _providers
                    : null;
            }
        }
    }
}
