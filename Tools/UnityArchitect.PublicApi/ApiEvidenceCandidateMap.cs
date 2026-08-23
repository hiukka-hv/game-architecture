using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace UnityArchitect.Tools.PublicApi
{
    internal static class ApiEvidenceCandidateMap
    {
        private const int SchemaVersion = 1;
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            AllowTrailingCommas = false,
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            ReadCommentHandling = JsonCommentHandling.Disallow,
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        public static ExecutionResult Execute(
            string projectRootValue,
            string scopePathValue,
            string inventoryPathValue,
            string outputPathValue,
            bool check)
        {
            string projectRoot = Path.GetFullPath(projectRootValue);
            string scopePath = ResolveWithinProject(projectRoot, scopePathValue);
            string inventoryPath = ResolveWithinProject(projectRoot, inventoryPathValue);
            string outputPath = ResolveWithinProject(projectRoot, outputPathValue);
            PublicApiInventory.InventoryScope scope = ReadJson<PublicApiInventory.InventoryScope>(
                scopePath);
            PublicApiInventory.InventorySnapshot inventory =
                ReadJson<PublicApiInventory.InventorySnapshot>(inventoryPath);
            ValidateInventory(inventory);

            CompiledApiReferenceScanner.ReferenceIndex index =
                CompiledApiReferenceScanner.CreateIndex(inventory.Apis);
            List<EvidenceAssembly> evidenceAssemblies = DiscoverEvidenceAssemblies(
                projectRoot,
                scope,
                inventory);
            Dictionary<string, List<ReferenceCandidate>> references = ScanReferences(
                evidenceAssemblies,
                index);
            List<ApiCandidate> candidates = BuildCandidates(inventory, references);
            ValidateCandidateCoverage(inventory, candidates);

            string evidenceSourceFingerprint = BuildEvidenceSourceFingerprint(
                projectRoot,
                evidenceAssemblies);
            string candidateMapFingerprint = PublicApiInventory.Sha256(
                string.Join(
                    '\n',
                    candidates.Select(BuildCandidateIdentity)));
            CandidateMap snapshot = BuildSnapshot(
                inventory,
                evidenceAssemblies,
                candidates,
                evidenceSourceFingerprint,
                candidateMapFingerprint);
            string summary = string.Create(
                CultureInfo.InvariantCulture,
                $"apis={snapshot.Summary.ApiEntries} " +
                $"fresh={snapshot.Summary.FreshReferenceCandidates} " +
                $"stale={snapshot.Summary.StaleReferenceCandidates} " +
                $"passive={snapshot.Summary.PassiveOwningContractReview} " +
                $"providerPending={snapshot.Summary.ProviderPending} " +
                $"missing={snapshot.Summary.Missing} " +
                $"mapFingerprint={snapshot.CandidateMapFingerprint}");

            if (check)
            {
                if (!File.Exists(outputPath))
                {
                    return new ExecutionResult(false, $"evidence-map-missing {summary}");
                }

                CandidateMap existing = ReadJson<CandidateMap>(outputPath);
                bool current = existing.SchemaVersion == snapshot.SchemaVersion &&
                    existing.InventoryApiSurfaceFingerprint ==
                    snapshot.InventoryApiSurfaceFingerprint &&
                    existing.EvidenceSourceFingerprint == snapshot.EvidenceSourceFingerprint &&
                    existing.CandidateMapFingerprint == snapshot.CandidateMapFingerprint;
                return new ExecutionResult(
                    current,
                    current ? $"evidence-map-current {summary}" :
                        $"evidence-map-stale {summary}");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
            string json = JsonSerializer.Serialize(snapshot, JsonOptions)
                .Replace("\r\n", "\n", StringComparison.Ordinal) + "\n";
            File.WriteAllText(outputPath, json, new UTF8Encoding(false));
            return new ExecutionResult(true, $"evidence-map-written {summary}");
        }

        private static List<EvidenceAssembly> DiscoverEvidenceAssemblies(
            string projectRoot,
            PublicApiInventory.InventoryScope scope,
            PublicApiInventory.InventorySnapshot inventory)
        {
            Dictionary<string, PublicApiInventory.AssemblyRecord> productAssemblies =
                inventory.Assemblies.ToDictionary(item => item.Name, StringComparer.Ordinal);
            List<string> asmdefPaths = scope.IncludeRoots
                .Select(root => ResolveWithinProject(projectRoot, root))
                .SelectMany(
                    root => Directory.EnumerateFiles(root, "*.asmdef", SearchOption.AllDirectories))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToList();
            HashSet<string> asmdefDirectories = asmdefPaths
                .Select(path => Path.GetDirectoryName(path)!)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            List<EvidenceAssembly> result = new();
            foreach (string asmdefPath in asmdefPaths)
            {
                EvidenceAsmdefData asmdef = ReadJson<EvidenceAsmdefData>(asmdefPath);
                bool isTest = asmdef.OptionalUnityReferences.Contains(
                    "TestAssemblies",
                    StringComparer.Ordinal) ||
                    asmdef.References.Any(
                        item => item is "UnityEngine.TestRunner" or "UnityEditor.TestRunner") ||
                    asmdef.PrecompiledReferences.Contains(
                        "nunit.framework.dll",
                        StringComparer.OrdinalIgnoreCase) ||
                    ToProjectPath(projectRoot, asmdefPath)
                        .Split('/')
                        .Contains("Tests", StringComparer.OrdinalIgnoreCase);
                bool isConsumer = productAssemblies.TryGetValue(
                    asmdef.Name,
                    out PublicApiInventory.AssemblyRecord? product) &&
                    product.OwnerKind == "application-shell";
                if (!isTest && !isConsumer)
                {
                    continue;
                }

                string assemblyDirectory = Path.GetDirectoryName(asmdefPath)!;
                List<string> sourcePaths = Directory
                    .EnumerateFiles(assemblyDirectory, "*.cs", SearchOption.AllDirectories)
                    .Where(
                        path => BelongsToAssembly(
                            path,
                            assemblyDirectory,
                            asmdefDirectories))
                    .Order(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                string compiledPath = Path.Combine(
                    projectRoot,
                    "Library",
                    "ScriptAssemblies",
                    asmdef.Name + ".dll");
                DateTime latestSourceWrite = sourcePaths
                    .Append(asmdefPath)
                    .Select(File.GetLastWriteTimeUtc)
                    .DefaultIfEmpty(DateTime.MinValue)
                    .Max();
                string freshness = !File.Exists(compiledPath)
                    ? "missing"
                    : File.GetLastWriteTimeUtc(compiledPath) >= latestSourceWrite
                        ? "fresh"
                        : "stale";
                result.Add(
                    new EvidenceAssembly
                    {
                        Name = asmdef.Name,
                        Kind = isTest ? "test" : "consumer",
                        AsmdefPath = ToProjectPath(projectRoot, asmdefPath),
                        SourcePaths = sourcePaths,
                        CompiledPath = File.Exists(compiledPath) ? compiledPath : null,
                        Freshness = freshness,
                    });
            }

            return result
                .OrderBy(item => item.Kind, StringComparer.Ordinal)
                .ThenBy(item => item.Name, StringComparer.Ordinal)
                .ToList();
        }

        private static Dictionary<string, List<ReferenceCandidate>> ScanReferences(
            IReadOnlyCollection<EvidenceAssembly> assemblies,
            CompiledApiReferenceScanner.ReferenceIndex index)
        {
            Dictionary<string, List<ReferenceCandidate>> result = new(StringComparer.Ordinal);
            foreach (EvidenceAssembly assembly in assemblies)
            {
                if (assembly.CompiledPath == null)
                {
                    continue;
                }

                IReadOnlyCollection<string> apiIds = CompiledApiReferenceScanner.Scan(
                    assembly.CompiledPath,
                    index);
                assembly.ReferencedApiCount = apiIds.Count;
                foreach (string apiId in apiIds)
                {
                    if (!result.TryGetValue(apiId, out List<ReferenceCandidate>? candidates))
                    {
                        candidates = new List<ReferenceCandidate>();
                        result.Add(apiId, candidates);
                    }

                    candidates.Add(
                        new ReferenceCandidate
                        {
                            Kind = assembly.Kind,
                            Assembly = assembly.Name,
                            AsmdefPath = assembly.AsmdefPath,
                            Freshness = assembly.Freshness,
                        });
                }
            }

            return result;
        }

        private static List<ApiCandidate> BuildCandidates(
            PublicApiInventory.InventorySnapshot inventory,
            IReadOnlyDictionary<string, List<ReferenceCandidate>> references)
        {
            Dictionary<string, string> typeApiIds = inventory.Apis
                .Where(item => item.Kind == "type")
                .ToDictionary(
                    item => item.Assembly + "|" + item.Type,
                    item => item.Id,
                    StringComparer.Ordinal);
            List<ApiCandidate> result = new();
            foreach (PublicApiInventory.ApiEntry api in inventory.Apis)
            {
                List<ReferenceCandidate> direct = references.TryGetValue(
                    api.Id,
                    out List<ReferenceCandidate>? items)
                    ? items.OrderBy(item => item.Kind, StringComparer.Ordinal)
                        .ThenBy(item => item.Assembly, StringComparer.Ordinal)
                        .ToList()
                    : new List<ReferenceCandidate>();
                bool passive = api.Kind is "field" or "property" or "enum-value";
                List<ReferenceCandidate> owningTypeReferences = new();
                if (passive && typeApiIds.TryGetValue(
                    api.Assembly + "|" + api.Type,
                    out string? typeApiId) &&
                    references.TryGetValue(typeApiId, out List<ReferenceCandidate>? typeItems))
                {
                    owningTypeReferences = typeItems
                        .OrderBy(item => item.Kind, StringComparer.Ordinal)
                        .ThenBy(item => item.Assembly, StringComparer.Ordinal)
                        .ToList();
                }

                bool hasFresh = direct.Any(item => item.Freshness == "fresh");
                bool hasStale = direct.Any(item => item.Freshness == "stale");
                bool hasFreshOwningType = owningTypeReferences.Any(
                    item => item.Freshness == "fresh");
                bool hasStaleOwningType = owningTypeReferences.Any(
                    item => item.Freshness == "stale");
                bool providerPending = api.SourceMode == "source-fallback" ||
                    api.OwnerKind == "provider-integration";
                string readiness = hasFresh
                    ? "fresh-reference-candidate"
                    : hasStale
                        ? "stale-reference-candidate"
                        : providerPending
                            ? "provider-pending"
                            : hasFreshOwningType
                                ? "passive-owning-contract-review"
                                : hasStaleOwningType
                                    ? "stale-passive-owning-contract-review"
                                    : "missing";
                result.Add(
                    new ApiCandidate
                    {
                        Id = api.Id,
                        Assembly = api.Assembly,
                        OwnerKind = api.OwnerKind,
                        PrimaryOwner = api.PrimaryOwner,
                        Owners = api.Owners,
                        Campaign = api.Campaign,
                        Type = api.Type,
                        Kind = api.Kind,
                        Signature = api.Signature,
                        SourceMode = api.SourceMode,
                        Readiness = readiness,
                        SemanticDecision = "unreviewed",
                        RequiresExternalOrDeviceReview = providerPending,
                        References = direct,
                        OwningTypeReferences = direct.Count == 0 && passive
                            ? owningTypeReferences
                            : new List<ReferenceCandidate>(),
                    });
            }

            return result
                .OrderBy(item => item.Assembly, StringComparer.Ordinal)
                .ThenBy(item => item.Type, StringComparer.Ordinal)
                .ThenBy(item => item.Kind, StringComparer.Ordinal)
                .ThenBy(item => item.Signature, StringComparer.Ordinal)
                .ToList();
        }

        private static CandidateMap BuildSnapshot(
            PublicApiInventory.InventorySnapshot inventory,
            IReadOnlyCollection<EvidenceAssembly> evidenceAssemblies,
            List<ApiCandidate> candidates,
            string evidenceSourceFingerprint,
            string candidateMapFingerprint)
        {
            List<EvidenceAssemblyRecord> assemblyRecords = evidenceAssemblies
                .Select(
                    item => new EvidenceAssemblyRecord
                    {
                        Name = item.Name,
                        Kind = item.Kind,
                        AsmdefPath = item.AsmdefPath,
                        Freshness = item.Freshness,
                        ReferencedApiCount = item.ReferencedApiCount,
                    })
                .ToList();
            List<OwnerCandidateSummary> owners = candidates
                .SelectMany(item => item.Owners.Select(owner => (owner, item)))
                .GroupBy(item => item.owner, StringComparer.Ordinal)
                .Select(
                    group => new OwnerCandidateSummary
                    {
                        Owner = group.Key,
                        Campaign = group.Min(item => item.item.Campaign),
                        ApiEntries = group.Count(),
                        FreshReferenceCandidates = group.Count(
                            item => item.item.Readiness == "fresh-reference-candidate"),
                        StaleReferenceCandidates = group.Count(
                            item => item.item.Readiness == "stale-reference-candidate" ||
                                item.item.Readiness == "stale-passive-owning-contract-review"),
                        PassiveOwningContractReview = group.Count(
                            item => item.item.Readiness == "passive-owning-contract-review"),
                        ProviderPending = group.Count(
                            item => item.item.Readiness == "provider-pending"),
                        Missing = group.Count(item => item.item.Readiness == "missing"),
                    })
                .OrderBy(item => item.Owner, StringComparer.Ordinal)
                .ToList();
            return new CandidateMap
            {
                SchemaVersion = SchemaVersion,
                GeneratedAtUtc = inventory.GeneratedAtUtc,
                InventoryApiSurfaceFingerprint = inventory.ApiSurfaceFingerprint,
                InventorySourceFingerprint = inventory.SourceFingerprint,
                EvidenceSourceFingerprint = evidenceSourceFingerprint,
                CandidateMapFingerprint = candidateMapFingerprint,
                SemanticPolicy = "references-are-candidates-not-behavioral-proof",
                Summary = new CandidateSummary
                {
                    ApiEntries = candidates.Count,
                    EvidenceAssemblies = assemblyRecords.Count,
                    FreshEvidenceAssemblies = assemblyRecords.Count(
                        item => item.Freshness == "fresh"),
                    StaleEvidenceAssemblies = assemblyRecords.Count(
                        item => item.Freshness == "stale"),
                    MissingEvidenceAssemblies = assemblyRecords.Count(
                        item => item.Freshness == "missing"),
                    FreshReferenceCandidates = candidates.Count(
                        item => item.Readiness == "fresh-reference-candidate"),
                    StaleReferenceCandidates = candidates.Count(
                        item => item.Readiness == "stale-reference-candidate" ||
                            item.Readiness == "stale-passive-owning-contract-review"),
                    PassiveOwningContractReview = candidates.Count(
                        item => item.Readiness == "passive-owning-contract-review"),
                    ProviderPending = candidates.Count(
                        item => item.Readiness == "provider-pending"),
                    Missing = candidates.Count(item => item.Readiness == "missing"),
                    SemanticDecisions = candidates.Count(
                        item => item.SemanticDecision != "unreviewed"),
                    NotApplicableDecisions = candidates.Count(
                        item => item.SemanticDecision == "not-applicable"),
                    VerifiedDecisions = candidates.Count(
                        item => item.SemanticDecision == "verified"),
                },
                Owners = owners,
                EvidenceAssemblies = assemblyRecords,
                Apis = candidates,
            };
        }

        private static void ValidateInventory(PublicApiInventory.InventorySnapshot inventory)
        {
            if (inventory.SchemaVersion != 1 || inventory.Apis.Count == 0)
            {
                throw new InvalidDataException("Public API inventory is missing or unsupported.");
            }

            List<string> duplicateIds = inventory.Apis
                .GroupBy(item => item.Id, StringComparer.Ordinal)
                .Where(group => group.Count() != 1)
                .Select(group => group.Key)
                .ToList();
            if (duplicateIds.Count > 0)
            {
                throw new InvalidDataException(
                    "Public API inventory contains duplicate IDs: " +
                    string.Join(", ", duplicateIds) + ".");
            }
        }

        private static void ValidateCandidateCoverage(
            PublicApiInventory.InventorySnapshot inventory,
            IReadOnlyCollection<ApiCandidate> candidates)
        {
            HashSet<string> inventoryIds = inventory.Apis
                .Select(item => item.Id)
                .ToHashSet(StringComparer.Ordinal);
            HashSet<string> candidateIds = candidates
                .Select(item => item.Id)
                .ToHashSet(StringComparer.Ordinal);
            if (candidateIds.Count != candidates.Count ||
                !inventoryIds.SetEquals(candidateIds))
            {
                throw new InvalidDataException(
                    "Evidence candidate map does not cover every inventory API exactly once.");
            }

            if (candidates.Any(item => item.SemanticDecision != "unreviewed"))
            {
                throw new InvalidDataException(
                    "Automatic evidence mapping cannot assign semantic decisions.");
            }
        }

        private static string BuildEvidenceSourceFingerprint(
            string projectRoot,
            IReadOnlyCollection<EvidenceAssembly> assemblies)
        {
            StringBuilder canonical = new();
            foreach (EvidenceAssembly assembly in assemblies)
            {
                canonical.Append(assembly.Kind).Append('|')
                    .Append(assembly.Name).Append('|')
                    .Append(assembly.AsmdefPath).Append('|')
                    .Append(assembly.Freshness).Append('\n');
                IEnumerable<string> paths = assembly.SourcePaths
                    .Append(ResolveWithinProject(projectRoot, assembly.AsmdefPath));
                foreach (string path in paths.Order(StringComparer.OrdinalIgnoreCase))
                {
                    canonical.Append(ToProjectPath(projectRoot, path)).Append('|')
                        .Append(HashFile(path)).Append('\n');
                }

                if (assembly.CompiledPath != null)
                {
                    canonical.Append("compiled|")
                        .Append(HashFile(assembly.CompiledPath)).Append('\n');
                }
            }

            return PublicApiInventory.Sha256(canonical.ToString());
        }

        private static string BuildCandidateIdentity(ApiCandidate candidate)
        {
            string references = string.Join(
                ',',
                candidate.References.Select(
                    item => $"{item.Kind}|{item.Assembly}|{item.Freshness}"));
            string owning = string.Join(
                ',',
                candidate.OwningTypeReferences.Select(
                    item => $"{item.Kind}|{item.Assembly}|{item.Freshness}"));
            return $"{candidate.Id}|{candidate.Readiness}|{candidate.SemanticDecision}|" +
                $"{candidate.RequiresExternalOrDeviceReview}|{references}|{owning}";
        }

        private static bool BelongsToAssembly(
            string sourcePath,
            string assemblyDirectory,
            IReadOnlyCollection<string> asmdefDirectories)
        {
            string sourceDirectory = Path.GetDirectoryName(sourcePath)!;
            string? closest = asmdefDirectories
                .Where(directory => IsWithin(sourceDirectory, directory))
                .OrderByDescending(directory => directory.Length)
                .FirstOrDefault();
            return string.Equals(
                closest,
                assemblyDirectory,
                StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsWithin(string path, string root)
        {
            string relative = Path.GetRelativePath(root, path);
            return relative == "." ||
                !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) &&
                relative != ".." &&
                !Path.IsPathRooted(relative);
        }

        private static string ResolveWithinProject(string projectRoot, string value)
        {
            string path = Path.GetFullPath(
                Path.IsPathRooted(value) ? value : Path.Combine(projectRoot, value));
            if (!IsWithin(path, projectRoot))
            {
                throw new InvalidDataException($"Path is outside the project: {value}.");
            }

            return path;
        }

        private static string ToProjectPath(string projectRoot, string path)
        {
            return Path.GetRelativePath(projectRoot, path).Replace('\\', '/');
        }

        private static string HashFile(string path)
        {
            return Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
        }

        private static T ReadJson<T>(string path)
        {
            try
            {
                return JsonSerializer.Deserialize<T>(File.ReadAllText(path), JsonOptions) ??
                    throw new InvalidDataException($"JSON is empty: {path}.");
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException($"Invalid JSON in {path}: {exception.Message}");
            }
        }

        internal sealed record ExecutionResult(bool IsCurrent, string Summary);

        private sealed class EvidenceAssembly
        {
            public string Name { get; init; } = string.Empty;

            public string Kind { get; init; } = string.Empty;

            public string AsmdefPath { get; init; } = string.Empty;

            public List<string> SourcePaths { get; init; } = new();

            public string? CompiledPath { get; init; }

            public string Freshness { get; init; } = string.Empty;

            public int ReferencedApiCount { get; set; }
        }

        private sealed class EvidenceAsmdefData
        {
            public string Name { get; init; } = string.Empty;

            public List<string> References { get; init; } = new();

            public List<string> OptionalUnityReferences { get; init; } = new();

            public List<string> PrecompiledReferences { get; init; } = new();
        }

        private sealed class CandidateMap
        {
            public int SchemaVersion { get; init; }

            public string GeneratedAtUtc { get; init; } = string.Empty;

            public string InventoryApiSurfaceFingerprint { get; init; } = string.Empty;

            public string InventorySourceFingerprint { get; init; } = string.Empty;

            public string EvidenceSourceFingerprint { get; init; } = string.Empty;

            public string CandidateMapFingerprint { get; init; } = string.Empty;

            public string SemanticPolicy { get; init; } = string.Empty;

            public CandidateSummary Summary { get; init; } = new();

            public List<OwnerCandidateSummary> Owners { get; init; } = new();

            public List<EvidenceAssemblyRecord> EvidenceAssemblies { get; init; } = new();

            public List<ApiCandidate> Apis { get; init; } = new();
        }

        private sealed class CandidateSummary
        {
            public int ApiEntries { get; init; }

            public int EvidenceAssemblies { get; init; }

            public int FreshEvidenceAssemblies { get; init; }

            public int StaleEvidenceAssemblies { get; init; }

            public int MissingEvidenceAssemblies { get; init; }

            public int FreshReferenceCandidates { get; init; }

            public int StaleReferenceCandidates { get; init; }

            public int PassiveOwningContractReview { get; init; }

            public int ProviderPending { get; init; }

            public int Missing { get; init; }

            public int SemanticDecisions { get; init; }

            public int NotApplicableDecisions { get; init; }

            public int VerifiedDecisions { get; init; }
        }

        private sealed class OwnerCandidateSummary
        {
            public string Owner { get; init; } = string.Empty;

            public int Campaign { get; init; }

            public int ApiEntries { get; init; }

            public int FreshReferenceCandidates { get; init; }

            public int StaleReferenceCandidates { get; init; }

            public int PassiveOwningContractReview { get; init; }

            public int ProviderPending { get; init; }

            public int Missing { get; init; }
        }

        private sealed class EvidenceAssemblyRecord
        {
            public string Name { get; init; } = string.Empty;

            public string Kind { get; init; } = string.Empty;

            public string AsmdefPath { get; init; } = string.Empty;

            public string Freshness { get; init; } = string.Empty;

            public int ReferencedApiCount { get; init; }
        }

        private sealed class ApiCandidate
        {
            public string Id { get; init; } = string.Empty;

            public string Assembly { get; init; } = string.Empty;

            public string OwnerKind { get; init; } = string.Empty;

            public string PrimaryOwner { get; init; } = string.Empty;

            public List<string> Owners { get; init; } = new();

            public int Campaign { get; init; }

            public string Type { get; init; } = string.Empty;

            public string Kind { get; init; } = string.Empty;

            public string Signature { get; init; } = string.Empty;

            public string SourceMode { get; init; } = string.Empty;

            public string Readiness { get; init; } = string.Empty;

            public string SemanticDecision { get; init; } = string.Empty;

            public bool RequiresExternalOrDeviceReview { get; init; }

            public List<ReferenceCandidate> References { get; init; } = new();

            public List<ReferenceCandidate> OwningTypeReferences { get; init; } = new();
        }

        private sealed class ReferenceCandidate
        {
            public string Kind { get; init; } = string.Empty;

            public string Assembly { get; init; } = string.Empty;

            public string AsmdefPath { get; init; } = string.Empty;

            public string Freshness { get; init; } = string.Empty;
        }
    }
}
