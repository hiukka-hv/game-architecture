using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Game.Persistent;
using UnityEngine;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.Save;
using UnityArchitect.Systems.PlayerProgress;

namespace Game.Debugging
{
    internal sealed class SaveDataDebugPageProvider : IDebugPageProvider, IDebugPageGroupProvider
    {
        private static readonly string[] Sources = { "Runtime", "All keys (includes stored only)" };
        private readonly DebugServiceAccessor _services;
        private readonly DebugDataEditorRegistry _editors;
        private readonly List<string> _keys = new List<string>();
        private readonly List<string> _fields = new List<string>();
        private string[] _allKeys = Array.Empty<string>();
        private string _filter = string.Empty;
        private string _stored = "Choose a key.";
        private string _draft = string.Empty;
        private string _message = string.Empty;
        private string _storageMessage = string.Empty;
        private int _selected = -1;
        private int _field = -1;
        private int _source;
        private bool _showStored;
        private bool _writeUncertain;
        private IDebugDataEditor _editor;
        private DebugDataSnapshot _baseline;
        private DebugDataSnapshot _working;

        public SaveDataDebugPageProvider(DebugServiceAccessor services, DebugDataEditorRegistry editors)
        {
            _services = services ?? throw new ArgumentNullException(nameof(services));
            _editors = editors ?? throw new ArgumentNullException(nameof(editors));
        }

        public string Id => "save-data";
        public string DisplayName => "Data";
        public DebugPageGroup Group => DebugPageGroup.Data;
        public int Order => 0;
        private string Key => _selected >= 0 && _selected < _keys.Count ? _keys[_selected] : null;
        private DebugDataField Field => _working != null && _field >= 0 && _field < _working.Fields.Count
            ? _working.Fields[_field] : null;
        private bool HasOwner => _baseline != null && _editor != null &&
            ReferenceEquals(_editor, _editors.Find(Key));
        private bool CanEdit => HasOwner && !_writeUncertain &&
            (_editor.Capabilities & DebugDataCapabilities.Apply) != 0;
        private bool CanSave => CanEdit && (_editor.Capabilities & DebugDataCapabilities.Save) != 0;
        private bool HasDraft => _baseline != null &&
            (!ReferenceEquals(_baseline, _working) || IsScalar && _draft != Field.Value);
        private bool IsScalar => Field != null && Field.Kind != DebugDataValueKind.Object &&
            Field.Kind != DebugDataValueKind.List;
        private bool IsBoolean => Field?.Kind == DebugDataValueKind.Boolean;
        private bool CanRemove => Field != null && Field.Name.LastIndexOf('/') >= 0 &&
            int.TryParse(Field.Name.Substring(Field.Name.LastIndexOf('/') + 1), out _);

        public DebugPage CreatePage()
        {
            DebugPageBuilder builder = new DebugPageBuilder(Id, DisplayName).OnOpen(RefreshAsync);
            builder = AddSelectionControls(builder);
            builder = AddFieldControls(builder);
            builder = AddEditControls(builder);
            return AddStoredSnapshotControls(builder).Build();
        }

        private DebugPageBuilder AddSelectionControls(DebugPageBuilder builder)
        {
            return builder
                .Control(new DebugChoice("Source", () => Sources, () => _source,
                    index => { if (CanNavigate()) { _source = index; } },
                    async (index, token) =>
                    {
                        if (CanNavigate()) { _source = index; await RefreshAsync(token); }
                    }))
                .TextField("Find key", () => _filter, Filter)
                .Control(new DebugActionRow("Read data", new DebugButton("Reload", RefreshAsync)))
                .Control(new DebugChoice("Data key", () => _keys, () => _selected, Select,
                    async (index, token) =>
                    {
                        if (CanNavigate()) { Select(index); await ReadAsync(token); }
                    }))
                .Value("Selected key", () => Key ?? "Choose a key.")
                .Value("Context", () => _baseline?.ContextLabel ?? "No runtime context")
                .Value("Access", () => CanEdit ? "Runtime owner connected. Changes stay in a draft until Apply." :
                    HasOwner ? "Read only / operation unconfirmed. Reload runtime before another write." :
                    "Stored only / owner unavailable. Not applied to runtime. IAP is protected.");
        }

