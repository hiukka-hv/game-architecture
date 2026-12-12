using System;
using System.Collections.Generic;
using UnityEditor.Compilation;
using UnityArchitect.Core.Modules;

namespace Game.Editor
{
    internal static partial class ArchitectureProjectAnalyzer
    {
        internal static string GetAssemblyBoundaryIssue(
            string source, string reference, bool editorOnly)
        {
            if (editorOnly)
            {
                return null;
            }

            if (reference.EndsWith(".Editor", StringComparison.Ordinal) ||
                reference.IndexOf(".Editor.", StringComparison.Ordinal) >= 0)
            {
                return "Runtime assembly references an Editor assembly.";
            }

            int sourceLayer = GetAssemblyLayer(source);
            int referenceLayer = GetAssemblyLayer(reference);
            if (sourceLayer >= 0 && referenceLayer > sourceLayer)
            {
                return "Architecture dependency direction is reversed.";
            }

            if (sourceLayer <= 1 && sourceLayer >= 0 &&
                (reference.StartsWith("UnityEngine", StringComparison.Ordinal) ||
                 reference.StartsWith("UnityEditor", StringComparison.Ordinal)))
            {
                return "Engine-independent assembly references Unity API.";
            }

            return null;
        }

        private static int GetAssemblyLayer(string name)
        {
            if (name == "UnityArchitect.Core" ||
                name.StartsWith("UnityArchitect.Core.", StringComparison.Ordinal))
            {
                return 0;
            }
            if (name.StartsWith("UnityArchitect.Systems.", StringComparison.Ordinal))
            {
                return 1;
            }
            if (name.StartsWith("UnityArchitect.Platforms.Unity.", StringComparison.Ordinal))
            {
                return 2;
            }
            if (name == "UnityArchitect.GameFlow" ||
                name.StartsWith("UnityArchitect.GameFlow.", StringComparison.Ordinal))
            {
                return 3;
            }
            if (name == "UnityArchitect.Game" ||
                name.StartsWith("UnityArchitect.Game.", StringComparison.Ordinal))
            {
                return 4;
            }
            return -1;
        }

        private static void ValidateDependencyBoundaries(List<ArchitectureValidationResult> results)
        {
            ValidateAssemblyBoundaries(results);
            ValidateModuleDependencies(results);
        }

        private static void ValidateAssemblyBoundaries(List<ArchitectureValidationResult> results)
        {
            Assembly[] assemblies = CompilationPipeline.GetAssemblies();
            int checkedReferences = 0;
            int assemblyFailures = 0;
            for (int index = 0; index < assemblies.Length; index++)
            {
                Assembly assembly = assemblies[index];
                if (GetAssemblyLayer(assembly.name) < 0)
                {
                    continue;
                }

                bool editorOnly = (assembly.flags & AssemblyFlags.EditorAssembly) != 0;
                foreach (Assembly reference in assembly.assemblyReferences)
                {
                    checkedReferences++;
                    string issue = GetAssemblyBoundaryIssue(assembly.name, reference.name, editorOnly);
                    if (issue == null)
                    {
                        continue;
                    }

                    assemblyFailures++;
                    results.Add(new ArchitectureValidationResult(false,
                        "Assembly Dependency: " + assembly.name,
                        issue + " Reference: " + reference.name, null));
                }
            }

            results.Add(new ArchitectureValidationResult(assemblyFailures == 0,
                "Assembly Dependency Graph",
                $"Checked {checkedReferences} compiled references; {assemblyFailures} violation(s).",
                null));
        }

        private static void ValidateModuleDependencies(List<ArchitectureValidationResult> results)
        {
            ArchitectureModuleInfo[] modules = CollectModules();
            HashSet<string> discovered = new HashSet<string>(StringComparer.Ordinal);
            foreach (ArchitectureModuleInfo module in modules)
            {
                discovered.Add(module.TypeName);
            }

            int captured = 0;
            int notInspectable = 0;
            int moduleFailures = 0;
            Dictionary<string, List<string>> graph =
                new Dictionary<string, List<string>>(StringComparer.Ordinal);

            foreach (ArchitectureModuleInfo module in modules)
            {
                if (module.DependencyStatus != "Captured")
                {
                    notInspectable++;
                    if (module.DependencyStatus.StartsWith("Unavailable", StringComparison.Ordinal))
                    {
                        moduleFailures++;
                        results.Add(new ArchitectureValidationResult(false,
                            "Module Dependency: " + module.DisplayName,
                            "Dependencies could not be inspected: " + module.DependencyStatus, null));
                    }
                    continue;
                }

                captured++;
                List<string> edges = new List<string>();
                graph[module.TypeName] = edges;
                moduleFailures += CollectModuleEdges(module, discovered, edges, results);
            }

            moduleFailures += ReportModuleCycles(graph, results);
            results.Add(new ArchitectureValidationResult(moduleFailures == 0,
                "Module Dependency Graph",
                $"Captured {captured} module(s); {notInspectable} require runtime composition or inspection; " +
                $"{moduleFailures} issue(s).", null));
        }

        /// <summary>Adds the valid dependencies of one module to the edge list and returns the issue count.</summary>
        private static int CollectModuleEdges(ArchitectureModuleInfo module, HashSet<string> discovered,
            List<string> edges, List<ArchitectureValidationResult> results)
        {
            int failures = 0;
            HashSet<string> distinct = new HashSet<string>(StringComparer.Ordinal);
            foreach (string dependency in module.Dependencies)
            {
                string issue = null;
                if (string.IsNullOrEmpty(dependency) || dependency == "<null>")
                {
                    issue = "Null module dependency.";
                }
                else if (dependency == module.TypeName)
                {
                    issue = "Module depends on itself.";
                }
                else if (!distinct.Add(dependency))
                {
                    issue = "Duplicate module dependency: " + dependency;
                }
                else if (!discovered.Contains(dependency))
                {
                    issue = "Module dependency is not compiled: " + dependency;
                }
                else
                {
                    edges.Add(dependency);
                }

                if (issue != null)
                {
                    failures++;
                    results.Add(new ArchitectureValidationResult(false,
                        "Module Dependency: " + module.DisplayName, issue, null));
                }
            }
            return failures;
        }

        private static int ReportModuleCycles(
            Dictionary<string, List<string>> graph, List<ArchitectureValidationResult> results)
        {
            Dictionary<string, int> states = new Dictionary<string, int>(StringComparer.Ordinal);
            HashSet<string> cycleNodes = new HashSet<string>(StringComparer.Ordinal);
            foreach (string name in graph.Keys)
            {
                VisitModuleDependencies(name, graph, states, cycleNodes);
            }
            foreach (string name in cycleNodes)
            {
                results.Add(new ArchitectureValidationResult(false,
                    "Module Dependency: " + name, "Cyclic module dependency detected.", null));
            }
            return cycleNodes.Count;
        }

        private static void VisitModuleDependencies(string name,
            IReadOnlyDictionary<string, List<string>> graph,
            Dictionary<string, int> states, HashSet<string> cycleNodes)
        {
            if (states.TryGetValue(name, out int state))
            {
                return;
            }

            states[name] = 1;
            foreach (string dependency in graph[name])
            {
                if (!graph.ContainsKey(dependency))
                {
                    continue;
                }
                if (states.TryGetValue(dependency, out int dependencyState) && dependencyState == 1)
                {
                    cycleNodes.Add(name);
                    cycleNodes.Add(dependency);
                }
                else if (dependencyState == 0)
                {
                    VisitModuleDependencies(dependency, graph, states, cycleNodes);
                }
            }
            states[name] = 2;
        }
    }
}
