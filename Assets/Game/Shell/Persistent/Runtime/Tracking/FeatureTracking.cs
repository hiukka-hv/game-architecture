using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Scene;
using UnityArchitect.Systems.Analytics;
using UnityArchitect.Systems.Logging;
using UnityArchitect.Systems.Save;

namespace Game.Tracking
{
    /// <summary>
    /// Remembers, across sessions, how often each feature was opened (<c>open_index</c>) and which features were
    /// already shown, so <c>feature_first_show</c> is sent once per player. Loads with the persistent scope and saves
    /// after each change; a failed save is logged and retried with the next change. Main thread.
    /// </summary>
    public sealed class FeatureTracking : ISceneServiceLifetime
    {
        public const string FirstShowEvent = "feature_first_show";
        private const int SchemaVersion = 1;

        private readonly IAnalyticsService _analytics;
        private readonly IVersionedSaveService _save;
        private readonly string _saveKey;
        private readonly ILogService _logging;
        private readonly Dictionary<string, Entry> _features = new Dictionary<string, Entry>(StringComparer.Ordinal);
        private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);
        private readonly Dictionary<string, string> _openPlacements =
            new Dictionary<string, string>(StringComparer.Ordinal);

        /// <param name="save">Null keeps the counts for this session only.</param>
        public FeatureTracking(IAnalyticsService analytics, IVersionedSaveService save, string saveKey,
            ILogService logging)
        {
            _analytics = analytics;
            _save = save;
            _saveKey = saveKey;
            _logging = logging?.For<FeatureTracking>();
        }

        public async UniTask InitializeAsync(CancellationToken cancellationToken = default)
        {
            if (_save == null)
            {
                return;
            }

            VersionedSaveLoadResult<Data> result =
                await _save.TryLoadAsync<Data>(_saveKey, SchemaVersion, cancellationToken);
            if (result.Status == VersionedSaveLoadStatus.Succeeded && result.Value?.Features != null)
            {
                foreach (Entry entry in result.Value.Features)
                {
                    if (!string.IsNullOrEmpty(entry?.Name) && !_features.ContainsKey(entry.Name))
                    {
                        _features[entry.Name] = entry;
                    }
                }
            }
        }

        public UniTask ShutdownAsync(CancellationToken cancellationToken = default) => UniTask.CompletedTask;

        /// <summary>Counts one more opening of <paramref name="feature"/> and returns its <c>open_index</c>.</summary>
        public int NextOpenIndex(string feature)
        {
            Entry entry = EntryOf(feature);
            entry.Opens++;
            SaveLater();
            return entry.Opens;
        }

        /// <summary>The <c>open_index</c> of the latest opening of <paramref name="feature"/>, 0 when never.</summary>
        public int OpenIndexOf(string feature) =>
            _features.TryGetValue(feature ?? string.Empty, out Entry entry) ? entry.Opens : 0;

        /// <summary>
        /// Gives the next <c>feature_open</c> of <paramref name="feature"/> its placement, such as <c>home_icon</c>.
        /// Call it just before the button or popup opens the feature.
        /// </summary>
        public void SetOpenPlacement(string feature, string placement) =>
            _openPlacements[feature ?? string.Empty] = placement ?? string.Empty;

        /// <summary>The placement set for this opening of <paramref name="feature"/>; empty when none. Used once.
        /// </summary>
        public string TakeOpenPlacement(string feature)
        {
            string key = feature ?? string.Empty;
            if (!_openPlacements.TryGetValue(key, out string placement))
            {
                return string.Empty;
            }

            _openPlacements.Remove(key);
            return placement;
        }

        /// <summary>
        /// Sends <c>feature_first_show</c> the first time the player sees <paramref name="feature"/>, such as its
        /// Home icon appearing, with where it showed. Call it each time it shows; later calls send nothing.
        /// </summary>
        public void TrackFirstShow(string feature, string placement = null)
        {
            Entry entry = EntryOf(feature);
            if (entry.Shown)
            {
                return;
            }

            entry.Shown = true;
            SaveLater();
            _analytics?.Track(FirstShowEvent, new Dictionary<string, AnalyticsValue>
            {
                ["feature_name"] = AnalyticsValue.FromString(entry.Name),
                ["placement"] = AnalyticsValue.FromString(placement ?? string.Empty),
            });
        }

        private Entry EntryOf(string feature)
        {
            string name = feature ?? string.Empty;
            if (!_features.TryGetValue(name, out Entry entry))
            {
                entry = new Entry { Name = name };
                _features[name] = entry;
            }

            return entry;
        }

        private async void SaveLater()
        {
            if (_save == null)
            {
                return;
            }

            var data = new Data();
            foreach (Entry entry in _features.Values)
            {
                data.Features.Add(new Entry { Name = entry.Name, Opens = entry.Opens, Shown = entry.Shown });
            }

            await _gate.WaitAsync();
            try
            {
                await _save.SaveAsync(_saveKey, data, SchemaVersion);
            }
            catch (Exception exception)
            {
                _logging?.Warning("Saving feature tracking counts failed; the next change saves again.", exception);
            }
            finally
            {
                _gate.Release();
            }
        }

        private sealed class Data
        {
            public List<Entry> Features = new List<Entry>();
        }

        private sealed class Entry
        {
            public string Name;
            public int Opens;
            public bool Shown;
        }
    }
}
