using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Callbacks;
using UnityEngine;
using UnityArchitect.Systems.UINavigation;

namespace UnityArchitect.Platforms.Unity.UINavigation.Editor
{
    internal static partial class UINavigationPopupAuthoringCoordinator
    {
        private static bool TryReadPending(out PendingData pending)
        {
            string json = SessionState.GetString(PendingKey, string.Empty);

            if (string.IsNullOrEmpty(json))
            {
                pending = null;
                return false;
            }

            pending = JsonUtility.FromJson<PendingData>(json);
            return pending != null;
        }

        private static void WritePending(PendingData pending)
        {
            SessionState.SetString(PendingKey, JsonUtility.ToJson(pending));
        }

        private static void ClearPending()
        {
            SessionState.EraseString(PendingKey);
        }
    }
}
