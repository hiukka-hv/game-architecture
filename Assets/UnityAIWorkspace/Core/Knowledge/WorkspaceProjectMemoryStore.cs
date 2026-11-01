using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace UnityAIWorkspace.Core.Knowledge
{
    public enum WorkspaceMemoryTrust { Hypothesis = 1, Observed, Verified }
    public enum WorkspaceMemoryFreshness { Current = 1, NeedsRevalidation, Unknown }

    [Serializable, DataContract]
    public sealed class WorkspaceMemorySource
    {
        [DataMember(Order = 1)] public string Guid;
        [DataMember(Order = 2)] public string Path;
        [DataMember(Order = 3)] public string DependencyHash;
    }

    [Serializable, DataContract]
    public sealed class WorkspaceMemoryEvidence
    {
        [DataMember(Order = 1)] public string TaskId;
        [DataMember(Order = 2)] public string ReceiptId;
        [DataMember(Order = 3)] public string ContentHash;
    }

    // Project ownership is on the file. Related Modules are ranking hints, never partitions.
    [Serializable, DataContract]
    public sealed class WorkspaceProjectMemoryRecord
    {
        [DataMember(Order = 1)] public string Id;
        [DataMember(Order = 2)] public string Kind;
        [DataMember(Order = 3)] public string Title;
        [DataMember(Order = 4)] public string Statement;
        [DataMember(Order = 5)] public string Applicability;
        [DataMember(Order = 6)] public string Outcome;
        [DataMember(Order = 7)] public string Reason;
        [DataMember(Order = 8)] public WorkspaceMemoryTrust Trust;
        [DataMember(Order = 9)] public string VerificationNote;
        [DataMember(Order = 10)] public string Origin;
        [DataMember(Order = 11)] public string CreatedUtc;
        [DataMember(Order = 12)] public string UpdatedUtc;
        [DataMember(Order = 13)] public bool Archived;
        [DataMember(Order = 14)] public List<WorkspaceMemorySource> Sources = new List<WorkspaceMemorySource>();
        [DataMember(Order = 15)] public List<WorkspaceMemoryEvidence> Evidence = new List<WorkspaceMemoryEvidence>();
        [DataMember(Order = 16)] public List<string> RequiredCapabilities = new List<string>();
        [DataMember(Order = 17)] public List<string> RelatedModuleIds = new List<string>();
        [DataMember(Order = 18)] public List<string> SupportingTaskIds = new List<string>();
    }

    [DataContract]
    public sealed class WorkspaceProjectMemorySnapshot
    {
        [DataMember(Order = 1)] public int SchemaVersion = 1;
        [DataMember(Order = 2)] public string ProjectId;
        [DataMember(Order = 3)] public long Revision;
        [DataMember(Order = 4)] public List<WorkspaceProjectMemoryRecord> Records =
            new List<WorkspaceProjectMemoryRecord>();
    }

    // No Unity API, Agent calls, implicit migration or automatic trust promotion.
    public sealed class WorkspaceProjectMemoryStore
    {
        private const int MaxBytes = 8 * 1024 * 1024;
        private readonly string path, projectId;

        public WorkspaceProjectMemoryStore(string directory, string projectId)
        {
            if (string.IsNullOrWhiteSpace(directory) || string.IsNullOrWhiteSpace(projectId))
                throw new ArgumentException("Memory directory and project identity are required.");
            path = Path.Combine(directory, "memory.v1.json");
            this.projectId = projectId;
        }

        public WorkspaceProjectMemorySnapshot Read()
        {
            return Locked(() => Load());
        }

        public WorkspaceProjectMemorySnapshot Put(long expectedRevision,
            WorkspaceProjectMemoryRecord record)
        {
            return Locked(() =>
            {
                var data = Load();
                if (data.Revision != expectedRevision)
                    throw new InvalidOperationException("Project memory changed. Refresh before saving.");
                var detached = Copy(record);
                Validate(detached);
                var previous = data.Records.FindIndex(x => x.Id == detached.Id);
                if (previous >= 0) data.Records[previous] = detached;
                else
                {
                    if (data.Records.Count >= 1000)
                        throw new InvalidOperationException("Project memory record budget reached.");
                    data.Records.Add(detached);
                }
                data.Revision++;
                Save(data);
                return Copy(data);
            });
        }

        private T Locked<T>(Func<T> action)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using (new FileStream(path + ".lock", FileMode.OpenOrCreate,
                FileAccess.ReadWrite, FileShare.None)) return action();
        }

        private WorkspaceProjectMemorySnapshot Load()
        {
            if (!File.Exists(path)) return new WorkspaceProjectMemorySnapshot { ProjectId = projectId };
            byte[] bytes;
            using (var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (file.Length < 1 || file.Length > MaxBytes)
                    throw new InvalidDataException("Project memory file exceeds its budget.");
                using (var stream = new MemoryStream())
                { file.CopyTo(stream); bytes = stream.ToArray(); }
            }
            var data = Deserialize<WorkspaceProjectMemorySnapshot>(bytes);
            if (data == null || data.SchemaVersion != 1 || data.ProjectId != projectId ||
                data.Revision < 0 || data.Records == null || data.Records.Count > 1000)
                throw new InvalidDataException("Invalid project memory identity or schema.");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var record in data.Records)
            {
                Validate(record);
                if (!ids.Add(record.Id)) throw new InvalidDataException("Duplicate memory identity.");
            }
            return data;
        }

        private void Save(WorkspaceProjectMemorySnapshot data)
        {
            var bytes = Serialize(data);
            if (bytes.Length > MaxBytes) throw new InvalidOperationException("Project memory file budget reached.");
            var temp = path + "." + System.Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(temp, bytes);
                if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        private static void Validate(WorkspaceProjectMemoryRecord x)
        {
            if (x == null) throw new InvalidDataException("Missing memory record.");
            Required(x.Id, 160); Required(x.Title, 240); Required(x.Statement, 2400);
            Required(x.Applicability, 1200); Required(x.Origin, 500);
            Text(x.Reason, 1200); Text(x.VerificationNote, 1600);
            if (!new[] { "hypothesis", "fact", "strategy", "experience" }.Contains(x.Kind) ||
                !new[] { "unknown", "success", "failure", "mixed" }.Contains(x.Outcome) ||
                !Enum.IsDefined(typeof(WorkspaceMemoryTrust), x.Trust))
                throw new InvalidDataException("Invalid memory classification.");
            DateTime timestamp;
            if (!DateTime.TryParse(x.CreatedUtc, out timestamp) || !DateTime.TryParse(x.UpdatedUtc, out timestamp))
                throw new InvalidDataException("Memory timestamps are required.");
            if (x.Sources == null || x.Sources.Count > 12 || x.Evidence == null || x.Evidence.Count > 12 ||
                x.Sources.Count + x.Evidence.Count == 0)
                throw new InvalidDataException("Memory requires bounded source provenance or evidence.");
            foreach (var source in x.Sources)
            {
                if (source == null) throw new InvalidDataException("Missing memory source.");
                Required(source.Guid, 128); Required(source.Path, 1024); Required(source.DependencyHash, 128);
                if (!source.Path.StartsWith("Assets/", StringComparison.Ordinal) ||
                    source.Path.Split('/').Any(p => p == "." || p == "..") || source.Path.Contains("\\"))
                    throw new InvalidDataException("Memory source must be a project asset.");
            }
            foreach (var e in x.Evidence)
            {
                if (e == null) throw new InvalidDataException("Missing memory evidence.");
                Required(e.TaskId, 128); Required(e.ReceiptId, 128); Required(e.ContentHash, 128);
            }
            Strings(x.RequiredCapabilities); Strings(x.RelatedModuleIds); Strings(x.SupportingTaskIds);
            if (x.Trust == WorkspaceMemoryTrust.Verified && string.IsNullOrWhiteSpace(x.VerificationNote))
                throw new InvalidDataException("Verified memory requires a scoped verification note.");
        }

        private static void Strings(List<string> values)
        {
            if (values == null || values.Count > 24 || values.Distinct().Count() != values.Count)
                throw new InvalidDataException("Invalid memory references.");
            foreach (var value in values) Required(value, 160);
        }

        private static void Required(string value, int max)
        {
            Text(value, max);
            if (string.IsNullOrWhiteSpace(value)) throw new InvalidDataException("Missing memory field.");
        }
        private static void Text(string value, int max)
        {
            if (value != null && value.Length > max) throw new InvalidDataException("Memory field exceeds budget.");
        }
        private static byte[] Serialize<T>(T value)
        {
            using (var stream = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(T)).WriteObject(stream, value);
                return stream.ToArray();
            }
        }
        private static T Deserialize<T>(byte[] bytes)
        {
            using (var stream = new MemoryStream(bytes))
                return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(stream);
        }
        private static T Copy<T>(T value) => Deserialize<T>(Serialize(value));
    }
}
