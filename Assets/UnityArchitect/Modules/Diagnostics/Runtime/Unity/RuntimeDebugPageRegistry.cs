using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityArchitect.Core.Diagnostics;

[assembly: InternalsVisibleTo("UnityArchitect.Game.Tests")]

namespace UnityArchitect.Platforms.Unity.Diagnostics
{
    internal sealed class RuntimeDebugPageRegistry
    {
        private static readonly DebugPageGroup[] OrderedGroups =
        {
            DebugPageGroup.Overview,
            DebugPageGroup.Modules,
            DebugPageGroup.Data,
            DebugPageGroup.Logs,
        };

        private readonly Entry[] _entries;
        private readonly int[] _groupStarts;
        private readonly int[] _groupCounts;
        private readonly Action<Exception> _reportException;

        public int Count => _entries.Length;
        public int GroupCount => OrderedGroups.Length;

        public RuntimeDebugPageRegistry(
            IReadOnlyList<IDebugPageProvider> providers,
            Action<Exception> reportException = null)
        {
            if (providers == null)
            {
                throw new ArgumentNullException(nameof(providers));
            }

            _reportException = reportException;
            _entries = new Entry[providers.Count];
            HashSet<string> providerIds = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

            for (int index = 0; index < providers.Count; index++)
            {
                IDebugPageProvider provider = providers[index]
                    ?? throw new ArgumentException(
                        $"Debug provider at index {index} is null.",
                        nameof(providers));
                string id = RequireText(
                    provider.Id,
                    $"Debug provider at index {index} has no id.");
                string displayName = RequireText(
                    provider.DisplayName,
                    $"Debug provider '{id}' has no display name.");
                DebugPageGroup group = GetProviderGroup(provider);

                if (!providerIds.Add(id))
                {
                    throw new ArgumentException(
                        $"Duplicate debug provider id '{id}'.",
                        nameof(providers));
                }

                _entries[index] = new Entry(
                    provider,
                    id,
                    displayName,
                    group,
                    provider.Order);
            }

            Array.Sort(
                _entries,
                (left, right) =>
                {
                    int groupComparison = left.Group.CompareTo(right.Group);

                    if (groupComparison != 0)
                    {
                        return groupComparison;
                    }

                    int orderComparison = left.Order.CompareTo(right.Order);

                    if (orderComparison != 0)
                    {
                        return orderComparison;
                    }

                    int displayNameComparison = string.Compare(
                        left.DisplayName,
                        right.DisplayName,
                        StringComparison.Ordinal);

                    return displayNameComparison != 0
                        ? displayNameComparison
                        : string.Compare(
                            left.Id,
                            right.Id,
                            StringComparison.Ordinal);
                });

            _groupStarts = new int[OrderedGroups.Length];
            _groupCounts = new int[OrderedGroups.Length];

            for (int groupIndex = 0;
                 groupIndex < _groupStarts.Length;
                 groupIndex++)
            {
                _groupStarts[groupIndex] = -1;
            }

            for (int entryIndex = 0;
                 entryIndex < _entries.Length;
                 entryIndex++)
            {
                int groupIndex = GetGroupIndex(_entries[entryIndex].Group);

                if (_groupStarts[groupIndex] < 0)
                {
                    _groupStarts[groupIndex] = entryIndex;
                }

                _groupCounts[groupIndex]++;
            }
        }

        public string GetId(int index)
        {
            return GetEntry(index).Id;
        }

        public string GetDisplayName(int index)
        {
            return GetEntry(index).DisplayName;
        }

        public DebugPageGroup GetGroup(int index)
        {
            return GetEntry(index).Group;
        }

        public DebugPageGroup GetGroupAt(int groupIndex)
        {
            if (groupIndex < 0 || groupIndex >= OrderedGroups.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(groupIndex));
            }

            return OrderedGroups[groupIndex];
        }

        public int GetPageCount(DebugPageGroup group)
        {
            return _groupCounts[GetGroupIndex(group)];
        }

        public int GetPageIndex(
            DebugPageGroup group,
            int pageIndexInGroup)
        {
            int groupIndex = GetGroupIndex(group);

            if (pageIndexInGroup < 0 ||
                pageIndexInGroup >= _groupCounts[groupIndex])
            {
                throw new ArgumentOutOfRangeException(
                    nameof(pageIndexInGroup));
            }

            return _groupStarts[groupIndex] + pageIndexInGroup;
        }

        public DebugPage GetOrCreatePage(int index)
        {
            Entry entry = GetEntry(index);

            if (entry.Page != null)
            {
                return entry.Page;
            }

            try
            {
                DebugPage page = entry.Provider.CreatePage()
                    ?? throw new InvalidOperationException(
                        $"Debug provider '{entry.Id}' returned null.");

                if (!string.Equals(
                        page.Id,
                        entry.Id,
                        StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        $"Debug provider '{entry.Id}' returned page id '{page.Id}'.");
                }

                entry.Page = page;
            }
            catch (Exception exception)
            {
                ReportException(exception);
                entry.Page = CreateErrorPage(entry, exception);
            }

            return entry.Page;
        }

        private Entry GetEntry(int index)
        {
            if (index < 0 || index >= _entries.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(index));
            }

            return _entries[index];
        }

        private void ReportException(Exception exception)
        {
            if (_reportException == null)
            {
                return;
            }

            try
            {
                _reportException(exception);
            }
            catch
            {
                // Reporting must not make the runtime debug surface unusable.
            }
        }

        private static DebugPageGroup GetProviderGroup(
            IDebugPageProvider provider)
        {
            if (!(provider is IDebugPageGroupProvider groupedProvider))
            {
                return DebugPageGroup.Modules;
            }

            DebugPageGroup group = groupedProvider.Group;
            GetGroupIndex(group);
            return group;
        }

        private static int GetGroupIndex(DebugPageGroup group)
        {
            for (int index = 0; index < OrderedGroups.Length; index++)
            {
                if (OrderedGroups[index] == group)
                {
                    return index;
                }
            }

            throw new ArgumentOutOfRangeException(
                nameof(group),
                group,
                "Debug page group is not supported.");
        }

        private static DebugPage CreateErrorPage(
            Entry entry,
            Exception exception)
        {
            string capturedError = exception?.ToString();

            if (string.IsNullOrWhiteSpace(capturedError))
            {
                capturedError = "Unknown provider error.";
            }

            return new DebugPageBuilder(entry.Id, entry.DisplayName)
                .Header("Debug Provider Error")
                .Value("Error", () => capturedError)
                .Build();
        }

        private static string RequireText(
            string value,
            string message)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException(message);
            }

            return value.Trim();
        }

        private sealed class Entry
        {
            public IDebugPageProvider Provider { get; }
            public string Id { get; }
            public string DisplayName { get; }
            public DebugPageGroup Group { get; }
            public int Order { get; }
            public DebugPage Page { get; set; }

            public Entry(
                IDebugPageProvider provider,
                string id,
                string displayName,
                DebugPageGroup group,
                int order)
            {
                Provider = provider;
                Id = id;
                DisplayName = displayName;
                Group = group;
                Order = order;
            }
        }
    }
}
