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
    internal static class PublicApiInventory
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
            string outputPathValue,
            bool check)
        {
            string projectRoot = Path.GetFullPath(projectRootValue);
            RequireProjectRoot(projectRoot);
            string scopePath = ResolveWithinProject(projectRoot, scopePathValue);
            string outputPath = ResolveWithinProject(projectRoot, outputPathValue);
            InventoryScope scope = ReadJson<InventoryScope>(scopePath);
            ValidateScope(scope);

            List<AssemblyInput> assemblies = DiscoverAssemblies(projectRoot, scope);
            ValidateAssemblyScope(assemblies, scope);
        Dictionary<string, string> typeSources = ReadTypeSources(projectRoot);
        string projectFingerprint = ReadProjectFingerprint(projectRoot);
        string manifestGeneratedAtUtc = ReadManifestGeneratedAt(projectRoot);
        ValidateManifestFreshness(projectRoot, assemblies);

            List<ApiEntry> apiEntries = new();
            foreach (AssemblyInput assembly in assemblies)
            {
                string? compiledPath = FindCompiledAssembly(projectRoot, assembly.Name);
                DateTime latestSourceWrite = assembly.SourcePaths
                    .Append(assembly.AsmdefPath)
                    .Select(File.GetLastWriteTimeUtc)
                    .DefaultIfEmpty(DateTime.MinValue)
                    .Max();
                bool compiledIsCurrent = compiledPath != null &&
                    File.GetLastWriteTimeUtc(compiledPath) >= latestSourceWrite;

                if (compiledIsCurrent)
                {
                    assembly.SourceMode = "compiled-metadata";
                    assembly.CompiledPath = ToProjectPath(projectRoot, compiledPath!);
                    apiEntries.AddRange(
                        CompiledApiScanner.Scan(assembly, compiledPath!, typeSources));
                }
                else
                {
                    if (compiledPath == null && assembly.DefineConstraints.Count == 0)
                    {
                        throw new InvalidDataException(
                            $"Required compiled assembly is missing: {assembly.Name}.");
                    }

                    assembly.SourceMode = "source-fallback";
                    assembly.FallbackReason = compiledPath == null
                        ? "optional-assembly-not-compiled"
                        : "compiled-output-older-than-source";
                    apiEntries.AddRange(SourceApiScanner.Scan(assembly, projectRoot));
                }
            }

            apiEntries = apiEntries
                .GroupBy(entry => entry.CanonicalIdentity, StringComparer.Ordinal)
                .Select(group => group.OrderBy(entry => entry.SourcePath).First())
                .OrderBy(entry => entry.Assembly, StringComparer.Ordinal)
                .ThenBy(entry => entry.Type, StringComparer.Ordinal)
                .ThenBy(entry => entry.Kind, StringComparer.Ordinal)
                .ThenBy(entry => entry.Signature, StringComparer.Ordinal)
                .ToList();
            foreach (ApiEntry entry in apiEntries)
            {
                entry.Id = Sha256(entry.CanonicalIdentity);
            }

            string sourceFingerprint = BuildSourceFingerprint(
                projectRoot,
                assemblies,
                scopePath);
            string apiSurfaceFingerprint = Sha256(
                string.Join('\n', apiEntries.Select(entry => entry.CanonicalIdentity)));
            InventorySnapshot snapshot = BuildSnapshot(
                projectRoot,
                scope,
                assemblies,
            apiEntries,
            projectFingerprint,
            manifestGeneratedAtUtc,
            sourceFingerprint,
                apiSurfaceFingerprint);

            string summary = string.Create(
                CultureInfo.InvariantCulture,
                $"assemblies={snapshot.Summary.Assemblies} " +
                $"compiled={snapshot.Summary.CompiledAssemblies} " +
                $"sourceFallback={snapshot.Summary.SourceFallbackAssemblies} " +
                $"types={snapshot.Summary.Types} apis={snapshot.Summary.ApiEntries} " +
                $"apiSurfaceFingerprint={snapshot.ApiSurfaceFingerprint}");

            if (check)
            {
                if (!File.Exists(outputPath))
                {
                    return new ExecutionResult(false, $"snapshot-missing {summary}");
                }

                InventorySnapshot existing = ReadJson<InventorySnapshot>(outputPath);
                bool current = existing.SchemaVersion == snapshot.SchemaVersion &&
                    existing.SourceFingerprint == snapshot.SourceFingerprint &&
                    existing.ApiSurfaceFingerprint == snapshot.ApiSurfaceFingerprint &&
                    existing.ScopeFingerprint == snapshot.ScopeFingerprint;
                return new ExecutionResult(
                    current,
                    current ? $"snapshot-current {summary}" : $"snapshot-stale {summary}");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(outputPath)!);
            string json = JsonSerializer.Serialize(snapshot, JsonOptions)
                .Replace("\r\n", "\n", StringComparison.Ordinal) + "\n";
            File.WriteAllText(outputPath, json, new UTF8Encoding(false));
            return new ExecutionResult(true, $"snapshot-written {summary}");
        }

        private static InventorySnapshot BuildSnapshot(
            string projectRoot,
            InventoryScope scope,
            IReadOnlyList<AssemblyInput> assemblies,
        IReadOnlyList<ApiEntry> apiEntries,
        string projectFingerprint,
        string manifestGeneratedAtUtc,
        string sourceFingerprint,
            string apiSurfaceFingerprint)
        {
            List<AssemblyRecord> assemblyRecords = assemblies
                .Select(
                    assembly => new AssemblyRecord
                    {
                        Name = assembly.Name,
                        AsmdefPath = ToProjectPath(projectRoot, assembly.AsmdefPath),
                        OwnerKind = assembly.Ownership.Kind,
                        PrimaryOwner = assembly.Ownership.PrimaryOwner,
                        Owners = assembly.Ownership.Owners,
                        Campaign = assembly.Ownership.Campaign,
                        SourceMode = assembly.SourceMode,
                        FallbackReason = assembly.FallbackReason,
                        CompiledPath = assembly.CompiledPath,
                        SourceFingerprint = BuildAssemblySourceFingerprint(
                            projectRoot,
                            assembly),
                        TypeCount = apiEntries
                            .Count(entry => entry.Assembly == assembly.Name && entry.Kind == "type"),
                        ApiEntryCount = apiEntries.Count(entry => entry.Assembly == assembly.Name),
                    })
                .OrderBy(record => record.Name, StringComparer.Ordinal)
                .ToList();

            List<OwnerSummary> owners = assemblyRecords
                .SelectMany(record => record.Owners.Select(owner => (owner, record)))
                .GroupBy(item => item.owner, StringComparer.Ordinal)
                .Select(
                    group => new OwnerSummary
                    {
                        Owner = group.Key,
                        Campaign = group.Min(item => item.record.Campaign),
                        Assemblies = group.Select(item => item.record.Name)
                            .Distinct(StringComparer.Ordinal)
                            .Count(),
                        Types = apiEntries.Count(
                            entry => entry.Kind == "type" && entry.Owners.Contains(group.Key)),
                        ApiEntries = apiEntries.Count(entry => entry.Owners.Contains(group.Key)),
                        SourceFallbackAssemblies = group
                            .Where(item => item.record.SourceMode == "source-fallback")
                            .Select(item => item.record.Name)
                            .Distinct(StringComparer.Ordinal)
                            .Count(),
                    })
                .OrderBy(owner => owner.Owner, StringComparer.Ordinal)
                .ToList();

            return new InventorySnapshot
            {
            SchemaVersion = SchemaVersion,
            GeneratedAtUtc = manifestGeneratedAtUtc,
                ProjectFingerprint = projectFingerprint,
                ScopeFingerprint = Sha256(JsonSerializer.Serialize(scope, JsonOptions)),
                SourceFingerprint = sourceFingerprint,
                ApiSurfaceFingerprint = apiSurfaceFingerprint,
                Summary = new InventorySummary
                {
                    PrimaryModules = scope.PrimaryModules.Count,
                    Assemblies = assemblyRecords.Count,
                    CompiledAssemblies = assemblyRecords.Count(
                        record => record.SourceMode == "compiled-metadata"),
                    SourceFallbackAssemblies = assemblyRecords.Count(
                        record => record.SourceMode == "source-fallback"),
                    Types = apiEntries.Count(entry => entry.Kind == "type"),
                    ApiEntries = apiEntries.Count,
                },
                PrimaryModules = scope.PrimaryModules.Order(StringComparer.Ordinal).ToList(),
                Owners = owners,
                Assemblies = assemblyRecords,
                Apis = apiEntries.ToList(),
            };
        }

        private static List<AssemblyInput> DiscoverAssemblies(
            string projectRoot,
            InventoryScope scope)
        {
            List<string> asmdefPaths = scope.IncludeRoots
                .Select(root => ResolveWithinProject(projectRoot, root))
                .SelectMany(
                    root => Directory.EnumerateFiles(
                        root,
                        "*.asmdef",
                        SearchOption.AllDirectories))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(path => !ContainsExcludedSegment(projectRoot, path, scope))
                .Order(StringComparer.OrdinalIgnoreCase)
                .ToList();
            HashSet<string> asmdefDirectories = asmdefPaths
                .Select(path => Path.GetDirectoryName(path)!)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);

            List<AssemblyInput> assemblies = new();
            foreach (string asmdefPath in asmdefPaths)
            {
                AsmdefData asmdef = ReadJson<AsmdefData>(asmdefPath);
                if (string.IsNullOrWhiteSpace(asmdef.Name) ||
                    asmdef.OptionalUnityReferences.Contains("TestAssemblies"))
                {
                    continue;
                }

                string relativeAsmdef = ToProjectPath(projectRoot, asmdefPath);
                Ownership ownership = ResolveOwnership(relativeAsmdef, scope);
                string assemblyDirectory = Path.GetDirectoryName(asmdefPath)!;
                List<string> sourcePaths = Directory
                    .EnumerateFiles(assemblyDirectory, "*.cs", SearchOption.AllDirectories)
                    .Where(
                        path => BelongsToAssembly(
                            path,
                            assemblyDirectory,
                            asmdefDirectories))
                    .Where(path => !ContainsExcludedSegment(projectRoot, path, scope))
                    .Order(StringComparer.OrdinalIgnoreCase)
                    .ToList();
                assemblies.Add(
                    new AssemblyInput
                    {
                        Name = asmdef.Name,
                        AsmdefPath = asmdefPath,
                        SourcePaths = sourcePaths,
                        DefineConstraints = asmdef.DefineConstraints,
                        Ownership = ownership,
                    });
            }

            return assemblies.OrderBy(assembly => assembly.Name, StringComparer.Ordinal).ToList();
        }

        private static bool BelongsToAssembly(
            string sourcePath,
            string assemblyDirectory,
            IReadOnlySet<string> asmdefDirectories)
        {
            DirectoryInfo? current = new FileInfo(sourcePath).Directory;
            while (current != null)
            {
                if (asmdefDirectories.Contains(current.FullName))
                {
                    return string.Equals(
                        current.FullName,
                        assemblyDirectory,
                        StringComparison.OrdinalIgnoreCase);
                }

                current = current.Parent;
            }

            return false;
        }

        private static Ownership ResolveOwnership(
            string relativeAsmdef,
            InventoryScope scope)
        {
            string normalized = NormalizePath(relativeAsmdef);
            OwnershipOverride? configured = scope.OwnershipOverrides
                .Where(item => IsPathUnder(normalized, item.Key))
                .OrderByDescending(item => item.Key.Length)
                .Select(item => item.Value)
                .FirstOrDefault();
            if (configured != null)
            {
                return configured.ToOwnership();
            }

            const string modulePrefix = "Assets/UnityArchitect/Modules/";
            if (normalized.StartsWith(modulePrefix, StringComparison.OrdinalIgnoreCase))
            {
                string module = normalized[modulePrefix.Length..].Split('/')[0];
                if (!scope.PrimaryModules.Contains(module))
                {
                    throw new InvalidDataException(
                        $"Module '{module}' needs an explicit ownership override.");
                }

                if (!scope.ModuleCampaigns.TryGetValue(module, out int campaign))
                {
                    throw new InvalidDataException(
                        $"Module '{module}' has no campaign ownership.");
                }

                return new Ownership("module", module, new List<string> { module }, campaign);
            }

            throw new InvalidDataException(
                $"No inventory ownership rule matches {relativeAsmdef}.");
        }

        private static void ValidateAssemblyScope(
            IReadOnlyList<AssemblyInput> assemblies,
            InventoryScope scope)
        {
            if (assemblies.Count != scope.ExpectedAssemblyCount)
            {
                throw new InvalidDataException(
                    $"Inventory scope discovered {assemblies.Count} assemblies; " +
                    $"expected {scope.ExpectedAssemblyCount}. Review the scope explicitly.");
            }

            List<string> discoveredModules = assemblies
                .Where(assembly => assembly.Ownership.Kind == "module")
                .Select(assembly => assembly.Ownership.PrimaryOwner)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .ToList();
            List<string> expectedModules = scope.PrimaryModules
                .Order(StringComparer.Ordinal)
                .ToList();
            if (!discoveredModules.SequenceEqual(expectedModules, StringComparer.Ordinal))
            {
                throw new InvalidDataException(
                    "Primary module ownership differs from the approved 27-module scope.");
            }

            List<string> duplicateNames = assemblies
                .GroupBy(assembly => assembly.Name, StringComparer.Ordinal)
                .Where(group => group.Count() > 1)
                .Select(group => group.Key)
                .ToList();
            if (duplicateNames.Count > 0)
            {
                throw new InvalidDataException(
                    $"Duplicate assembly names: {string.Join(", ", duplicateNames)}.");
            }
        }

        private static void ValidateManifestFreshness(
            string projectRoot,
            IReadOnlyList<AssemblyInput> assemblies)
        {
            string manifestPath = Path.Combine(
                projectRoot,
                "Library",
                "UnityArchitect",
                "Architecture",
                "manifest.json");
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(manifestPath));
            DateTime generatedAt = DateTime.Parse(
                document.RootElement.GetProperty("generatedAtUtc").GetString()!,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal);
            DateTime latestSource = assemblies
                .SelectMany(assembly => assembly.SourcePaths.Append(assembly.AsmdefPath))
                .Select(File.GetLastWriteTimeUtc)
                .DefaultIfEmpty(DateTime.MinValue)
                .Max();
            if (generatedAt < latestSource)
            {
                throw new InvalidDataException(
                    "Architecture manifest is older than the selected API source scope.");
            }
        }

        private static Dictionary<string, string> ReadTypeSources(string projectRoot)
        {
            string manifestPath = Path.Combine(
                projectRoot,
                "Library",
                "UnityArchitect",
                "Architecture",
                "manifest.json");
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(manifestPath));
            Dictionary<string, string> result = new(StringComparer.Ordinal);
            foreach (JsonElement item in document.RootElement.GetProperty("typeIndex")
                         .EnumerateArray())
            {
                string assembly = item.GetProperty("assembly").GetString()!;
                string fullName = item.GetProperty("fullName").GetString()!;
                string sourcePath = item.GetProperty("sourcePath").GetString()!;
                result[$"{assembly}|{fullName}"] = NormalizePath(sourcePath);
            }

            return result;
        }

    private static string ReadProjectFingerprint(string projectRoot)
        {
            string manifestPath = Path.Combine(
                projectRoot,
                "Library",
                "UnityArchitect",
                "Architecture",
                "manifest.json");
            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(manifestPath));
        return document.RootElement.GetProperty("projectFingerprint").GetString()!;
    }

    private static string ReadManifestGeneratedAt(string projectRoot)
    {
        string manifestPath = Path.Combine(
            projectRoot,
            "Library",
            "UnityArchitect",
            "Architecture",
            "manifest.json");
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(manifestPath));
        return document.RootElement.GetProperty("generatedAtUtc").GetString()!;
    }

        private static string BuildSourceFingerprint(
            string projectRoot,
            IEnumerable<AssemblyInput> assemblies,
            string scopePath)
        {
            IEnumerable<string> paths = assemblies
                .SelectMany(assembly => assembly.SourcePaths.Append(assembly.AsmdefPath))
                .Append(scopePath)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(path => ToProjectPath(projectRoot, path), StringComparer.Ordinal);
            return HashFiles(projectRoot, paths);
        }

        private static string BuildAssemblySourceFingerprint(
            string projectRoot,
            AssemblyInput assembly)
        {
            return HashFiles(
                projectRoot,
                assembly.SourcePaths.Append(assembly.AsmdefPath));
        }

        private static string HashFiles(string projectRoot, IEnumerable<string> paths)
        {
            StringBuilder canonical = new();
            foreach (string path in paths
                         .Distinct(StringComparer.OrdinalIgnoreCase)
                         .OrderBy(path => ToProjectPath(projectRoot, path), StringComparer.Ordinal))
            {
                canonical.Append(ToProjectPath(projectRoot, path));
                canonical.Append('\n');
                canonical.Append(Sha256(File.ReadAllBytes(path)));
                canonical.Append('\n');
            }

            return Sha256(canonical.ToString());
        }

        private static string? FindCompiledAssembly(string projectRoot, string assemblyName)
        {
            string path = Path.Combine(
                projectRoot,
                "Library",
                "ScriptAssemblies",
                assemblyName + ".dll");
            return File.Exists(path) ? path : null;
        }

        private static bool ContainsExcludedSegment(
            string projectRoot,
            string path,
            InventoryScope scope)
        {
            string[] segments = ToProjectPath(projectRoot, path).Split('/');
            return segments.Any(
                segment => scope.ExcludedPathSegments.Contains(
                    segment,
                    StringComparer.OrdinalIgnoreCase));
        }

        private static bool IsPathUnder(string path, string root)
        {
            string normalizedRoot = NormalizePath(root).TrimEnd('/');
            return path.Equals(normalizedRoot, StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith(normalizedRoot + "/", StringComparison.OrdinalIgnoreCase);
        }

        private static string ResolveWithinProject(string projectRoot, string value)
        {
            string path = Path.IsPathRooted(value)
                ? Path.GetFullPath(value)
                : Path.GetFullPath(Path.Combine(projectRoot, value));
            string relative = Path.GetRelativePath(projectRoot, path);
            if (relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar))
            {
                throw new ArgumentException($"Path escapes the project root: {value}.");
            }

            return path;
        }

        private static string ToProjectPath(string projectRoot, string path)
        {
            return NormalizePath(Path.GetRelativePath(projectRoot, path));
        }

        private static string NormalizePath(string path)
        {
            return path.Replace('\\', '/');
        }

        private static T ReadJson<T>(string path)
        {
            if (!File.Exists(path))
            {
                throw new InvalidDataException($"Required file does not exist: {path}.");
            }

            try
            {
                return JsonSerializer.Deserialize<T>(File.ReadAllText(path), JsonOptions) ??
                    throw new InvalidDataException($"Expected a JSON object in {path}.");
            }
            catch (JsonException exception)
            {
                throw new InvalidDataException($"Invalid JSON in {path}: {exception.Message}");
            }
        }

        private static void ValidateScope(InventoryScope scope)
        {
            if (scope.SchemaVersion != SchemaVersion)
            {
                throw new InvalidDataException(
                    $"Unsupported scope schema {scope.SchemaVersion}; expected {SchemaVersion}.");
            }

            if (scope.ExpectedPrimaryModuleCount < 1 ||
                scope.PrimaryModules.Count != scope.ExpectedPrimaryModuleCount ||
                scope.PrimaryModules.Distinct(StringComparer.Ordinal).Count() !=
                scope.ExpectedPrimaryModuleCount)
            {
                throw new InvalidDataException(
                    "Inventory scope primary module count does not match its explicit expectation.");
            }
        }

        private static void RequireProjectRoot(string projectRoot)
        {
            if (!Directory.Exists(Path.Combine(projectRoot, "Assets")) ||
                !Directory.Exists(Path.Combine(projectRoot, "ProjectSettings")))
            {
                throw new ArgumentException(
                    $"Unity project root is invalid: {projectRoot}.");
            }
        }

        internal static string Sha256(string value)
        {
            return Sha256(Encoding.UTF8.GetBytes(value));
        }

        private static string Sha256(byte[] value)
        {
            return Convert.ToHexString(SHA256.HashData(value)).ToLowerInvariant();
        }

        internal sealed record ExecutionResult(bool IsCurrent, string Summary);

        internal sealed class InventoryScope
        {
            public int SchemaVersion { get; init; }

            public int ExpectedPrimaryModuleCount { get; init; }

            public int ExpectedAssemblyCount { get; init; }

            public List<string> IncludeRoots { get; init; } = new();

            public List<string> ExcludedPathSegments { get; init; } = new();

            public List<string> PrimaryModules { get; init; } = new();

            public Dictionary<string, int> ModuleCampaigns { get; init; } = new();

            public Dictionary<string, OwnershipOverride> OwnershipOverrides { get; init; } = new();
        }

        internal sealed class OwnershipOverride
        {
            public string Kind { get; init; } = string.Empty;

            public string PrimaryOwner { get; init; } = string.Empty;

            public List<string> Owners { get; init; } = new();

            public int Campaign { get; init; }

            public Ownership ToOwnership()
            {
                if (string.IsNullOrWhiteSpace(Kind) ||
                    string.IsNullOrWhiteSpace(PrimaryOwner) ||
                    Owners.Count == 0)
                {
                    throw new InvalidDataException("Ownership override is incomplete.");
                }

                return new Ownership(Kind, PrimaryOwner, Owners, Campaign);
            }
        }

        internal sealed record Ownership(
            string Kind,
            string PrimaryOwner,
            List<string> Owners,
            int Campaign);

        internal sealed class AsmdefData
        {
            public string Name { get; init; } = string.Empty;

            public List<string> OptionalUnityReferences { get; init; } = new();

            public List<string> DefineConstraints { get; init; } = new();
        }

        internal sealed class AssemblyInput
        {
            public string Name { get; init; } = string.Empty;

            public string AsmdefPath { get; init; } = string.Empty;

            public List<string> SourcePaths { get; init; } = new();

            public List<string> DefineConstraints { get; init; } = new();

            public Ownership Ownership { get; init; } = null!;

            public string SourceMode { get; set; } = string.Empty;

            public string? FallbackReason { get; set; }

            public string? CompiledPath { get; set; }
        }

        internal sealed class ApiEntry
        {
            public string Id { get; set; } = string.Empty;

            public string Assembly { get; init; } = string.Empty;

            public string OwnerKind { get; init; } = string.Empty;

            public string PrimaryOwner { get; init; } = string.Empty;

            public List<string> Owners { get; init; } = new();

            public int Campaign { get; init; }

            public string Type { get; init; } = string.Empty;

            public string Kind { get; init; } = string.Empty;

            public string Visibility { get; init; } = string.Empty;

            public string Signature { get; init; } = string.Empty;

            public string SourceMode { get; init; } = string.Empty;

            public string? SourcePath { get; init; }

            [JsonIgnore]
            public string CanonicalIdentity =>
                $"{Assembly}|{Type}|{Kind}|{Visibility}|{Signature}";
        }

        internal sealed class InventorySnapshot
        {
            public int SchemaVersion { get; init; }

            public string GeneratedAtUtc { get; init; } = string.Empty;

            public string ProjectFingerprint { get; init; } = string.Empty;

            public string ScopeFingerprint { get; init; } = string.Empty;

            public string SourceFingerprint { get; init; } = string.Empty;

            public string ApiSurfaceFingerprint { get; init; } = string.Empty;

            public InventorySummary Summary { get; init; } = new();

            public List<string> PrimaryModules { get; init; } = new();

            public List<OwnerSummary> Owners { get; init; } = new();

            public List<AssemblyRecord> Assemblies { get; init; } = new();

            public List<ApiEntry> Apis { get; init; } = new();
        }

        internal sealed class InventorySummary
        {
            public int PrimaryModules { get; init; }

            public int Assemblies { get; init; }

            public int CompiledAssemblies { get; init; }

            public int SourceFallbackAssemblies { get; init; }

            public int Types { get; init; }

            public int ApiEntries { get; init; }
        }

        internal sealed class AssemblyRecord
        {
            public string Name { get; init; } = string.Empty;

            public string AsmdefPath { get; init; } = string.Empty;

            public string OwnerKind { get; init; } = string.Empty;

            public string PrimaryOwner { get; init; } = string.Empty;

            public List<string> Owners { get; init; } = new();

            public int Campaign { get; init; }

            public string SourceMode { get; init; } = string.Empty;

            public string? FallbackReason { get; init; }

            public string? CompiledPath { get; init; }

            public string SourceFingerprint { get; init; } = string.Empty;

            public int TypeCount { get; init; }

            public int ApiEntryCount { get; init; }
        }

        internal sealed class OwnerSummary
        {
            public string Owner { get; init; } = string.Empty;

            public int Campaign { get; init; }

            public int Assemblies { get; init; }

            public int Types { get; init; }

            public int ApiEntries { get; init; }

            public int SourceFallbackAssemblies { get; init; }
        }
    }
}
