using System;
using System.Runtime.Serialization;
using UnityAIWorkspace.Core.Modules;

namespace UnityAIWorkspace.Core.Tasking
{
    [Serializable]
    [DataContract]
    public sealed class WorkspaceSessionRequestSelection
    {
        [DataMember(Order = 1)] public string Model;
        [DataMember(Order = 2)] public string Effort;
        [DataMember(Order = 3)] public bool InheritModel;
        [DataMember(Order = 4)] public bool InheritEffort;
        [DataMember(Order = 5)] public string Workflow;
        [DataMember(Order = 6, EmitDefaultValue = false)] public WorkspaceModuleDefinition Method;
        [DataMember(Order = 7, EmitDefaultValue = false)] public string MethodHash;

        public void Validate()
        {
            if (Model == null || Model.Length > 256 || Effort == null || Effort.Length > 128 ||
                Workflow != "auto" && Workflow != "general" && Workflow != "module")
            {
                throw new ArgumentException("Invalid request model, effort or workflow selection.");
            }
            foreach (char character in Model + Effort)
            {
                if (char.IsControl(character))
                {
                    throw new ArgumentException("Model/effort cannot contain control characters.");
                }
            }
            if (Method != null)
            {
                if (Workflow == "general" || new WorkspaceModuleSnapshot(Method).ContentHash != MethodHash)
                {
                    throw new ArgumentException("Workflow snapshot differs from the saved selection.");
                }
            }
            else if (Workflow == "module" || !string.IsNullOrEmpty(MethodHash))
            {
                throw new ArgumentException("A selected workflow requires its exact method snapshot.");
            }
        }

        public bool Matches(WorkspaceSessionRequestSelection other) =>
            other != null && Model == other.Model && Effort == other.Effort &&
            InheritModel == other.InheritModel && InheritEffort == other.InheritEffort &&
            Workflow == other.Workflow && MethodHash == other.MethodHash;
    }
}
