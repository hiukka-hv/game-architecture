using System;
using System.IO;
using AppLovinMax.Scripts.IntegrationManager.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX.Editor
{
    [InitializeOnLoad]
    internal static class MaxAdvertisingConsentStartupSynchronizer
    {
        static MaxAdvertisingConsentStartupSynchronizer()
        {
            EditorApplication.update += SynchronizeWhenEditorIsReady;
        }

        private static void SynchronizeWhenEditorIsReady()
        {
            if (EditorUiProperty.IsAuthoringBusy())
            {
                return;
            }

            EditorApplication.update -= SynchronizeWhenEditorIsReady;

            try
            {
                MaxAdvertisingConsentBuildSynchronizer.Synchronize();
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    "MAX Advertising consent settings could not be " +
                    $"synchronized after reload: {exception.Message}");
            }
        }
    }
}