        private DebugPageBuilder AddFieldControls(DebugPageBuilder builder)
        {
            return builder
                .Control(new DebugChoice("Field", () => _fields, () => _field, SelectField))
                .When(() => HasOwner)
                .Value("Current value", () => Field?.Value ?? string.Empty)
                .When(() => HasOwner && !CanEdit)
                .Value("Field type", () => Field?.Kind.ToString() ?? string.Empty)
                .When(() => CanEdit && Field != null)
                .TextField("Draft value", () => _draft, value => _draft = value,
                    "Enter a value; numbers use a decimal point")
                .When(() => CanEdit && IsScalar && !IsBoolean)
                .Toggle("Draft enabled", () => bool.TryParse(_draft, out bool value) && value,
                    (value, token) => { _draft = value.ToString(); return Task.CompletedTask; })
                .When(() => CanEdit && IsBoolean)
                .Value("Caution", () => Field?.Warning ?? string.Empty)
                .When(() => CanEdit && !string.IsNullOrEmpty(Field?.Warning));
        }

        private DebugPageBuilder AddEditControls(DebugPageBuilder builder)
        {
            return builder
                .Control(new DebugButton("Add item / create object", token => ChangeStructure(true)))
                .When(() => CanEdit && _working.Document != null &&
                    (Field?.Kind == DebugDataValueKind.List || Field?.Kind == DebugDataValueKind.Object && Field.IsNull))
                .Control(new DebugButton("Remove item", token => ChangeStructure(false), true))
                .When(() => CanEdit && _working.Document != null && CanRemove)
                .Control(new DebugButton("Apply", token => ApplyAsync(false, token), true))
                .When(() => CanEdit)
                .Control(new DebugButton("Apply & Save", token => ApplyAsync(true, token), true))
                .When(() => CanSave)
                .Control(new DebugButton("Revert Draft / Reload runtime", ReadAsync, true))
                .When(() => _baseline != null || _writeUncertain)
                .Value("Persistence", () => "Apply does not explicitly save. A later game autosave may persist it.")
                .When(() => CanEdit)
                .Value("Result", () => _message);
        }

        private DebugPageBuilder AddStoredSnapshotControls(DebugPageBuilder builder)
        {
            return builder
                .Toggle("Show stored snapshot", () => _showStored,
                    async (value, token) =>
                    {
                        _showStored = value;
                        if (value && Key != null) { await ReadStoredAsync(Key, token); }
                    })
                .Value("Storage", () => _storageMessage)
                .When(() => _showStored)
                .Control(new DebugTextArea("Stored snapshot (not live runtime)", () => _stored))
                .When(() => _showStored);
        }

