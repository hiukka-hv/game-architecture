using System;
using System.IO;
using AppLovinMax.Scripts.IntegrationManager.Editor;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityArchitect.Platforms.Unity.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising.MAX.Editor
{
    internal sealed class MaxAdvertisingConsentAssetSaveProcessor :
        AssetModificationProcessor
    {
        private static string[] OnWillSaveAssets(string[] paths)
        {
            for (int index = 0; index < paths.Length; index++)
            {
                string path = paths[index];
                Type type = AssetDatabase.GetMainAssetTypeAtPath(path);

                if (type == typeof(AdvertisingConfiguration) ||
                    type == typeof(MaxAdvertisingProviderFactoryAsset))
                {
                    MaxAdvertisingConsentBuildSynchronizer.Synchronize();
                    break;
                }
            }

            return paths;
        }
    }
}
