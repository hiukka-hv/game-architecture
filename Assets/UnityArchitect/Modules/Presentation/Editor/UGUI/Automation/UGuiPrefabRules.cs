using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace UnityArchitect.Platforms.Unity.UGUI.Presentation.Editor
{
    internal static class UGuiPrefabRules
    {
        private const float MinimumTapSize = 90f;
        private static readonly Regex PascalCase = new Regex("^[A-Z][A-Za-z0-9]*$");
        private static readonly HashSet<string> DefaultNames = new HashSet<string>(StringComparer.Ordinal)
        {
            "GameObject", "Image", "RawImage", "Text", "Button", "Panel", "Toggle", "Slider", "Scrollbar",
            "Dropdown", "InputField", "Canvas"
        };

        public static IReadOnlyList<UGuiRuleFinding> Check(GameObject root)
        {
            var findings = new List<UGuiRuleFinding>();
            Add(findings, "F16", UGuiLayoutChecks.StretchedImages(root), "art not in its sprite's proportions");
            Add(findings, "F25", UGuiLayoutChecks.UnstyledTexts(root), "text without a style binding");
            CheckNames(root, findings);
            CheckScale(root, findings);
            CheckTapSize(root, findings);
            return findings;
        }

        private static void CheckNames(GameObject root, List<UGuiRuleFinding> findings)
        {
            HashSet<Transform> namedByUnity = NamedByUnity(root);
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (namedByUnity.Contains(child))
                {
                    continue;
                }

                if (!PascalCase.IsMatch(child.name))
                {
                    findings.Add(new UGuiRuleFinding("D29", PathOf(child, root), "name is not PascalCase"));
                }
                else if (DefaultNames.Contains(child.name))
                {
                    findings.Add(new UGuiRuleFinding("F38", PathOf(child, root), "Unity default name, not a role"));
                }
            }
        }

        private static HashSet<Transform> NamedByUnity(GameObject root)
        {
            var parts = new HashSet<Transform>();
            foreach (Dropdown dropdown in root.GetComponentsInChildren<Dropdown>(true))
            {
                AddTree(dropdown.template, parts);
            }

            foreach (TMP_Dropdown dropdown in root.GetComponentsInChildren<TMP_Dropdown>(true))
            {
                AddTree(dropdown.template, parts);
            }

            foreach (Selectable selectable in root.GetComponentsInChildren<Selectable>(true))
            {
                if (selectable is Slider || selectable is Scrollbar)
                {
                    foreach (Transform child in selectable.transform)
                    {
                        AddTree(child, parts);
                    }
                }
            }

            return parts;
        }

        private static void AddTree(Transform top, HashSet<Transform> parts)
        {
            if (top != null)
            {
                parts.UnionWith(top.GetComponentsInChildren<Transform>(true));
            }
        }

        private static void CheckScale(GameObject root, List<UGuiRuleFinding> findings)
        {
            foreach (RectTransform rect in root.GetComponentsInChildren<RectTransform>(true))
            {
                bool rootCanvas = rect.transform == root.transform && rect.GetComponent<Canvas>() != null;
                if (!rootCanvas && rect.localScale != Vector3.one)
                {
                    findings.Add(new UGuiRuleFinding(
                        "F34", PathOf(rect, root), $"scale {rect.localScale}, size must come from the rect"));
                }
            }
        }

        private static void CheckTapSize(GameObject root, List<UGuiRuleFinding> findings)
        {
            foreach (Selectable selectable in root.GetComponentsInChildren<Selectable>(true))
            {
                Rect rect = ((RectTransform)selectable.transform).rect;
                bool measured = rect.width > 0f && rect.height > 0f;
                if (measured && (rect.width < MinimumTapSize || rect.height < MinimumTapSize))
                {
                    findings.Add(new UGuiRuleFinding(
                        "F30", PathOf(selectable.transform, root),
                        $"tap area {rect.width:0}x{rect.height:0}, needs about 100x100"));
                }
            }
        }

        private static void Add(List<UGuiRuleFinding> findings, string code, IEnumerable<string> paths, string issue)
        {
            foreach (string path in paths)
            {
                findings.Add(new UGuiRuleFinding(code, path, issue));
            }
        }

        private static string PathOf(Transform transform, GameObject root)
        {
            if (transform == root.transform)
            {
                return root.name;
            }

            string path = transform.name;
            for (Transform parent = transform.parent; parent != null && parent != root.transform;
                 parent = parent.parent)
            {
                path = parent.name + "/" + path;
            }

            return path;
        }
    }
}
