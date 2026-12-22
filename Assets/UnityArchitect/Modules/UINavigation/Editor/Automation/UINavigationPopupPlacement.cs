using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal static class UINavigationPopupPlacement
    {
        private const string GameRoot = "Assets/Game/";
        private static readonly Regex PascalCase = new Regex("^[A-Z][A-Za-z0-9]*$");
        private static readonly HashSet<string> CatchAll = new HashSet<string>(StringComparer.Ordinal)
        {
            "Popups", "Scripts", "Common", "Misc", "Managers", "Helpers", "Custom", "Overrides", "UI"
        };

        public static string PrefabPath(string functionFolder, string popupName) =>
            $"{functionFolder.TrimEnd('/')}/Prefabs/{popupName}.prefab";

        public static string Validate(string functionFolder, string popupName)
        {
            if (string.IsNullOrEmpty(popupName) || !PascalCase.IsMatch(popupName))
            {
                return $"D1: the popup name '{popupName}' must be PascalCase letters and digits.";
            }

            string folder = (functionFolder ?? string.Empty).Replace('\\', '/').TrimEnd('/');
            if (!folder.StartsWith(GameRoot, StringComparison.Ordinal))
            {
                return $"D13: '{folder}' is not a folder under {GameRoot}<Project>/<Scene>/<Function>.";
            }

            string[] segments = folder.Substring(GameRoot.Length).Split('/');
            if (segments.Length < 2)
            {
                return $"D13: '{folder}' needs at least a project and a scene or function folder.";
            }

            foreach (string segment in segments)
            {
                if (!PascalCase.IsMatch(segment))
                {
                    return $"D1: folder '{segment}' in '{folder}' is not PascalCase.";
                }

                if (CatchAll.Contains(segment))
                {
                    return $"D13/D16: a popup lives in the folder of its function, never in '{segment}'.";
                }
            }

            return null;
        }
    }
}
