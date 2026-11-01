using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityAIWorkspace.Core.Modules;

namespace UnityAIWorkspace.Editor
{
    [Serializable]
    internal sealed class WorkspaceModuleStep
    {
        public string id = "";
        public string title = "";
        public string instruction = "";
        public string kind = "optional"; // mandatory / optional / conditional
        public string condition = "";
    }

    [Serializable]
    internal sealed class WorkspaceModuleTemplate
    {
        public string id = "";
        public int revision;
        public string name = "";
        public string description = "";
        public string whenToUse = "";
        public string instructions = "";
        public string restrictions = "";
        public string discovery = "";
        public string adaptation = "";
        public string skillGuidance = "";
        public string learning = "";
        public string memory = "";
        public string recovery = "";
        public List<string> requiredCapabilities = new List<string>();
        public string verification = "";
        public string outputFormat = "";
        public string executionMode = "approval"; // analysis / approval
        public string skillPolicy = "auto"; // auto / priority
        public List<string> preferredSkillIds = new List<string>();
        public List<string> requiredToolIds = new List<string>();
        public List<WorkspaceModuleStep> workflow = new List<WorkspaceModuleStep>();
        public bool enabled = true;
        public bool archived;
        public string updatedUtc = "";

        internal WorkspaceModuleDefinition ToDefinition()
        {
            return new WorkspaceModuleDefinition
            {
                Id = id, Revision = revision, Name = name, Purpose = description,
                WhenToUse = whenToUse, Instructions = instructions,
                Restrictions = restrictions, Discovery = discovery, Adaptation = adaptation,
                SkillSelection = skillPolicy, SkillGuidance = skillGuidance,
                Learning = learning, Memory = memory, Verification = verification,
                Recovery = recovery, OutputFormat = outputFormat, ExecutionMode = executionMode,
                PreferredSkillIds = preferredSkillIds == null ? null : new List<string>(preferredSkillIds),
                RequiredCapabilities = requiredCapabilities == null ? null : new List<string>(requiredCapabilities),
                RequiredToolIds = requiredToolIds == null ? null : new List<string>(requiredToolIds),
                Workflow = workflow == null ? null : workflow.Select(x => x == null ? null :
                    new WorkspaceModuleWorkflowStep
                    {
                        Id = x.id, Title = x.title, Instruction = x.instruction,
                        Kind = x.kind, Condition = x.condition
                    }).ToList()
            };
        }
    }

    [Serializable]
    internal sealed class WorkspaceModuleTemplateCollection
    {
        public int schemaVersion = 2;
        public List<WorkspaceModuleTemplate> items = new List<WorkspaceModuleTemplate>();
    }

    // Templates are declarative instructions, never executable code or permissions.
    // Store outside Assets to avoid asset import/domain reload for every edit.
    internal static class WorkspaceModuleTemplateStore
    {
        private static string FilePath => Path.Combine(WorkspaceStoragePaths.DataRoot,
            "Modules", "templates.v2.json");
        private const int MaxBytes = 1024 * 1024;

        internal static IReadOnlyList<WorkspaceModuleTemplate> All(bool includeArchived = false)
        {
            var items = Load().items;
            return items.Where(x => includeArchived || !x.archived)
                .OrderBy(x => x.name, StringComparer.OrdinalIgnoreCase).ToArray();
        }

        internal static WorkspaceModuleTemplate Find(string id) =>
            All(true).FirstOrDefault(x => x.id == id);

        internal static WorkspaceModuleTemplate New()
        {
            return new WorkspaceModuleTemplate
            {
                id = "module-" + Guid.NewGuid().ToString("N"),
                name = "New Module",
                description = "Describe what this Module should accomplish.",
                whenToUse = "",
                discovery = "Identify relevant systems, available observations and actions, constraints and unknowns.",
                adaptation = "Use current evidence to choose a method. Revisit assumptions when outcomes disagree.",
                learning = "Record useful successes and failures with evidence and applicability conditions.",
                memory = "Reuse current project knowledge; revalidate stale claims. Keep project experience project-scoped.",
                recovery = "Save a checkpoint. Reconcile uncertain actions before continuing; never blindly replay effects.",
                instructions = "Inspect relevant project evidence and make a grounded plan.",
                restrictions = "Never change the project without approval.",
                verification = "Verify each completed action with project evidence.",
                outputFormat = "Summary, changes, verification evidence and unresolved issues."
            };
        }

