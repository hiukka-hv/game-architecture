using System;
using System.Collections.Generic;
using System.Globalization;
using UnityArchitect.Core.Diagnostics;
using UnityArchitect.Systems.RemoteConfig;

namespace Game.Debugging
{
    internal sealed class RemoteConfigDebugPageProvider : IDebugPageProvider, IDebugPageGroupProvider
    {
        private readonly DebugServiceAccessor _services;
        private readonly List<string> _keys = new List<string>();
        private string _filter = string.Empty;
        private string _draft = string.Empty;
        private int _selected = -1;

        public RemoteConfigDebugPageProvider(DebugServiceAccessor services)
        {
            _services = services;
        }

        public string Id => "remote-config";
        public string DisplayName => "Remote Config";
        public DebugPageGroup Group => DebugPageGroup.Data;
        public int Order => 10;
        private IRemoteConfigService Service => _services.GetShared<IRemoteConfigService>();
        private IRemoteConfigOverrides Overrides => _services.GetShared<IRemoteConfigOverrides>();
        private string Key => _selected >= 0 && _selected < _keys.Count ? _keys[_selected] : null;

        public DebugPage CreatePage()
        {
            return new DebugPageBuilder(Id, DisplayName)
                .OnOpen(token =>
                {
                    token.ThrowIfCancellationRequested();
                    Filter(_filter);
                    return System.Threading.Tasks.Task.CompletedTask;
                })
                .Value("Source / fetched", () => $"{Service.Current.Origin} / {Service.Current.UpdatedAtUtc:u}")
                .Value("Last error", () => Service.LastError ?? "None")
                .TextField("Find key", () => _filter, Filter)
                .Control(new DebugChoice("Key", () => _keys, () => _selected, Select))
                .Value("Selected key", () => Key ?? "No matching keys. Clear the search or retry Refresh.")
                .Value("Base value", () => Key == null ? "Select a key" : Overrides.BaseSnapshot.Values[Key].ToString())
                .Value("Effective value", () => Key == null ? "Select a key" : Service.Current.Values[Key].ToString())
                .Value("Type / override", () => Key == null ? "—" :
                    $"{Service.Current.Values[Key].Type} / {Overrides.IsOverridden(Key)}")
                .TextField("Draft value", () => _draft, value => _draft = value)
                .When(() => Key != null)
                .Control(new DebugActionRow("Override",
                    new DebugButton("Apply", token => Overrides.SetOverrideAsync(RequireKey(), Parse(), token)),
                    new DebugButton("Clear", token => Overrides.ClearOverrideAsync(RequireKey(), token))))
                .When(() => Key != null)
                .Control(new DebugButton("Fetch", async token =>
                    {
                        await Service.RefreshAsync(token);
                        Filter(_filter);
                    }))
                .Value("Lifetime", () => "Overrides last for this session. Startup-only consumers need re-entry.")
                .Build();
        }

        private string RequireKey() => Key ?? throw new InvalidOperationException("Select a key first.");

        private void Filter(string value)
        {
            _filter = value;
            _keys.Clear();
            foreach (string key in Service.Current.Values.Keys)
            {
                if (key.IndexOf(value.Trim(), StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    _keys.Add(key);
                }
            }
            _keys.Sort(StringComparer.Ordinal);
            Select(_keys.Count == 0 ? -1 : 0);
        }

        private void Select(int index)
        {
            _selected = index;
            _draft = Key == null ? string.Empty : Service.Current.Values[Key].ToString();
        }

        private RemoteConfigValue Parse()
        {
            switch (Service.Current.Values[RequireKey()].Type)
            {
                case RemoteConfigValueType.Boolean:
                    return RemoteConfigValue.FromBoolean(bool.Parse(_draft));
                case RemoteConfigValueType.Integer:
                    return RemoteConfigValue.FromInteger(long.Parse(_draft, CultureInfo.InvariantCulture));
                case RemoteConfigValueType.Number:
                    return RemoteConfigValue.FromNumber(double.Parse(_draft, CultureInfo.InvariantCulture));
                case RemoteConfigValueType.Json:
                    return RemoteConfigValue.FromJson(_draft);
                default:
                    return RemoteConfigValue.FromString(_draft);
            }
        }
    }
}
