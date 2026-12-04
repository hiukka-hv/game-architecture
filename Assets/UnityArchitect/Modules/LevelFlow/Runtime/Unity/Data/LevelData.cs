using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.LevelFlow
{
    /// <summary>
    /// Exports the participants under a level root to one JSON document and applies such a document back.
    /// Main thread only.
    /// </summary>
    public static class LevelData
    {
        public static string Export(GameObject root)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            List<ILevelDataParticipant> participants = Participants(root);
            ThrowOnDuplicateKeys(root, participants);
            var document = new LevelDataDocument();
            foreach (ILevelDataParticipant participant in participants)
            {
                document.entries.Add(new LevelDataEntry { key = participant.DataKey, json = participant.Capture() });
            }

            return JsonUtility.ToJson(document, true);
        }

        public static async Task<LevelDataImportResult> ImportAsync(
            GameObject root, string json, CancellationToken cancellationToken = default)
        {
            if (root == null)
            {
                throw new ArgumentNullException(nameof(root));
            }

            LevelDataDocument document = ReadDocument(json);
            var result = new LevelDataImportResult();
            Dictionary<string, ILevelDataParticipant> byKey = IndexByKey(Participants(root), result);
            var seen = new HashSet<string>();
            foreach (LevelDataEntry entry in document.entries)
            {
                if (!byKey.TryGetValue(entry.key ?? string.Empty, out ILevelDataParticipant participant))
                {
                    result.UnknownKeys.Add(entry.key);
                    continue;
                }

                seen.Add(entry.key);
                try
                {
                    await participant.RestoreAsync(entry.json, cancellationToken);
                    result.Applied++;
                }
                catch (Exception exception) when (!(exception is OperationCanceledException))
                {
                    result.Errors.Add($"{entry.key}: {exception.Message}");
                }
            }

            result.NotInFile.AddRange(byKey.Keys.Where(key => !seen.Contains(key)));
            return result;
        }

        private static LevelDataDocument ReadDocument(string json)
        {
            LevelDataDocument document;
            try
            {
                document = JsonUtility.FromJson<LevelDataDocument>(json);
            }
            catch (ArgumentException exception)
            {
                throw new FormatException("The text is not level data JSON: " + exception.Message, exception);
            }

            return document?.entries != null
                ? document
                : throw new FormatException("The JSON has no level data entries.");
        }

        private static List<ILevelDataParticipant> Participants(GameObject root)
        {
            ILevelDataParticipant[] all = root.GetComponentsInChildren<ILevelDataParticipant>(true);
            List<Transform> containers = all.OfType<ILevelDataContainer>()
                .Select(container => ((Component)container).transform).ToList();
            return all.Where(participant => !IsInsideAContainer(((Component)participant).transform, containers))
                .ToList();
        }

        private static bool IsInsideAContainer(Transform transform, List<Transform> containers)
        {
            return containers.Any(container => container != transform && transform.IsChildOf(container));
        }

        private static void ThrowOnDuplicateKeys(GameObject root, List<ILevelDataParticipant> participants)
        {
            string[] duplicates = participants.GroupBy(participant => participant.DataKey)
                .Where(group => group.Count() > 1).Select(group => group.Key).ToArray();
            if (duplicates.Length > 0)
            {
                throw new InvalidOperationException(
                    $"'{root.name}' has duplicate level data keys: {string.Join(", ", duplicates)}.");
            }
        }

        private static Dictionary<string, ILevelDataParticipant> IndexByKey(
            List<ILevelDataParticipant> participants, LevelDataImportResult result)
        {
            var byKey = new Dictionary<string, ILevelDataParticipant>();
            var duplicates = new HashSet<string>();
            foreach (ILevelDataParticipant participant in participants)
            {
                if (!byKey.TryAdd(participant.DataKey, participant))
                {
                    duplicates.Add(participant.DataKey);
                }
            }

            foreach (string key in duplicates)
            {
                byKey.Remove(key);
                result.Errors.Add($"{key}: more than one object uses this key, so it was not imported.");
            }

            return byKey;
        }
    }
}
