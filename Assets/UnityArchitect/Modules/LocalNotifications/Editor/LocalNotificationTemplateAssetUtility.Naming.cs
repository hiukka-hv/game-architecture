using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEditor;
using UnityArchitect.Platforms.Unity.EditorUi;
using UnityEngine;
using Object = UnityEngine.Object;

namespace UnityArchitect.Platforms.Unity.LocalNotifications.Editor
{
    internal static partial class LocalNotificationTemplateAssetUtility
    {
        internal static string SuggestNotificationId(string value)
        {
            string source = StripNotificationSuffix(value);
            var builder = new StringBuilder(source.Length + 8);

            for (int index = 0; index < source.Length; index++)
            {
                char current = source[index];
                if (!char.IsLetterOrDigit(current))
                {
                    AppendSeparator(builder);
                    continue;
                }

                bool isUpper = char.IsUpper(current);
                if (isUpper && builder.Length > 0)
                {
                    char previousSource = source[index - 1];
                    bool previousLowerOrDigit =
                        char.IsLower(previousSource) ||
                        char.IsDigit(previousSource);
                    bool acronymBoundary =
                        char.IsUpper(previousSource) &&
                        index + 1 < source.Length &&
                        char.IsLower(source[index + 1]);

                    if (previousLowerOrDigit || acronymBoundary)
                    {
                        AppendSeparator(builder);
                    }
                }

                builder.Append(char.ToLowerInvariant(current));
            }

            string result = builder.ToString().Trim('_');
            if (result.Length == 0)
            {
                result = "notification";
            }

            if (result.Length > LocalNotificationTemplate.MaximumIdLength)
            {
                result = result.Substring(0, LocalNotificationTemplate.MaximumIdLength).TrimEnd('_');
            }

            return result;
        }

        private static string GetDisplayName(string value)
        {
            string stripped = StripNotificationSuffix(value);
            string displayName = ObjectNames.NicifyVariableName(stripped);
            return string.IsNullOrWhiteSpace(displayName)
                ? "Notification"
                : displayName.Trim();
        }

        private static string StripNotificationSuffix(string value)
        {
            string result = string.IsNullOrWhiteSpace(value)
                ? "Notification"
                : value.Trim();
            string[] suffixes =
            {
                "NotificationTemplate",
                "Notification Template",
                "Notification"
            };

            for (int index = 0; index < suffixes.Length; index++)
            {
                string suffix = suffixes[index];
                if (result.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) && result.Length > suffix.Length)
                {
                    return result.Substring(0, result.Length - suffix.Length).Trim();
                }
            }

            return result;
        }

        private static void AppendSeparator(StringBuilder builder)
        {
            if (builder.Length > 0 && builder[builder.Length - 1] != '_')
            {
                builder.Append('_');
            }
        }
    }
}
