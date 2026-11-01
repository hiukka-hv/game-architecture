using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityAIWorkspace.Editor
{
    // Explicit per-Workspace dynamic font. No project settings or global Editor preferences change.
    internal static class WorkspaceTypography
    {
        private static Font workspaceFont;
        private static bool resolved;
        private static bool reported;

        private static Font WorkspaceFont
        {
            get
            {
                if (resolved) return workspaceFont;
                resolved = true;
                try
                {
                    var installed = Font.GetOSInstalledFontNames();
                    if (installed != null && installed.Length > 0)
                    {
                        var preferred = new[] { "Segoe UI", "Arial", "Inter",
                            "Roboto", "Liberation Sans", "DejaVu Sans" };
                        var name = preferred.Select(wanted =>
                            installed.FirstOrDefault(actual =>
                                string.Equals(actual, wanted, StringComparison.OrdinalIgnoreCase)))
                            .FirstOrDefault(found => !string.IsNullOrWhiteSpace(found));
                        if (string.IsNullOrWhiteSpace(name)) name = installed[0];
                        workspaceFont = Font.CreateDynamicFontFromOSFont(name, 14);
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[Unity AI Workspace] Could not initialize dynamic OS font: " +
                        ex.GetType().Name + ": " + ex.Message);
                }
                if (workspaceFont == null)
                    workspaceFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (workspaceFont == null)
                    Debug.LogError("[Unity AI Workspace] No usable UI Toolkit font could be resolved.");
                return workspaceFont;
            }
        }

        internal static void ApplyTo(VisualElement element)
        {
            if (element == null) return;
            element.style.unityTextGenerator =
                new StyleEnum<TextGeneratorType>(TextGeneratorType.Standard);
            var font = WorkspaceFont;
            if (font != null)
                element.style.unityFontDefinition =
                    new StyleFontDefinition(FontDefinition.FromFont(font));
        }

        internal static void ApplyTree(VisualElement root)
        {
            if (root == null) return;
            ApplyTo(root);
            foreach (var node in root.Query<TextElement>().ToList())
                ApplyTo(node);
            // Unity 6.3 supports this directly on TextField.textEdition:
            // hints are visible while idle, and disappear when editing starts.
            foreach (var field in root.Query<TextField>().ToList())
                field.textEdition.hidePlaceholderOnFocus = true;
        }

        // One-time non-mutating diagnosis; checks resolved UI style, not visual glyph output.
        internal static void Report(VisualElement root)
        {
            if (reported || root == null || root.panel == null) return;
            reported = true;
            var all = root.Query<TextElement>().ToList();
            var first = all.FirstOrDefault(node => !string.IsNullOrWhiteSpace(node.text));
            var font = WorkspaceFont;
            var sample = first == null ? "none" :
                first.GetType().Name + ", textLength=" + first.text.Length +
                ", size=" + first.resolvedStyle.fontSize +
                ", width=" + first.resolvedStyle.width +
                ", height=" + first.resolvedStyle.height +
                ", visibility=" + first.resolvedStyle.visibility +
                ", opacity=" + first.resolvedStyle.opacity;
            Debug.Log("[Unity AI Workspace] UITK text diagnostics: nodes=" + all.Count +
                ", font=" + (font == null ? "MISSING" : font.name) +
                ", dynamic=" + (font != null && font.dynamic) +
                ", sample=" + sample +
                ". Visual glyph rendering still requires EditorWindow inspection.");
        }
    }
}
