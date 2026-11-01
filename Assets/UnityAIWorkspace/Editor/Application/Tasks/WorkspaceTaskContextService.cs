using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityAIWorkspace.Core.Context;
using UnityAIWorkspace.Core.Knowledge;
using UnityAIWorkspace.Core.Skills;
using UnityEditor;
using UnityEngine;

namespace UnityAIWorkspace.Editor
{
    // Module-neutral entry point. Builds an evidence envelope, not Agent commands.
    internal static class WorkspaceTaskContextService
    {
        internal static bool HasIndex => File.Exists(WorkspaceProjectIntelligence.IndexPath);

        internal static WorkspaceTaskContextSelection Select(string moduleId,
            string task, IEnumerable<string> availableToolIds, int maxSkills = 5,
            int maxAssets = 8)
        {
            // Context is selected by goal, compatibility and current project evidence.
            var template = WorkspaceModuleTemplateStore.Find(moduleId);
            var registry = template == null ? WorkspaceSharedSkillCatalog.Load() : null;
            var selectedSkills = template == null ? null :
                WorkspaceModuleSkillSelector.Select(template, task, availableToolIds,
                    maxSkills).Skills;
            var filtered = SelectStructuralIndex(task, maxAssets);
            if (template != null)
                return new WorkspaceTaskContextSelection(moduleId, task, selectedSkills,
                    new WorkspaceKnowledgeCatalog(filtered).Find(task, maxAssets),
                    filtered.sourceRevision, filtered.truncated);
            return WorkspaceTaskContextRouter.Route(moduleId, task, registry,
                filtered, availableToolIds, maxSkills, maxAssets);
        }

        // Structural selection is independent of Skill selection. Continuous
        // Tasks already capture their own immutable Skill manifest.
        internal static string StructuralEvidence(string task, int maxAssets, int maxCharacters)
        {
            var index = SelectStructuralIndex(task, maxAssets);
            var facts = new WorkspaceKnowledgeCatalog(index).Find(task, maxAssets);
            return new WorkspaceTaskContextSelection(null, task, null, facts,
                index.sourceRevision, index.truncated).ToEvidenceText(maxCharacters);
        }

        private static WorkspaceKnowledgeIndex SelectStructuralIndex(string task, int maxAssets)
        {
            if (maxAssets < 1 || maxAssets > 32)
            {
                throw new ArgumentOutOfRangeException(nameof(maxAssets));
            }
            var index = HasIndex ? WorkspaceProjectIntelligence.Load() :
                new WorkspaceKnowledgeIndex
                {
                    projectId = WorkspaceProjectIdentity.ProjectId,
                    sourceRevision = "missing",
                    coverageNote = "No saved structural index; targeted evidence only.",
                    truncated = true
                };

            // Never pass stale facts to the Agent. A removed/moved/changed asset
            // is excluded until an explicit reindex; no invisible scan or writes.
            var upToDate = index.assets.Where(WorkspaceProjectIntelligence.IsCurrent)
                .ToList();
            var targeted = WorkspaceProjectIntelligence.FindRelevant(task,
                Math.Min(32, maxAssets * 3));
            var byId = upToDate.ToDictionary(x => x.id, StringComparer.Ordinal);
            foreach (var fact in targeted)
                byId[fact.id] = fact;
            var filtered = new WorkspaceKnowledgeIndex
            {
                projectId = index.projectId,
                generatedUtc = index.generatedUtc,
                sourceRevision = index.sourceRevision,
                totalCandidates = index.totalCandidates,
                indexedCount = byId.Count,
                coverageNote = index.coverageNote +
                    " Task-scoped targeted matches are read from current AssetDatabase.",
                truncated = index.truncated || upToDate.Count != index.assets.Count,
                assets = byId.Values.OrderBy(x => x.path, StringComparer.Ordinal).ToList()
            };
            return filtered;
        }

        internal static string OptionalEvidence(string moduleId, string task,
            IEnumerable<string> availableToolIds, int maxCharacters = 2600)
        {
            if (!HasIndex) return "";
            return Select(moduleId, task, availableToolIds).ToEvidenceText(maxCharacters);
        }

    }
}
