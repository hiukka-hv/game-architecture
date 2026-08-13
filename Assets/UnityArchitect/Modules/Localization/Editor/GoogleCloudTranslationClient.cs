using System;
using System.Collections.Generic;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace UnityArchitect.Platforms.Unity.Localization.Editor
{
    internal sealed class LocalizationTranslationChange
    {
        public string Key;
        public string SourceValue;
        public string TargetLocale;
        public string TranslatedValue;
    }

    internal sealed class LocalizationTranslationPreview
    {
        public readonly List<LocalizationTranslationChange> Changes =
            new List<LocalizationTranslationChange>();
        public readonly List<string> Issues = new List<string>();
        public int SourceCharacters;
    }

    internal static class GoogleCloudTranslationClient
    {
        private const string Endpoint =
            "https://translation.googleapis.com/language/translate/v2";
        private const int MaximumStringsPerRequest = 128;
        private const int RecommendedCharactersPerRequest = 5000;

        private static readonly Regex PlaceholderPattern =
            new Regex(
                @"\{(?:\d+)(?:,[^}:]+)?(?::[^}]+)?\}",
                RegexOptions.Compiled | RegexOptions.CultureInvariant);

        public static async Task<LocalizationTranslationPreview> TranslateAsync(
            LocalizationEditorDocument document,
            string sourceLocale,
            IReadOnlyList<string> targetLocales,
            string apiKey,
            bool missingOnly,
            string key = null)
        {
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                throw new InvalidOperationException(
                    "Google Cloud Translation API key is required.");
            }

            LocalizationEditorLocale source =
                document.FindLocale(sourceLocale);
            if (source == null)
            {
                throw new InvalidOperationException(
                    $"Source locale '{sourceLocale}' is not registered.");
            }

            LocalizationTranslationPreview preview =
                new LocalizationTranslationPreview();

            for (int targetIndex = 0;
                 targetIndex < targetLocales.Count;
                 targetIndex++)
            {
                string targetLocale = targetLocales[targetIndex];
                LocalizationEditorLocale target =
                    document.FindLocale(targetLocale);
                if (target == null)
                {
                    preview.Issues.Add(
                        $"Target locale '{targetLocale}' is not registered.");
                    continue;
                }

                List<LocalizationEditorEntry> candidates =
                    new List<LocalizationEditorEntry>();
                for (int entryIndex = 0;
                     entryIndex < source.Entries.Count;
                     entryIndex++)
                {
                    LocalizationEditorEntry sourceEntry =
                        source.Entries[entryIndex];
                    if (!string.IsNullOrEmpty(key) &&
                        !string.Equals(
                            sourceEntry.Key,
                            key,
                            StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (string.IsNullOrEmpty(sourceEntry.Value))
                    {
                        continue;
                    }

                    LocalizationEditorEntry targetEntry =
                        target.FindEntry(sourceEntry.Key);

                    if (missingOnly &&
                        targetEntry != null &&
                        !string.IsNullOrEmpty(targetEntry.Value))
                    {
                        continue;
                    }

                    candidates.Add(sourceEntry);
                    preview.SourceCharacters +=
                        sourceEntry.Value?.Length ?? 0;
                }

                List<List<LocalizationEditorEntry>> batches =
                    CreateBatches(candidates);
                for (int batchIndex = 0;
                     batchIndex < batches.Count;
                     batchIndex++)
                {
                    List<LocalizationEditorEntry> batch = batches[batchIndex];
                    string[] sourceValues = new string[batch.Count];
                    for (int index = 0; index < batch.Count; index++)
                    {
                        sourceValues[index] = batch[index].Value ?? string.Empty;
                    }

                    string[] translations = await SendRequestAsync(
                        sourceLocale,
                        targetLocale,
                        sourceValues,
                        apiKey);

                    if (translations.Length != batch.Count)
                    {
                        throw new InvalidOperationException(
                            "Google Cloud Translation returned a different " +
                            "number of values than requested.");
                    }

                    for (int index = 0; index < batch.Count; index++)
                    {
                        LocalizationEditorEntry sourceEntry = batch[index];
                        string translated = translations[index];
                        if (!HaveMatchingPlaceholders(
                                sourceEntry.Value,
                                translated))
                        {
                            preview.Issues.Add(
                                $"'{targetLocale}:{sourceEntry.Key}' changes " +
                                "one or more composite-format placeholders.");
                            continue;
                        }

                        preview.Changes.Add(
                            new LocalizationTranslationChange
                            {
                                Key = sourceEntry.Key,
                                SourceValue = sourceEntry.Value,
                                TargetLocale = targetLocale,
                                TranslatedValue = translated
                            });
                    }
                }
            }

            return preview;
        }

        private static List<List<LocalizationEditorEntry>> CreateBatches(
            List<LocalizationEditorEntry> entries)
        {
            List<List<LocalizationEditorEntry>> result =
                new List<List<LocalizationEditorEntry>>();
            List<LocalizationEditorEntry> current =
                new List<LocalizationEditorEntry>();
            int characterCount = 0;

            for (int index = 0; index < entries.Count; index++)
            {
                LocalizationEditorEntry entry = entries[index];
                int entryCharacters = entry.Value?.Length ?? 0;
                bool mustFlush = current.Count > 0 &&
                                 (current.Count >= MaximumStringsPerRequest ||
                                  characterCount + entryCharacters >
                                  RecommendedCharactersPerRequest);
                if (mustFlush)
                {
                    result.Add(current);
                    current = new List<LocalizationEditorEntry>();
                    characterCount = 0;
                }

                current.Add(entry);
                characterCount += entryCharacters;
            }

            if (current.Count > 0)
            {
                result.Add(current);
            }

            return result;
        }

        private static async Task<string[]> SendRequestAsync(
            string sourceLocale,
            string targetLocale,
            string[] values,
            string apiKey)
        {
            TranslateRequest payload = new TranslateRequest
            {
                q = values,
                source = sourceLocale,
                target = targetLocale,
                format = "text"
            };
            byte[] body = Encoding.UTF8.GetBytes(
                JsonUtility.ToJson(payload));

            using (UnityWebRequest request =
                   new UnityWebRequest(Endpoint, UnityWebRequest.kHttpVerbPOST))
            {
                request.uploadHandler = new UploadHandlerRaw(body);
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader(
                    "Content-Type",
                    "application/json; charset=utf-8");
                request.SetRequestHeader("X-Goog-Api-Key", apiKey);
                request.timeout = 30;

                UnityWebRequestAsyncOperation operation =
                    request.SendWebRequest();
                while (!operation.isDone)
                {
                    await Task.Yield();
                }

                if (request.result != UnityWebRequest.Result.Success)
                {
                    throw new InvalidOperationException(
                        $"Google Cloud Translation failed with HTTP " +
                        $"{request.responseCode}: {request.error}");
                }

                TranslateResponse response = JsonUtility.FromJson<TranslateResponse>(
                    request.downloadHandler.text);
                TranslateResult[] translated =
                    response?.data?.translations ??
                    Array.Empty<TranslateResult>();
                string[] result = new string[translated.Length];

                for (int index = 0; index < translated.Length; index++)
                {
                    result[index] = WebUtility.HtmlDecode(
                        translated[index].translatedText ?? string.Empty);
                }

                return result;
            }
        }

        private static bool HaveMatchingPlaceholders(
            string source,
            string translated)
        {
            List<string> sourcePlaceholders = GetPlaceholders(source);
            List<string> translatedPlaceholders = GetPlaceholders(translated);

            if (sourcePlaceholders.Count != translatedPlaceholders.Count)
            {
                return false;
            }

            for (int index = 0;
                 index < sourcePlaceholders.Count;
                 index++)
            {
                if (!string.Equals(
                        sourcePlaceholders[index],
                        translatedPlaceholders[index],
                        StringComparison.Ordinal))
                {
                    return false;
                }
            }

            return true;
        }

        private static List<string> GetPlaceholders(string value)
        {
            MatchCollection matches = PlaceholderPattern.Matches(
                value ?? string.Empty);
            List<string> result = new List<string>(matches.Count);
            for (int index = 0; index < matches.Count; index++)
            {
                result.Add(matches[index].Value);
            }

            result.Sort(StringComparer.Ordinal);
            return result;
        }

        [Serializable]
        private sealed class TranslateRequest
        {
            public string[] q;
            public string source;
            public string target;
            public string format;
        }

        [Serializable]
        private sealed class TranslateResponse
        {
            public TranslateData data = new TranslateData();
        }

        [Serializable]
        private sealed class TranslateData
        {
            public TranslateResult[] translations =
                Array.Empty<TranslateResult>();
        }

        [Serializable]
        private sealed class TranslateResult
        {
            public string translatedText = string.Empty;
        }
    }
}