        internal static WorkspaceModuleTemplate Save(WorkspaceModuleTemplate candidate,
            int expectedRevision)
            => SaveAtPath(FilePath, candidate, expectedRevision);

        internal static WorkspaceModuleTemplate SaveAtPath(string filePath,
            WorkspaceModuleTemplate candidate, int expectedRevision)
        {
            if (candidate == null) throw new ArgumentNullException(nameof(candidate));
            Validate(candidate);
            var data = LoadAtPath(filePath);
            var current = data.items.FirstOrDefault(x => x.id == candidate.id);
            if (current == null && expectedRevision != 0)
                throw new InvalidOperationException("Module no longer exists. Reload before saving.");
            if (current != null && current.revision != expectedRevision)
                throw new InvalidOperationException("Module changed. Reload before overwriting it.");
            if (data.items.Any(x => x.id != candidate.id && !x.archived &&
                string.Equals(x.name, candidate.name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("A Module with this name already exists.");
            var saved = Clone(candidate);
            saved.revision = expectedRevision + 1;
            saved.updatedUtc = DateTime.UtcNow.ToString("o");
            if (current == null) data.items.Add(saved);
            else data.items[data.items.IndexOf(current)] = saved;
            Persist(filePath, data);
            return Clone(saved);
        }

        internal static WorkspaceModuleTemplate Duplicate(string id)
        {
            var source = Find(id) ?? throw new InvalidOperationException("Module not found.");
            var copy = Clone(source);
            copy.id = "module-" + Guid.NewGuid().ToString("N");
            copy.name += " Copy";
            copy.revision = 0;
            copy.archived = false;
            foreach (var step in copy.workflow)
                step.id = Guid.NewGuid().ToString("N");
            return copy; // User can review the draft before saving.
        }

        internal static void SetArchived(string id, int expectedRevision, bool archived)
        {
            var item = Find(id) ?? throw new InvalidOperationException("Module not found.");
            item.archived = archived;
            if (archived) item.enabled = false;
            Save(item, expectedRevision);
        }

        internal static WorkspaceModuleTemplate Clone(WorkspaceModuleTemplate item) =>
            item == null ? null :
            JsonUtility.FromJson<WorkspaceModuleTemplate>(JsonUtility.ToJson(item));

        private static WorkspaceModuleTemplateCollection Load() => LoadAtPath(FilePath);

        internal static WorkspaceModuleTemplateCollection LoadAtPath(string filePath)
        {
            if (!File.Exists(filePath)) return new WorkspaceModuleTemplateCollection();
            if (new FileInfo(filePath).Length > MaxBytes)
                throw new InvalidDataException("Module templates file exceeds safety limit.");
            return Deserialize(File.ReadAllText(filePath));
        }

        [Serializable]
        private sealed class SchemaHeader
        {
            public int schemaVersion;
        }

        internal static WorkspaceModuleTemplateCollection Deserialize(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || Encoding.UTF8.GetByteCount(text) > MaxBytes)
                throw new InvalidDataException("Module registry is empty or too large.");
            var header = JsonUtility.FromJson<SchemaHeader>(text);
            if (header == null || header.schemaVersion != 2)
                throw new InvalidDataException("Unsupported Module schema; original preserved.");
            var data = JsonUtility.FromJson<WorkspaceModuleTemplateCollection>(text);
            if (data == null || data.items == null ||
                data.items.Any(x => x == null || string.IsNullOrWhiteSpace(x.id)) ||
                data.items.Select(x => x.id).Distinct(StringComparer.Ordinal).Count() != data.items.Count)
                throw new InvalidDataException("Module templates registry is invalid; original preserved.");
            foreach (var item in data.items)
            {
                Validate(item);
            }
            data.schemaVersion = 2;
            return data;
        }

        private static void Persist(string filePath, WorkspaceModuleTemplateCollection data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(filePath));
            var text = JsonUtility.ToJson(data, true);
            if (Encoding.UTF8.GetByteCount(text) > MaxBytes)
                throw new InvalidOperationException("Module templates exceed safety limit.");
            var temp = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, text, new UTF8Encoding(false));
                if (File.Exists(filePath)) File.Replace(temp, filePath, filePath + ".bak");
                else File.Move(temp, filePath);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        private static void Validate(WorkspaceModuleTemplate t) => t.ToDefinition().Validate();
    }
}
