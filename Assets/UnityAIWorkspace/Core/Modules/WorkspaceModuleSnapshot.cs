using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace UnityAIWorkspace.Core.Modules
{
    // Detached copies prevent later edits from changing an invocation's method.
    public sealed class WorkspaceModuleSnapshot
    {
        private readonly WorkspaceModuleDefinition definition;
        public string ModuleId => definition.Id;
        public int Revision => definition.Revision;
        public string ContentHash { get; }
        public WorkspaceModuleDefinition Definition => definition.Copy();

        public WorkspaceModuleSnapshot(WorkspaceModuleDefinition source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            source.Validate();
            definition = source.Copy();
            ContentHash = Hash(definition);
        }

        private static string Hash(WorkspaceModuleDefinition d)
        {
            using (var stream = new MemoryStream())
            {
                using (var writer = new BinaryWriter(stream, Encoding.UTF8, true))
                {
                    writer.Write(1); // Canonical snapshot format version.
                    writer.Write(d.Revision);
                    foreach (var value in new[]
                    {
                        d.Id, d.Name, d.Purpose, d.WhenToUse, d.Instructions,
                        d.Restrictions, d.Discovery, d.Adaptation, d.SkillSelection,
                        d.SkillGuidance, d.Learning, d.Memory, d.Verification,
                        d.Recovery, d.OutputFormat, d.ExecutionMode
                    }) writer.Write(value ?? "");
                    foreach (var list in new[]
                    {
                        d.PreferredSkillIds, d.RequiredCapabilities, d.RequiredToolIds
                    })
                    {
                        writer.Write(list.Count);
                        foreach (var value in list) writer.Write(value);
                    }
                    writer.Write(d.Workflow.Count);
                    foreach (var step in d.Workflow)
                        foreach (var value in new[]
                        {
                            step.Id, step.Title, step.Instruction, step.Kind, step.Condition
                        }) writer.Write(value ?? "");
                }
                using (var sha = SHA256.Create())
                    return BitConverter.ToString(sha.ComputeHash(stream.ToArray()))
                        .Replace("-", "").ToLowerInvariant();
            }
        }
    }
}
