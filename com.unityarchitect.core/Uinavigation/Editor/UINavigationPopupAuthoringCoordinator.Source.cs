using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Callbacks;
using UnityEngine;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal static partial class UINavigationPopupAuthoringCoordinator
    {
        private static string BuildScriptSource(PendingData pending, int scriptIndex)
        {
            UINavigationPopupAuthoringMode mode =
                (UINavigationPopupAuthoringMode)pending.Mode;

            if (mode == UINavigationPopupAuthoringMode.CustomTarget)
            {
                return BuildCustomTargetSource(pending);
            }

            if (mode != UINavigationPopupAuthoringMode.Mvp ||
                pending.ScriptClassNames == null ||
                pending.ScriptClassNames.Length != 3)
            {
                throw new InvalidOperationException("Pending popup script generation state is invalid.");
            }

            switch (scriptIndex)
            {
                case 0:
                    return BuildMvpViewSource(pending);
                case 1:
                    return BuildMvpPresenterSource(pending);
                case 2:
                    return BuildMvpBinderSource(pending);
                default:
                    throw new ArgumentOutOfRangeException(nameof(scriptIndex));
            }
        }

        private static string BuildCustomTargetSource(PendingData pending)
        {
            StringBuilder source = new StringBuilder();
            source.AppendLine("using UnityArchitect.Platforms.Unity.UINavigation;");
            source.AppendLine();
            string indent = AppendNamespaceOpen(source, pending);
            source.Append(indent)
                .Append("public sealed class ")
                .Append(pending.ScriptClassNames[0])
                .AppendLine(" : UnityUINavigationPopup");
            source.Append(indent).AppendLine("{");
            source.Append(indent).AppendLine("}");
            AppendNamespaceClose(source, pending);
            return source.ToString();
        }

        private static string BuildMvpViewSource(PendingData pending)
        {
            string className = pending.ScriptClassNames[0];
            StringBuilder source = new StringBuilder();
            source.AppendLine("using UnityEngine;");
            source.AppendLine("using UnityArchitect.Platforms.Unity.MVP;");
            source.AppendLine();
            string indent = AppendNamespaceOpen(source, pending);
            source.Append(indent)
                .Append("public sealed class ")
                .Append(className)
                .AppendLine(" : MonoBehaviour, IPresenterView");
            source.Append(indent).AppendLine("{");
            source.Append(indent).AppendLine("}");
            AppendNamespaceClose(source, pending);
            return source.ToString();
        }

        private static string BuildMvpPresenterSource(PendingData pending)
        {
            string viewName = pending.ScriptClassNames[0];
            string presenterName = pending.ScriptClassNames[1];
            StringBuilder source = new StringBuilder();
            source.AppendLine("using UnityArchitect.Platforms.Unity.MVP;");
            source.AppendLine();
            string indent = AppendNamespaceOpen(source, pending);
            source.Append(indent)
                .Append("public sealed class ")
                .Append(presenterName)
                .Append(" : Presenter<")
                .Append(viewName)
                .AppendLine(">");
            source.Append(indent).AppendLine("{");
            source.Append(indent).Append("    public ")
                .Append(presenterName).AppendLine("(");
            source.Append(indent).Append("        ")
                .Append(viewName).AppendLine(" view) : base(view)");
            source.Append(indent).AppendLine("    {");
            source.Append(indent).AppendLine("    }");
            source.AppendLine();
            source.Append(indent).AppendLine("    protected override void OnActivate()");
            source.Append(indent).AppendLine("    {");
            source.Append(indent).AppendLine("    }");
            source.AppendLine();
            source.Append(indent).AppendLine("    protected override void OnDeactivate()");
            source.Append(indent).AppendLine("    {");
            source.Append(indent).AppendLine("    }");
            source.Append(indent).AppendLine("}");
            AppendNamespaceClose(source, pending);
            return source.ToString();
        }

        private static string BuildMvpBinderSource(PendingData pending)
        {
            string viewName = pending.ScriptClassNames[0];
            string presenterName = pending.ScriptClassNames[1];
            string binderName = pending.ScriptClassNames[2];
            StringBuilder source = new StringBuilder();
            source.AppendLine("using System;");
            source.AppendLine("using UnityEngine;");
            source.AppendLine("using UnityArchitect.Platforms.Unity.MVP;");
            source.AppendLine();
            string indent = AppendNamespaceOpen(source, pending);
            source.Append(indent).Append("public sealed class ")
                .Append(binderName).AppendLine(" : PresenterBinder");
            source.Append(indent).AppendLine("{");
            source.Append(indent).AppendLine("    [SerializeField]");
            source.Append(indent).Append("    private ")
                .Append(viewName).AppendLine(" view;");
            source.AppendLine();
            source.Append(indent).AppendLine("    protected override IPresenter CreatePresenter(");
            source.Append(indent).AppendLine("        IServiceProvider serviceProvider)");
            source.Append(indent).AppendLine("    {");
            source.Append(indent).AppendLine("        if (view == null)");
            source.Append(indent).AppendLine("        {");
            source.Append(indent).AppendLine("            throw new InvalidOperationException(");
            source.Append(indent).AppendLine("                \"Popup View is not assigned.\");");
            source.Append(indent).AppendLine("        }");
            source.AppendLine();
            source.Append(indent).Append("        return new ")
                .Append(presenterName).AppendLine("(view);");
            source.Append(indent).AppendLine("    }");
            source.Append(indent).AppendLine("}");
            AppendNamespaceClose(source, pending);
            return source.ToString();
        }

        private static string AppendNamespaceOpen(StringBuilder source, PendingData pending)
        {
            if (string.IsNullOrEmpty(pending.ScriptNamespace))
            {
                return string.Empty;
            }

            source.Append("namespace ")
                .AppendLine(pending.ScriptNamespace);
            source.AppendLine("{");
            return "    ";
        }

        private static void AppendNamespaceClose(StringBuilder source, PendingData pending)
        {
            if (!string.IsNullOrEmpty(pending.ScriptNamespace))
            {
                source.AppendLine("}");
            }
        }
    }
}
