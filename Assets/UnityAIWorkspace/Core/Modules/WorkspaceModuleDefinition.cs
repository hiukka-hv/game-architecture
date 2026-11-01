using System;
using System.Collections.Generic;
using System.Linq;

namespace UnityAIWorkspace.Core.Modules
{
    [Serializable]
    public sealed class WorkspaceModuleWorkflowStep
    {
        public string Id = "";
        public string Title = "";
        public string Instruction = "";
        public string Kind = "optional";
        public string Condition = "";

        internal WorkspaceModuleWorkflowStep Copy() =>
            (WorkspaceModuleWorkflowStep)MemberwiseClone();
    }

    // A method definition contains no project state, executable code or authority.
    [Serializable]
    public sealed class WorkspaceModuleDefinition
    {
        public const string DirectExecutionMode = "direct";

        public bool RequiresPlanReview => ExecutionMode != DirectExecutionMode;

        public string Id = "";
        public int Revision;
        public string Name = "";
        public string Purpose = "";
        public string WhenToUse = "";
        public string Instructions = "";
        public string Restrictions = "";
        public string Discovery = "";
        public string Adaptation = "";
        public string SkillSelection = "auto";
        public string SkillGuidance = "";
        public string Learning = "";
        public string Memory = "";
        public string Verification = "";
        public string Recovery = "";
        public string OutputFormat = "";
        public string ExecutionMode = "approval";
        public List<string> PreferredSkillIds = new List<string>();
        public List<string> RequiredCapabilities = new List<string>();
        public List<string> RequiredToolIds = new List<string>();
        public List<WorkspaceModuleWorkflowStep> Workflow =
            new List<WorkspaceModuleWorkflowStep>();

        public WorkspaceModuleDefinition Copy()
        {
            var copy = (WorkspaceModuleDefinition)MemberwiseClone();
            copy.PreferredSkillIds = new List<string>(PreferredSkillIds);
            copy.RequiredCapabilities = new List<string>(RequiredCapabilities);
            copy.RequiredToolIds = new List<string>(RequiredToolIds);
            copy.Workflow = Workflow.Select(x => x.Copy()).ToList();
            return copy;
        }

        public void Validate()
        {
            Required(Id, 80, "Module ID");
            if (!Id.StartsWith("module-", StringComparison.Ordinal) ||
                Id.Length == 7 || Id.Skip(7).Any(c => !char.IsLetterOrDigit(c) && c != '-'))
                throw new ArgumentException("Module ID must be a stable generated identifier.");
            if (Revision < 0) throw new ArgumentException("Revision cannot be negative.");
            Required(Name, 80, "Name");
            Required(Purpose, 3000, "Purpose");
            Required(Instructions, 14000, "Instructions");
            Limited(WhenToUse, 3000, "When to use");
            Limited(Restrictions, 5000, "Restrictions");
            Limited(Discovery, 6000, "Discovery");
            Limited(Adaptation, 6000, "Adaptation");
            Limited(SkillGuidance, 4000, "Skill guidance");
            Limited(Learning, 6000, "Learning");
            Limited(Memory, 6000, "Memory");
            Limited(Verification, 5000, "Verification");
            Limited(Recovery, 6000, "Recovery");
            Limited(OutputFormat, 5000, "Output");
            if (ExecutionMode != "analysis" && ExecutionMode != "approval" &&
                ExecutionMode != DirectExecutionMode)
                throw new ArgumentException("Invalid execution mode.");
            if (SkillSelection != "auto" && SkillSelection != "priority")
                throw new ArgumentException("Invalid Skill policy.");
            Identifiers(PreferredSkillIds, 40, "Preferred Skills");
            Identifiers(RequiredCapabilities, 50, "Required capabilities");
            Identifiers(RequiredToolIds, 50, "Required Tools");
            if (Workflow == null || Workflow.Count > 60)
                throw new ArgumentException("Workflow is invalid or too large.");
            var ids = new HashSet<string>(StringComparer.Ordinal);
            foreach (var step in Workflow)
            {
                if (step == null) throw new ArgumentException("Workflow step is missing.");
                Required(step.Id, 80, "Step ID");
                if (!ids.Add(step.Id)) throw new ArgumentException("Duplicate workflow step ID.");
                Required(step.Title, 180, "Step title");
                Limited(step.Instruction, 3000, "Step instructions");
                Limited(step.Condition, 500, "Step condition");
                if (step.Kind != "mandatory" && step.Kind != "optional" &&
                    step.Kind != "conditional")
                    throw new ArgumentException("Unsupported step type.");
                if (step.Kind == "conditional" && string.IsNullOrWhiteSpace(step.Condition))
                    throw new ArgumentException("Conditional steps need a condition.");
            }
        }

        private static void Identifiers(List<string> values, int max, string field)
        {
            if (values == null || values.Count > max)
                throw new ArgumentException(field + " is invalid or too large.");
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var value in values)
            {
                Required(value, 150, field);
                if (value.Any(char.IsWhiteSpace) || value.Any(char.IsControl) || !seen.Add(value))
                    throw new ArgumentException(field + " contains invalid or duplicate identifiers.");
            }
        }

        private static void Required(string value, int max, string field)
        {
            if (string.IsNullOrWhiteSpace(value))
                throw new ArgumentException(field + " is required.");
            Limited(value, max, field);
        }

        private static void Limited(string value, int max, string field)
        {
            if (value != null && (value.Length > max ||
                value.Any(c => char.IsControl(c) && c != '\n' && c != '\r' && c != '\t')))
                throw new ArgumentException(field + " exceeds its allowed size or characters.");
        }
    }
}
