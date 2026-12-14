using System.IO;
using System.Linq;
using UnityEditor.Compilation;

namespace UnityArchitect.Platforms.Unity.Automation.Editor
{
    internal static partial class UnityAutomationRequestProcessor
    {
        private static void OnCompilationStarted(object context)
        {
            if (!Store.TryReadActive(
                    out UnityAutomationProtocol.ActiveState active,
                    out _) ||
                active.Request == null ||
                (active.Stage != UnityAutomationProtocol.ImportingStage &&
                 active.Stage !=
                 UnityAutomationProtocol.AwaitingCompilationStage))
            {
                return;
            }

            active.MarkCompilationStarted();
            Store.WriteActive(active);
        }

        private static void OnAssemblyCompilationFinished(string assemblyPath, CompilerMessage[] messages)
        {
            if (!Store.TryReadActive(
                    out UnityAutomationProtocol.ActiveState active,
                    out _) ||
                active.Request == null ||
                active.Stage != UnityAutomationProtocol.CompilingStage)
            {
                return;
            }

            string assembly =
                Path.GetFileNameWithoutExtension(assemblyPath);
            active.AddDiagnostics(
                messages.Select(
                    message =>
                        new UnityAutomationProtocol.CompilerDiagnostic(
                            assembly,
                            message.type.ToString(),
                            NormalizeDiagnosticPath(message.file),
                            message.line,
                            message.column,
                            message.message)));
            Store.WriteActive(active);
        }

        private static void OnCompilationFinished(object context)
        {
            if (!Store.TryReadActive(
                    out UnityAutomationProtocol.ActiveState active,
                    out _) ||
                active.Request == null ||
                active.Stage != UnityAutomationProtocol.CompilingStage)
            {
                return;
            }

            active.MarkAwaitingReload();
            Store.WriteActive(active);
        }

        private static string NormalizeDiagnosticPath(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return string.Empty;
            }

            return path.Replace('\\', '/');
        }
    }
}
