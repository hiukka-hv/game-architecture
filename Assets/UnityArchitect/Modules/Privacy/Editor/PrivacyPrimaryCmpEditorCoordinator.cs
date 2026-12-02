using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Systems.Privacy;

namespace UnityArchitect.Platforms.Unity.Privacy.Editor
{
    [InitializeOnLoad]
    public static class PrivacyPrimaryCmpEditorCoordinator
    {
        private static bool _scheduled;
        private static bool _synchronizing;
        private static PrivacyPrimaryCmpEditorAdapter[] _adapters;

        static PrivacyPrimaryCmpEditorCoordinator()
        {
            EditorApplication.projectChanged += HandleProjectChanged;
            ScheduleSynchronize();
        }

        public static UnityPrivacyConsentProviderFactoryAsset[]
            GetActiveProviders()
        {
            return PrivacyManagerEditorUtility.GetActiveProviders();
        }

        public static string[] Validate()
        {
            PrivacyConfiguration[] configurations =
                PrivacyManagerEditorUtility.GetActiveConfigurations();
            UnityPrivacyConsentProviderFactoryAsset[] active =
                GetActiveProviders();
            var errors = new List<string>();

            if (configurations.Length == 0)
            {
                errors.Add("No Privacy Configuration is referenced by a project scene.");
            }
            else if (configurations.Length > 1)
            {
                errors.Add(
                    "More than one Privacy Configuration is referenced by " +
                    "project scenes. Keep exactly one configuration active.");
            }

            bool flowEnabled = configurations.Length == 1 &&
                               configurations[0].ConsentFlowEnabled;

            if (flowEnabled && active.Length == 0)
            {
                errors.Add("Consent Flow is enabled, but no Primary CMP is active.");
            }
            else if (active.Length > 1)
            {
                errors.Add(
                    "More than one Primary CMP is active. Keep exactly one " +
                    "interactive provider in the selected configuration.");
            }

            if (configurations.Length == 1)
            {
                errors.AddRange(PrivacyManagerEditorUtility.ValidateConfiguration( configurations[0]));
            }

            PrivacyPrimaryCmpEditorAdapter[] adapters = GetAdapters();
            Type activeType = flowEnabled && active.Length == 1
                ? active[0].GetType()
                : null;

            for (int index = 0; index < adapters.Length; index++)
            {
                PrivacyPrimaryCmpEditorAdapter adapter = adapters[index];
                bool shouldBeActive = activeType == adapter.ProviderType;

                if (!adapter.TryValidateActiveState(shouldBeActive, out string error))
                {
                    errors.Add(error);
                }
            }

            return errors.ToArray();
        }

        public static void Synchronize()
        {
            if (_synchronizing ||
                EditorApplication.isPlayingOrWillChangePlaymode)
            {
                return;
            }

            _synchronizing = true;

            try
            {
                UnityPrivacyConsentProviderFactoryAsset[] active =
                    GetActiveProviders();
                Type activeType = active.Length == 1
                    ? active[0].GetType()
                    : null;
                PrivacyPrimaryCmpEditorAdapter[] adapters = GetAdapters();

                for (int index = 0; index < adapters.Length; index++)
                {
                    PrivacyPrimaryCmpEditorAdapter adapter = adapters[index];
                    adapter.ApplyActiveState(activeType == adapter.ProviderType);
                }
            }
            finally
            {
                _synchronizing = false;
            }
        }

        private static void ScheduleSynchronize()
        {
            if (_scheduled)
            {
                return;
            }

            _scheduled = true;
            EditorApplication.delayCall += () =>
            {
                _scheduled = false;
                Synchronize();
            };
        }

        private static void HandleProjectChanged()
        {
            PrivacyManagerEditorUtility.InvalidateProjectStateCache();
            ScheduleSynchronize();
        }

        private static PrivacyPrimaryCmpEditorAdapter[] GetAdapters()
        {
            if (_adapters != null)
            {
                return _adapters;
            }

            TypeCache.TypeCollection types =
                TypeCache.GetTypesDerivedFrom<
                    PrivacyPrimaryCmpEditorAdapter>();
            var adapters = new List<PrivacyPrimaryCmpEditorAdapter>();

            for (int index = 0; index < types.Count; index++)
            {
                Type type = types[index];

                if (type == null || type.IsAbstract ||
                    type.IsGenericTypeDefinition)
                {
                    continue;
                }

                if (Activator.CreateInstance(type) is
                    PrivacyPrimaryCmpEditorAdapter adapter)
                {
                    adapters.Add(adapter);
                }
            }

            adapters.Sort(
                (left, right) => string.Compare(
                    left.DisplayName,
                    right.DisplayName,
                    StringComparison.OrdinalIgnoreCase));
            _adapters = adapters.ToArray();
            return _adapters;
        }
    }
}
