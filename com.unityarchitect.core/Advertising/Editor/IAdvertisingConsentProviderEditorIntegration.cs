using System;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    /// <summary>
    /// Editor hook that checks and repairs the project setup a consent provider needs.
    /// </summary>
    public interface IAdvertisingConsentProviderEditorIntegration
    {
        /// <summary>Gets the provider type this integration handles.</summary>
        Type ProviderType { get; }

        /// <summary>Reports whether the project setup is complete.</summary>
        AdvertisingConsentProviderEditorStatus GetStatus(UnityAdvertisingProviderFactoryAsset provider);

        /// <summary>Fixes the project setup for the provider.</summary>
        void Repair(UnityAdvertisingProviderFactoryAsset provider);
    }
}