        private async Task RefreshAsync(CancellationToken token)
        {
            if (!CanNavigate())
            {
                return;
            }
            List<string> available = new List<string>(_editors.Keys);
            _storageMessage = string.Empty;
            try
            {
                ISaveInspection storage = _services.TryGetShared<ISaveInspection>();
                if (_source != 0 && storage != null)
                {
                    foreach (string key in await storage.ListKeysAsync(token))
                    {
                        if (!available.Contains(key))
                        {
                            available.Add(key);
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                _storageMessage = "Stored keys unavailable: " + exception.Message;
            }
            token.ThrowIfCancellationRequested();
            available.Sort(StringComparer.Ordinal);
            _allKeys = available.ToArray();
            Filter(_filter);
            if (_keys.Count > 0)
            {
                Select(_selected >= 0 ? _selected : 0);
                await ReadAsync(token);
            }
            else
            {
                _message = "No matching runtime owner. Open its scene or choose All keys for stored data.";
            }
        }

        private void Filter(string value)
        {
            if (!CanNavigate())
            {
                return;
            }
            string previous = Key;
            _filter = value ?? string.Empty;
            _keys.Clear();
            foreach (string key in _allKeys)
            {
                if ((_source != 0 || _editors.Find(key) != null) &&
                    key.IndexOf(_filter.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _keys.Add(key);
                }
            }
            int retained = previous == null ? -1 : _keys.IndexOf(previous);
            if (retained < 0)
            {
                Select(-1);
            }
            else
            {
                _selected = retained;
            }
        }

        private void Select(int index)
        {
            if (!CanNavigate())
            {
                return;
            }
            _selected = index;
            _editor = null;
            _baseline = null;
            _working = null;
            _field = -1;
            _fields.Clear();
            _draft = string.Empty;
            _message = string.Empty;
            _stored = "Select a key to load its stored snapshot.";
            _writeUncertain = false;
        }

        private bool CanNavigate()
        {
            if (!HasDraft && !_writeUncertain)
            {
                return true;
            }
            _message = "Draft retained. Apply it or use Revert Draft / Reload runtime before changing keys.";
            return false;
        }

        private void SelectField(int index)
        {
            try
            {
                StageValue();
                SetWorking(_working, index);
            }
            catch (Exception exception)
            {
                _message = "Draft retained: " + exception.Message;
            }
        }

        private void StageValue()
        {
            if (IsScalar && _draft != Field.Value)
            {
                _working = _working.WithValue(Field.Name, _draft);
            }
        }

        private void SetWorking(DebugDataSnapshot snapshot, int selected)
        {
            _working = snapshot;
            _fields.Clear();
            if (snapshot != null)
            {
                foreach (DebugDataField field in snapshot.Fields)
                {
                    _fields.Add(field.Name + " · " + (field.IsNull ? "null" : field.Value));
                }
            }
            _field = Math.Min(Math.Max(selected, 0), _fields.Count - 1);
            _draft = Field?.Value ?? string.Empty;
        }

        private Task ChangeStructure(bool add)
        {
            DebugDataDocument document = add ? _working.Document.AddItem(Field.Name) :
                _working.Document.RemoveItem(Field.Name);
            SetWorking(_working.WithDocument(document), _field);
            _message = "Draft changed. Apply to update the game.";
            return Task.CompletedTask;
        }

        private async Task ReadAsync(CancellationToken token)
        {
            string key = Key ?? throw new InvalidOperationException("Select a key first.");
            _baseline = null;
            _writeUncertain = false;
            SetWorking(null, -1);
            _editor = _editors.Find(key);
            if (_editor != null)
            {
                IDebugDataEditor owner = _editor;
                DebugDataSnapshot snapshot = await owner.ReadAsync(token);
                token.ThrowIfCancellationRequested();
                if (Key != key || !ReferenceEquals(owner, _editors.Find(key)))
                {
                    return;
                }
                _baseline = snapshot;
                SetWorking(snapshot, 0);
                _writeUncertain = false;
                _message = "Loaded current runtime data.";
            }
            else
            {
                _message = "Stored snapshot only. No runtime owner is connected.";
            }
            if (_showStored)
            {
                await ReadStoredAsync(key, token);
            }
        }

        private async Task ReadStoredAsync(string key, CancellationToken token)
        {
            try
            {
                GamePlayerProgressService progress = _services.TryGetShared<GamePlayerProgressService>();
                if (progress != null && progress.IsOpen)
                {
                    foreach (PlayerProgressSection section in progress.Session.DurableCheckpoint.Snapshot.Sections)
                    {
                        if (section.Id == key)
                        {
                            token.ThrowIfCancellationRequested();
                            byte[] payload = section.CopyPayload();
                            _stored = $"Profile checkpoint; section schema {section.SchemaVersion}\n" +
                                Encoding.UTF8.GetString(payload, 0, Math.Min(payload.Length, 16384)) +
                                (payload.Length > 16384 ? "\n[Preview truncated at 16 KiB]" : string.Empty);
                            return;
                        }
                    }
                }
                ISaveStorage storage = _services.TryGetShared<ISaveStorage>();
                byte[] bytes = storage == null ? null : await storage.TryReadAsync(key, token);
                token.ThrowIfCancellationRequested();
                if (Key == key)
                {
                    _stored = bytes == null ? "No stored snapshot." : Decode(bytes);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception exception)
            {
                if (Key == key)
                {
                    _stored = "Stored snapshot unavailable: " + exception.Message;
                }
            }
        }


        private async Task ApplyAsync(bool persist, CancellationToken token)
        {
            if (!CanEdit)
            {
                throw new InvalidOperationException("The runtime owner is unavailable. Reload keys.");
            }
            string key = Key;
            IDebugDataEditor owner = _editor;
            DebugDataApplyResult result;
            // Parsing is local and cannot mutate the owner; keep malformed text editable.
            StageValue();
            try
            {
                result = await owner.WriteAsync(_baseline, _working, persist, token);
            }
            catch (Exception exception)
            {
                _message = "Operation not confirmed; draft retained. " + exception.Message;
                _writeUncertain = true;
                throw;
            }
            if (Key != key || !ReferenceEquals(owner, _editors.Find(key)))
            {
                _message = "Owner operation completed; reload the current owner to inspect its state.";
                return;
            }
            _writeUncertain = !result.RuntimeApplied.HasValue ||
                result.PersistenceRequested && result.Persisted != true;
            if (result.RuntimeApplied == true && result.Snapshot != null)
            {
                _baseline = result.Snapshot;
                SetWorking(result.Snapshot, _field);
            }
            _message = result.RuntimeApplied == true ? "Applied to runtime. " :
                result.RuntimeApplied == false ? "Runtime was not changed. Draft retained. " :
                "Runtime outcome unconfirmed. ";
            _message += !result.PersistenceRequested ? "No explicit save requested; autosave may persist it." :
                result.Persisted == true ? "Saved." : result.Persisted == false ? "Not saved. " :
                "Save unconfirmed. Reload runtime and inspect storage before another write. ";
            _message += result.Error;
            // A cancelled/failed optional preview must not make a committed Apply look unsuccessful.
            if (_showStored && persist && !token.IsCancellationRequested)
            {
                try
                {
                    await ReadStoredAsync(key, token);
                }
                catch (OperationCanceledException)
                {
                    _stored = "Stored preview cancelled after successful Apply.";
                }
            }
        }

        private static string Decode(byte[] bytes)
        {
            const int previewLimit = 16384;
            string text = Encoding.UTF8.GetString(bytes, 0, Math.Min(bytes.Length, previewLimit));
            if (bytes.Length > previewLimit)
            {
                return text + "\n[Preview truncated at 16 KiB]";
            }
            try
            {
                StoredEnvelope envelope = JsonUtility.FromJson<StoredEnvelope>(text);
                if (envelope != null && envelope.FormatVersion == SaveEnvelopeFormat.Current)
                {
                    byte[] payload = Convert.FromBase64String(envelope.Payload);
                    using (SHA256 hash = SHA256.Create())
                    {
                        string checksum = Convert.ToBase64String(hash.ComputeHash(payload));
                        bool valid = string.Equals(checksum, envelope.PayloadChecksum, StringComparison.Ordinal);
                        return $"Schema {envelope.SchemaVersion}; checksum {(valid ? "OK" : "INVALID")}\n" +
                            Encoding.UTF8.GetString(payload);
                    }
                }
            }
            catch (Exception exception) when (exception is ArgumentException || exception is FormatException)
            {
                return "Unreadable envelope: " + exception.Message + "\n" + text;
            }
            return text;
        }

        [Serializable]
        private sealed class StoredEnvelope
        {
            public int FormatVersion = 0;
            public int SchemaVersion = 0;
            public string Payload = string.Empty;
            public string PayloadChecksum = string.Empty;
        }
    }
}
