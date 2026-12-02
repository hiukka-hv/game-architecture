using System;
using System.Collections.Generic;
using System.Threading;

namespace UnityArchitect.Systems.PlayerProgress
{
    /// <summary>
    /// Prepares an immutable candidate before any runtime apply. Delegates must be pure,
    /// bounded and must not access feature state, storage, provider credentials or Unity objects.
    /// </summary>
    public sealed class PlayerProgressSnapshotPreparer
    {
        private const int MaximumRules = 128;
        private readonly Dictionary<string, PlayerProgressSectionRule> _rules;
        private readonly Func<PlayerProgressSnapshot, string> _validateSnapshot;
        private readonly int _maximumPayloadBytes;

        public PlayerProgressSnapshotPreparer(
            IEnumerable<PlayerProgressSectionRule> rules,
            int maximumPayloadBytes,
            Func<PlayerProgressSnapshot, string> validateSnapshot)
        {
            if (rules == null)
            {
                throw new ArgumentNullException(nameof(rules));
            }
            if (maximumPayloadBytes <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumPayloadBytes));
            }
            _validateSnapshot = validateSnapshot ?? throw new ArgumentNullException(nameof(validateSnapshot));
            _maximumPayloadBytes = maximumPayloadBytes;
            _rules = new Dictionary<string, PlayerProgressSectionRule>(StringComparer.Ordinal);
            foreach (PlayerProgressSectionRule rule in rules)
            {
                if (rule == null || _rules.Count == MaximumRules || _rules.ContainsKey(rule.Id))
                {
                    throw new ArgumentException("Rules must be unique, nonnull and limited to " + MaximumRules + ".", nameof(rules));
                }
                _rules.Add(rule.Id, rule);
            }
        }

        public PlayerProgressPreparationResult Prepare(
            PlayerProgressSnapshot source,
            CancellationToken cancellationToken = default)
        {
            if (source == null)
            {
                throw new ArgumentNullException(nameof(source));
            }
            cancellationToken.ThrowIfCancellationRequested();
            Dictionary<string, PlayerProgressSection> available =
                new Dictionary<string, PlayerProgressSection>(StringComparer.Ordinal);
            long size = 0;
            foreach (PlayerProgressSection section in source.Sections)
            {
                available.Add(section.Id, section);
                size += section.PayloadSize;
            }
            if (size > _maximumPayloadBytes)
            {
                return Failure(PlayerProgressPreparationStatus.PayloadTooLarge, null,
                    "Snapshot exceeds the configured payload limit.");
            }

            // Complete structural preflight before invoking any game migration or validation callback.
            PlayerProgressPreparationResult rejected = Preflight(available, cancellationToken);
            if (rejected != null)
            {
                return rejected;
            }

            List<PlayerProgressSection> prepared = new List<PlayerProgressSection>(source.Sections.Count);
            bool wasMigrated = false;
            long preparedSize = 0;
            foreach (PlayerProgressSection section in source.Sections)
            {
                cancellationToken.ThrowIfCancellationRequested();
                rejected = PrepareSection(section, cancellationToken, out PlayerProgressSection candidate,
                    out bool sectionMigrated, preparedSize);
                if (rejected != null)
                {
                    return rejected;
                }
                wasMigrated |= sectionMigrated;
                // Preserve unknown/optional sections; absence of a rule is not permission to drop data.
                preparedSize += candidate.PayloadSize;
                if (preparedSize > _maximumPayloadBytes)
                {
                    return Failure(PlayerProgressPreparationStatus.PayloadTooLarge, section.Id,
                        "Prepared snapshot exceeds the configured payload limit.");
                }
                prepared.Add(candidate);
            }

            PlayerProgressSnapshot snapshot = wasMigrated
                ? new PlayerProgressSnapshot(Guid.NewGuid().ToString("N"), prepared)
                : source;
            cancellationToken.ThrowIfCancellationRequested();
            rejected = ValidateWholeSnapshot(snapshot, cancellationToken);
            return rejected ?? new PlayerProgressPreparationResult(
                PlayerProgressPreparationStatus.Succeeded, snapshot, wasMigrated);
        }

        private PlayerProgressPreparationResult Preflight(
            Dictionary<string, PlayerProgressSection> available,
            CancellationToken cancellationToken)
        {
            foreach (PlayerProgressSectionRule rule in _rules.Values)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (!available.TryGetValue(rule.Id, out PlayerProgressSection section))
                {
                    if (rule.IsRequired)
                    {
                        return Failure(PlayerProgressPreparationStatus.MissingSection, rule.Id,
                            "A required progress section is missing.");
                    }
                    continue;
                }
                if (section.SchemaVersion > rule.CurrentSchemaVersion)
                {
                    return Failure(PlayerProgressPreparationStatus.NewerSchema, rule.Id,
                        "Progress was saved with a newer section schema.");
                }
                if (section.SchemaVersion < rule.CurrentSchemaVersion && rule.Migrate == null)
                {
                    return Failure(PlayerProgressPreparationStatus.MigrationMissing, rule.Id,
                        "No migration is configured for this section.");
                }
            }
            return null;
        }

        // Returns a failure, or null with the (possibly migrated) section in candidate.
        private PlayerProgressPreparationResult PrepareSection(
            PlayerProgressSection section,
            CancellationToken cancellationToken,
            out PlayerProgressSection candidate,
            out bool wasMigrated,
            long preparedSize)
        {
            candidate = section;
            wasMigrated = false;
            if (!_rules.TryGetValue(section.Id, out PlayerProgressSectionRule rule))
            {
                return null;
            }

            try
            {
                if (section.SchemaVersion < rule.CurrentSchemaVersion)
                {
                    candidate = rule.Migrate(section);
                    cancellationToken.ThrowIfCancellationRequested();
                    if (candidate == null || candidate.Id != section.Id ||
                        candidate.SchemaVersion != rule.CurrentSchemaVersion)
                    {
                        return Failure(PlayerProgressPreparationStatus.InvalidData, section.Id,
                            "Migration must return the same section at the supported schema.");
                    }
                    wasMigrated = true;
                }
                if (preparedSize + candidate.PayloadSize > _maximumPayloadBytes)
                {
                    return Failure(PlayerProgressPreparationStatus.PayloadTooLarge, section.Id,
                        "Migrated snapshot exceeds the configured payload limit.");
                }
                string error = rule.Validate(candidate);
                cancellationToken.ThrowIfCancellationRequested();
                return string.IsNullOrEmpty(error)
                    ? null
                    : Failure(PlayerProgressPreparationStatus.InvalidData, section.Id, error);
            }
            catch (Exception exception) when (IsCallbackRejection(exception))
            {
                return InvalidCallback(section.Id);
            }
        }

        private PlayerProgressPreparationResult ValidateWholeSnapshot(
            PlayerProgressSnapshot snapshot,
            CancellationToken cancellationToken)
        {
            try
            {
                string error = _validateSnapshot(snapshot);
                cancellationToken.ThrowIfCancellationRequested();
                return string.IsNullOrEmpty(error)
                    ? null
                    : Failure(PlayerProgressPreparationStatus.InvalidData, null, error);
            }
            catch (Exception exception) when (IsCallbackRejection(exception))
            {
                return InvalidCallback(null);
            }
        }

        private static bool IsCallbackRejection(Exception exception)
        {
            return exception is ArgumentException ||
                exception is FormatException ||
                exception is InvalidOperationException;
        }

        private static PlayerProgressPreparationResult InvalidCallback(string sectionId)
        {
            // Do not surface exception text: imported payloads may contain private data.
            return Failure(PlayerProgressPreparationStatus.InvalidData, sectionId,
                "Progress validation or migration rejected the data.");
        }

        private static PlayerProgressPreparationResult Failure(
            PlayerProgressPreparationStatus status, string sectionId, string error)
        {
            return new PlayerProgressPreparationResult(status, sectionId: sectionId, error: error);
        }
    }
}
