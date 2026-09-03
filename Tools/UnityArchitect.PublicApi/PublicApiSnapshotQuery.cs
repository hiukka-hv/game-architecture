using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace UnityArchitect.Tools.PublicApi
{
    internal static class PublicApiSnapshotQuery
    {
        public const int DefaultLimit = 25;
        public const int MaximumLimit = 100;

        private const int ReferenceLimit = 20;

        public static string Execute(
            string projectRoot,
            string inventoryPath,
            string evidencePath,
            Request request)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (!request.HasSelector)
            {
                throw new ArgumentException("A query selector is required.", nameof(request));
            }

            string resolvedInventoryPath = ResolvePath(projectRoot, inventoryPath);
            string resolvedEvidencePath = ResolvePath(projectRoot, evidencePath);
            using JsonDocument inventory = ReadDocument(resolvedInventoryPath, "inventory");
            using JsonDocument evidence = ReadDocument(resolvedEvidencePath, "evidence");

            JsonElement inventoryRoot = inventory.RootElement;
            JsonElement evidenceRoot = evidence.RootElement;
            string apiSurfaceFingerprint = GetRequiredString(
                inventoryRoot,
                "apiSurfaceFingerprint",
                "inventory");
            string inventoryEvidenceFingerprint = GetRequiredString(
                evidenceRoot,
                "inventoryApiSurfaceFingerprint",
                "evidence");
            if (!string.Equals(
                    apiSurfaceFingerprint,
                    inventoryEvidenceFingerprint,
                    StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    "Inventory and evidence API-surface fingerprints do not match.");
            }

            string sourceFingerprint = GetRequiredString(
                inventoryRoot,
                "sourceFingerprint",
                "inventory");
            string evidenceInventorySourceFingerprint = GetRequiredString(
                evidenceRoot,
                "inventorySourceFingerprint",
                "evidence");
            if (!string.Equals(
                    sourceFingerprint,
                    evidenceInventorySourceFingerprint,
                    StringComparison.Ordinal))
            {
                throw new InvalidDataException(
                    "Inventory and evidence source fingerprints do not match.");
            }

            Dictionary<string, JsonElement> evidenceById = IndexEvidence(evidenceRoot);
            JsonElement inventoryApis = GetRequiredArray(inventoryRoot, "apis", "inventory");
            List<Dictionary<string, object?>> results = new List<Dictionary<string, object?>>();
            int matchedCount = 0;
            foreach (JsonElement api in inventoryApis.EnumerateArray())
            {
                string id = GetRequiredString(api, "id", "inventory API");
                evidenceById.TryGetValue(id, out JsonElement apiEvidence);
                if (!Matches(api, apiEvidence, request))
                {
                    continue;
                }

                matchedCount++;
                if (results.Count < request.Limit)
                {
                    results.Add(ProjectApi(api, apiEvidence));
                }
            }

            object response = new
            {
                schemaVersion = 1,
                query = new
                {
                    id = request.Id,
                    owner = request.Owner,
                    assembly = request.Assembly,
                    type = request.Type,
                    member = request.Member,
                    readiness = request.Readiness,
                    limit = request.Limit,
                },
                snapshot = new
                {
                    apiSurfaceFingerprint,
                    sourceFingerprint,
                    candidateMapFingerprint = GetOptionalString(
                        evidenceRoot,
                        "candidateMapFingerprint"),
                    evidenceSourceFingerprint = GetOptionalString(
                        evidenceRoot,
                        "evidenceSourceFingerprint"),
                },
                summary = new
                {
                    matched = matchedCount,
                    returned = results.Count,
                    truncated = matchedCount > results.Count,
                },
                apis = results,
            };
            return JsonSerializer.Serialize(
                response,
                new JsonSerializerOptions { WriteIndented = true });
        }

        private static string ResolvePath(string projectRoot, string path)
        {
            if (string.IsNullOrWhiteSpace(projectRoot))
            {
                throw new ArgumentException("Project root is required.", nameof(projectRoot));
            }

            if (string.IsNullOrWhiteSpace(path))
            {
                throw new ArgumentException("Snapshot path is required.", nameof(path));
            }

            return Path.GetFullPath(
                Path.IsPathRooted(path) ? path : Path.Combine(projectRoot, path));
        }

        private static JsonDocument ReadDocument(string path, string label)
        {
            if (!File.Exists(path))
            {
                throw new InvalidDataException($"The {label} snapshot does not exist: {path}");
            }

            try
            {
                return JsonDocument.Parse(File.ReadAllBytes(path));
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException(
                    $"The {label} snapshot is not valid JSON: {path}",
                    exception);
            }
        }

        private static Dictionary<string, JsonElement> IndexEvidence(JsonElement root)
        {
            JsonElement apis = GetRequiredArray(root, "apis", "evidence");
            Dictionary<string, JsonElement> result =
                new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            foreach (JsonElement api in apis.EnumerateArray())
            {
                string id = GetRequiredString(api, "id", "evidence API");
                if (!result.TryAdd(id, api.Clone()))
                {
                    throw new InvalidDataException(
                        $"The evidence snapshot contains duplicate API id '{id}'.");
                }
            }

            return result;
        }

        private static bool Matches(
            JsonElement api,
            JsonElement evidence,
            Request request)
        {
            if (!MatchesExact(api, "id", request.Id) ||
                !MatchesOwner(api, request.Owner) ||
                !MatchesExact(api, "assembly", request.Assembly) ||
                !MatchesContains(api, "type", request.Type) ||
                !MatchesContains(api, "signature", request.Member))
            {
                return false;
            }

            return request.Readiness == null ||
                (evidence.ValueKind == JsonValueKind.Object &&
                 MatchesExact(evidence, "readiness", request.Readiness));
        }

        private static bool MatchesOwner(JsonElement api, string? expected)
        {
            if (expected == null)
            {
                return true;
            }

            if (MatchesExact(api, "primaryOwner", expected))
            {
                return true;
            }

            if (!api.TryGetProperty("owners", out JsonElement owners) ||
                owners.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            foreach (JsonElement owner in owners.EnumerateArray())
            {
                if (owner.ValueKind == JsonValueKind.String &&
                    string.Equals(owner.GetString(), expected, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool MatchesExact(
            JsonElement element,
            string propertyName,
            string? expected)
        {
            if (expected == null)
            {
                return true;
            }

            return element.TryGetProperty(propertyName, out JsonElement value) &&
                value.ValueKind == JsonValueKind.String &&
                string.Equals(value.GetString(), expected, StringComparison.OrdinalIgnoreCase);
        }

        private static bool MatchesContains(
            JsonElement element,
            string propertyName,
            string? expected)
        {
            if (expected == null)
            {
                return true;
            }

            return element.TryGetProperty(propertyName, out JsonElement value) &&
                value.ValueKind == JsonValueKind.String &&
                value.GetString()!.Contains(expected, StringComparison.OrdinalIgnoreCase);
        }

        private static Dictionary<string, object?> ProjectApi(
            JsonElement api,
            JsonElement evidence)
        {
            Dictionary<string, object?> result = new Dictionary<string, object?>
            {
                ["id"] = GetOptionalString(api, "id"),
                ["assembly"] = GetOptionalString(api, "assembly"),
                ["ownerKind"] = GetOptionalString(api, "ownerKind"),
                ["primaryOwner"] = GetOptionalString(api, "primaryOwner"),
                ["owners"] = GetStringArray(api, "owners"),
                ["campaign"] = GetOptionalInt32(api, "campaign"),
                ["type"] = GetOptionalString(api, "type"),
                ["kind"] = GetOptionalString(api, "kind"),
                ["visibility"] = GetOptionalString(api, "visibility"),
                ["signature"] = GetOptionalString(api, "signature"),
                ["sourceMode"] = GetOptionalString(api, "sourceMode"),
                ["sourcePath"] = GetOptionalString(api, "sourcePath"),
                ["evidence"] = evidence.ValueKind == JsonValueKind.Object
                    ? ProjectEvidence(evidence)
                    : null,
            };
            return result;
        }

        private static Dictionary<string, object?> ProjectEvidence(JsonElement evidence)
        {
            List<JsonElement> references = GetBoundedArray(
                evidence,
                "references",
                out int referenceCount);
            List<JsonElement> owningTypeReferences = GetBoundedArray(
                evidence,
                "owningTypeReferences",
                out int owningTypeReferenceCount);
            return new Dictionary<string, object?>
            {
                ["readiness"] = GetOptionalString(evidence, "readiness"),
                ["semanticDecision"] = GetOptionalString(evidence, "semanticDecision"),
                ["requiresExternalOrDeviceReview"] = GetOptionalBoolean(
                    evidence,
                    "requiresExternalOrDeviceReview"),
                ["referenceCount"] = referenceCount,
                ["referencesTruncated"] = referenceCount > references.Count,
                ["references"] = references,
                ["owningTypeReferenceCount"] = owningTypeReferenceCount,
                ["owningTypeReferencesTruncated"] =
                    owningTypeReferenceCount > owningTypeReferences.Count,
                ["owningTypeReferences"] = owningTypeReferences,
            };
        }

        private static List<JsonElement> GetBoundedArray(
            JsonElement element,
            string propertyName,
            out int totalCount)
        {
            List<JsonElement> result = new List<JsonElement>();
            totalCount = 0;
            if (!element.TryGetProperty(propertyName, out JsonElement values) ||
                values.ValueKind != JsonValueKind.Array)
            {
                return result;
            }

            foreach (JsonElement value in values.EnumerateArray())
            {
                totalCount++;
                if (result.Count < ReferenceLimit)
                {
                    result.Add(value.Clone());
                }
            }

            return result;
        }

        private static List<string> GetStringArray(
            JsonElement element,
            string propertyName)
        {
            List<string> result = new List<string>();
            if (!element.TryGetProperty(propertyName, out JsonElement values) ||
                values.ValueKind != JsonValueKind.Array)
            {
                return result;
            }

            foreach (JsonElement value in values.EnumerateArray())
            {
                if (value.ValueKind == JsonValueKind.String)
                {
                    result.Add(value.GetString()!);
                }
            }

            return result;
        }

        private static JsonElement GetRequiredArray(
            JsonElement element,
            string propertyName,
            string label)
        {
            if (!element.TryGetProperty(propertyName, out JsonElement value) ||
                value.ValueKind != JsonValueKind.Array)
            {
                throw new InvalidDataException(
                    $"The {label} snapshot requires an array property '{propertyName}'.");
            }

            return value;
        }

        private static string GetRequiredString(
            JsonElement element,
            string propertyName,
            string label)
        {
            string? value = GetOptionalString(element, propertyName);
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new InvalidDataException(
                    $"The {label} requires a string property '{propertyName}'.");
            }

            return value;
        }

        private static string? GetOptionalString(
            JsonElement element,
            string propertyName)
        {
            return element.TryGetProperty(propertyName, out JsonElement value) &&
                value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
        }

        private static int? GetOptionalInt32(
            JsonElement element,
            string propertyName)
        {
            return element.TryGetProperty(propertyName, out JsonElement value) &&
                value.TryGetInt32(out int result)
                ? result
                : null;
        }

        private static bool? GetOptionalBoolean(
            JsonElement element,
            string propertyName)
        {
            if (!element.TryGetProperty(propertyName, out JsonElement value) ||
                (value.ValueKind != JsonValueKind.True &&
                 value.ValueKind != JsonValueKind.False))
            {
                return null;
            }

            return value.GetBoolean();
        }

        internal sealed class Request
        {
            public Request(
                string? id,
                string? owner,
                string? assembly,
                string? type,
                string? member,
                string? readiness,
                int limit)
            {
                Id = Normalize(id);
                Owner = Normalize(owner);
                Assembly = Normalize(assembly);
                Type = Normalize(type);
                Member = Normalize(member);
                Readiness = Normalize(readiness);
                if (limit < 1 || limit > MaximumLimit)
                {
                    throw new ArgumentOutOfRangeException(
                        nameof(limit),
                        $"Limit must be between 1 and {MaximumLimit}.");
                }

                Limit = limit;
            }

            public string? Id { get; }

            public string? Owner { get; }

            public string? Assembly { get; }

            public string? Type { get; }

            public string? Member { get; }

            public string? Readiness { get; }

            public int Limit { get; }

            public bool HasSelector =>
                Id != null ||
                Owner != null ||
                Assembly != null ||
                Type != null ||
                Member != null ||
                Readiness != null;

            private static string? Normalize(string? value)
            {
                return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            }
        }
    }
}
