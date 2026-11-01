using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityAIWorkspace.Core.Permissions
{
    // An execution grant is meaningful only when persisted by an explicitly
    // approved Task event. Constructing this object alone grants no authority.
    public sealed class WorkspaceExecutionGrant
    {
        public string ProjectId { get; }
        public string TaskId { get; }
        public string TurnId { get; }
        public string ApprovalId { get; }
        public int PlanRevision { get; }
        public string PreviewHash { get; }
        public DateTime ExpiresUtc { get; }
        private readonly string[] operations;
        private readonly string[] assetRoots;
        public IReadOnlyList<string> Operations => Array.AsReadOnly(operations);
        public IReadOnlyList<string> AssetRoots => Array.AsReadOnly(assetRoots);

        public WorkspaceExecutionGrant(string projectId, string taskId, string turnId,
            string approvalId, int planRevision, string previewHash, DateTime expiresUtc,
            IEnumerable<string> operations, IEnumerable<string> assetRoots)
        {
            ProjectId = RequiredId(projectId, nameof(projectId));
            TaskId = RequiredId(taskId, nameof(taskId));
            TurnId = RequiredId(turnId, nameof(turnId));
            ApprovalId = RequiredId(approvalId, nameof(approvalId));
            if (planRevision < 1) throw new ArgumentOutOfRangeException(nameof(planRevision));
            PlanRevision = planRevision;
            if (string.IsNullOrEmpty(previewHash) || previewHash.Length != 64 ||
                previewHash.Any(c => !Uri.IsHexDigit(c)))
                throw new ArgumentException("An exact SHA-256 preview is required.", nameof(previewHash));
            PreviewHash = previewHash.ToLowerInvariant();
            if (expiresUtc.Kind != DateTimeKind.Utc || expiresUtc <= DateTime.UtcNow)
                throw new ArgumentException("Grant must expire at a future UTC instant.", nameof(expiresUtc));
            ExpiresUtc = expiresUtc;
            this.operations = (operations ?? throw new ArgumentNullException(nameof(operations)))
                .Select(x => RequiredId(x, nameof(operations)))
                .Distinct(StringComparer.Ordinal).ToArray();
            this.assetRoots = (assetRoots ?? throw new ArgumentNullException(nameof(assetRoots)))
                .Select(x => CanonicalAssetPath(x, false))
                .Distinct(StringComparer.Ordinal).ToArray();
            if (this.operations.Length == 0 || this.operations.Length > 32 ||
                this.assetRoots.Length == 0 || this.assetRoots.Length > 16)
                throw new ArgumentException("Grant must have bounded operations and asset roots.");
        }

        public bool Permits(string operation, string assetPath) =>
            operations.Contains(operation, StringComparer.Ordinal) &&
            IsInScope(assetPath);

        public bool IsInScope(string path)
        {
            try
            {
                var normalized = CanonicalAssetPath(path, true);
                return assetRoots.Any(root =>
                    normalized == root ||
                    normalized.StartsWith(root + "/", StringComparison.Ordinal));
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        public static string CanonicalAssetPath(string path, bool allowFile)
        {
            if (string.IsNullOrWhiteSpace(path) || path.Length > 1024 ||
                !path.StartsWith("Assets/", StringComparison.Ordinal) ||
                path.IndexOf('\\') >= 0 || path.Contains("//") ||
                path.Contains(":") || path.Any(char.IsControl) ||
                path.Split('/').Any(x => string.IsNullOrEmpty(x) || x == "." || x == "..") ||
                path.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("Only canonical Assets-relative paths are allowed.", nameof(path));
            if (!allowFile && path.EndsWith("/", StringComparison.Ordinal))
                throw new ArgumentException("An explicit folder root is required.", nameof(path));
            return path;
        }

        private static string RequiredId(string value, string argument)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > 128 ||
                value.Any(c => !(char.IsLetterOrDigit(c) || c == '_' || c == '-' || c == '.')))
                throw new ArgumentException("Invalid execution identifier.", argument);
            return value;
        }
    }
}
