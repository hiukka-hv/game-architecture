using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Game.Settings;
using UnityEngine;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.Save;

namespace Game.Debugging
{
    internal sealed class SaveDataDebugPageProvider : IDebugPageProvider, IDebugPageGroupProvider
    {
        private static readonly string[] SettingsFields =
        {
            "MasterVolume", "MusicVolume", "SoundVolume", "VibrationEnabled",
            "QualityPresetId", "LanguageCode"
        };

        private readonly DebugServiceAccessor _services;
        private readonly List<string> _keys = new List<string>();
        private string[] _allKeys = Array.Empty<string>();
        private string _filter = string.Empty;
        private string _stored = "Refresh keys, select a key, then Read.";
        private string _draft = string.Empty;
        private string _baseline;
        private int _selected = -1;
        private int _field;

        public SaveDataDebugPageProvider(DebugServiceAccessor services)
        {
            _services = services;
        }

        public string Id => "save-data";
        public string DisplayName => "Save data";
        public DebugPageGroup Group => DebugPageGroup.Data;
        public int Order => 0;
        private string Key => _selected >= 0 && _selected < _keys.Count ? _keys[_selected] : null;
        private IGameSettingsPersistence Persistence => _services.TryGetShared<IGameSettingsPersistence>();
        private GameSettings Settings => _services.GetShared<GameSettings>();
        private bool IsSettings => Key != null && string.Equals(Key, Persistence?.SaveKey, StringComparison.Ordinal);

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .TextField("Find key", () => _filter, Filter)
                .Control(new DebugActionRow("Read save",
                    new DebugButton("Keys", RefreshAsync),
                    new DebugButton("Read", ReadAsync),
                    new DebugButton("Copy", token =>
                    {
                        GUIUtility.systemCopyBuffer = _stored;
                        return Task.CompletedTask;
                    })))
                .Control(new DebugChoice("Save key", () => _keys, () => _selected, Select))
                .Value("Access", () => IsSettings
                    ? "Typed editor: apply to runtime; owner persists automatically. Save retries persistence."
                    : "Read only: no registered runtime owner for this schema.")
                .Control(new DebugTextArea("Stored snapshot (not live runtime)", () => _stored))
                .Control(new DebugChoice("Field (owned settings only)",
                    () => IsSettings ? SettingsFields : Array.Empty<string>(), () => _field, SelectField))
                .Value("Runtime value", () => IsSettings ? ReadField() : "—")
                .TextField("Draft value", () => _draft, value => _draft = value)
                .Control(new DebugActionRow("Write owned data",
                    new DebugButton("Apply", ApplyAsync, true),
                    new DebugButton("Save", SaveAsync)))
                .Value("Persistence", () => IsSettings
                    ? $"{Persistence.State}; dirty={Persistence.IsDirty}; error={Persistence.LastError}"
                    : "Unknown schemas and purchase entitlements cannot be edited here.")
                .Build();
        }

        private async Task RefreshAsync(CancellationToken token)
        {
            string[] keys = await _services.GetShared<ISaveInspection>().ListKeysAsync(token);
            token.ThrowIfCancellationRequested();
            List<string> available = new List<string>(keys);
            string owned = Persistence?.SaveKey;
            if (!string.IsNullOrEmpty(owned) && !available.Contains(owned))
            {
                available.Add(owned);
            }
            available.Sort(StringComparer.Ordinal);
            _allKeys = available.ToArray();
            Filter(_filter);
        }

        private void Filter(string value)
        {
            _filter = value ?? string.Empty;
            _keys.Clear();
            foreach (string key in _allKeys)
            {
                if (key.IndexOf(_filter.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _keys.Add(key);
                }
            }
            Select(_keys.Count == 0 ? -1 : 0);
        }

        private void Select(int index)
        {
            _selected = index;
            _stored = "Tap Read to load this key's stored snapshot.";
            SelectField(0);
        }

        private void SelectField(int index)
        {
            _field = index;
            _baseline = IsSettings ? ReadField() : null;
            _draft = _baseline ?? string.Empty;
        }

        private async Task ReadAsync(CancellationToken token)
        {
            string key = Key ?? throw new InvalidOperationException("Select a key first.");
            byte[] bytes = await _services.GetShared<ISaveStorage>().TryReadAsync(key, token);
            token.ThrowIfCancellationRequested();
            if (Key != key)
            {
                return;
            }
            _stored = bytes == null ? "No stored data yet." : Decode(bytes);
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

        private string ReadField()
        {
            switch (_field)
            {
                case 0: return Settings.MasterVolume.ToString("R", CultureInfo.InvariantCulture);
                case 1: return Settings.MusicVolume.ToString("R", CultureInfo.InvariantCulture);
                case 2: return Settings.SoundVolume.ToString("R", CultureInfo.InvariantCulture);
                case 3: return Settings.VibrationEnabled.ToString();
                case 4: return Settings.QualityPresetId;
                case 5: return Settings.LanguageCode;
                default: throw new InvalidOperationException("Select a supported field.");
            }
        }

        private Task ApplyAsync(CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            RequireWritableOwner();
            if (!string.Equals(_baseline, ReadField(), StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Runtime changed since selection. Select the field again before applying.");
            }
            if (_field <= 2)
            {
                float value = float.Parse(_draft, CultureInfo.InvariantCulture);
                if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f || value > 1f)
                {
                    throw new ArgumentException("Volume must be a finite number from 0 to 1.");
                }
                if (_field == 0)
                {
                    Settings.SetMasterVolume(value);
                }
                else if (_field == 1)
                {
                    Settings.SetMusicVolume(value);
                }
                else
                {
                    Settings.SetSoundVolume(value);
                }
            }
            else if (_field == 3)
            {
                Settings.SetVibrationEnabled(bool.Parse(_draft));
            }
            else if (_field == 4)
            {
                Settings.SetQualityPresetId(_draft);
            }
            else if (_field == 5)
            {
                Settings.SetLanguageCode(_draft);
            }
            else
            {
                throw new InvalidOperationException("Select a supported field.");
            }
            _baseline = ReadField();
            return Task.CompletedTask;
        }

        private async Task SaveAsync(CancellationToken token)
        {
            RequireWritableOwner();
            await Persistence.SaveNowAsync(token);
            await ReadAsync(token);
        }

        private void RequireWritableOwner()
        {
            if (!IsSettings || !Persistence.CanWrite)
            {
                throw new InvalidOperationException("This key has no writable, initialized runtime owner.");
            }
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
