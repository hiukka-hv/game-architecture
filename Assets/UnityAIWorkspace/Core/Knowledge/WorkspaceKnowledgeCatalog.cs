using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityAIWorkspace.Core.Knowledge
{
    // Facts are structured observations with provenance; they do not imply
    // semantic gameplay behavior or that runtime actions have been validated.
    [Serializable]
    public sealed class WorkspaceAssetFact
    {
        public string id, path, assetType, name, dependencyHash, evidenceKind;
        public string[] componentTypes = Array.Empty<string>();
        public string[] scriptPaths = Array.Empty<string>();
        public string[] prefabReferences = Array.Empty<string>();
        public bool truncated;
    }

    [Serializable]
    public sealed class WorkspaceKnowledgeIndex
    {
        public int schemaVersion = 1;
        public string projectId, generatedUtc, sourceRevision, coverageNote;
        public bool truncated;
        public int totalCandidates, indexedCount;
        public List<WorkspaceAssetFact> assets = new List<WorkspaceAssetFact>();
    }

    [Serializable]
    public sealed class WorkspaceKnowledgeClaim
    {
        public string id, subjectId, statement, status, evidenceReference, sourceRevision;
        public string[] supportingTaskIds = Array.Empty<string>();
    }

    // Operates on already-approved, bounded records. Model-generated claims
    // cannot automatically become source or runtime verified facts.
    public sealed class WorkspaceKnowledgeCatalog
    {
        private readonly Dictionary<string, WorkspaceAssetFact> items;

        public WorkspaceKnowledgeCatalog(WorkspaceKnowledgeIndex snapshot)
        {
            if (snapshot == null || snapshot.schemaVersion != 1 ||
                string.IsNullOrWhiteSpace(snapshot.projectId) ||
                snapshot.assets == null)
                throw new ArgumentException("Invalid project knowledge index.");
            items = new Dictionary<string, WorkspaceAssetFact>(StringComparer.Ordinal);
            foreach (var fact in snapshot.assets)
            {
                if (fact == null || string.IsNullOrWhiteSpace(fact.id) ||
                    string.IsNullOrWhiteSpace(fact.path) ||
                    string.IsNullOrWhiteSpace(fact.dependencyHash) ||
                    items.ContainsKey(fact.id))
                    throw new ArgumentException("Missing/duplicate asset provenance.");
                items.Add(fact.id, fact);
            }
        }

        public IReadOnlyList<WorkspaceAssetFact> All =>
            items.Values.OrderBy(x => x.path, StringComparer.Ordinal).ToArray();

        public IReadOnlyList<WorkspaceAssetFact> Find(string query, int limit)
        {
            if (limit < 1 || limit > 50)
                throw new ArgumentOutOfRangeException(nameof(limit));
            var tokens = Tokenize(query);
            if (tokens.Length == 0)
                return Array.Empty<WorkspaceAssetFact>();
            return items.Values
                .Select(x => new { Fact = x, Score = Score(x, tokens) })
                .Where(x => x.Score > 0)
                .OrderByDescending(x => x.Score)
                .ThenBy(x => x.Fact.path, StringComparer.Ordinal)
                .Take(limit)
                .Select(x => x.Fact).ToArray();
        }

        public static string[] Tokenize(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return Array.Empty<string>();
            return text.ToLowerInvariant()
                .Split(new[] { ' ', '\n', '\r', '\t', '/', '\\', '.', ',', ':', ';',
                    '-', '_', '(', ')', '[', ']', '{', '}' },
                    StringSplitOptions.RemoveEmptyEntries)
                .Where(x => x.Length >= 3 && x.Length <= 48)
                .Distinct(StringComparer.Ordinal)
                .Take(20).ToArray();
        }

        private static int Score(WorkspaceAssetFact x, string[] words)
        {
            var name = (x.name ?? "").ToLowerInvariant();
            var path = (x.path ?? "").ToLowerInvariant();
            var components = x.componentTypes ?? Array.Empty<string>();
            var scripts = x.scriptPaths ?? Array.Empty<string>();
            var points = 0;
            foreach (var w in words)
            {
                if (name == w) points += 10;
                else if (name.Contains(w)) points += 6;
                if (path.Contains(w)) points += 2;
                if (components.Any(c => c != null && c.ToLowerInvariant().Contains(w)))
                    points += 3;
                if (scripts.Any(s => s != null && s.ToLowerInvariant().Contains(w)))
                    points += 2;
            }
            return points;
        }
    }
}
