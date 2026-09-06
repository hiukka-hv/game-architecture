using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityArchitect.Platforms.Unity.EditorUi;

namespace UnityArchitect.Platforms.Unity.Advertising.Editor
{
    public readonly struct AdvertisingConsentProviderEditorStatus
    {
        public bool IsSynchronized { get; }
        public bool CanRepair { get; }
        public string Message { get; }
        public string RepairLabel { get; }

        public AdvertisingConsentProviderEditorStatus(
            bool isSynchronized,
            string message,
            bool canRepair = true,
            string repairLabel = "Repair Consent Settings")
        {
            IsSynchronized = isSynchronized;
            CanRepair = canRepair;
            Message = message ?? string.Empty;
            RepairLabel = string.IsNullOrWhiteSpace(repairLabel)
                ? "Repair Consent Settings"
                : repairLabel.Trim();
        }
    }

    public interface IAdvertisingConsentProviderEditorIntegration
    {
        Type ProviderType { get; }

        AdvertisingConsentProviderEditorStatus GetStatus(
            UnityAdvertisingProviderFactoryAsset provider);

        void Repair(UnityAdvertisingProviderFactoryAsset provider);
    }

    internal static class
        AdvertisingConsentProviderEditorIntegrationRegistry
    {
        private static readonly Dictionary<Type,
                IAdvertisingConsentProviderEditorIntegration>
            Integrations = LoadIntegrations();

        private static readonly Dictionary<int,
                AdvertisingConsentProviderEditorStatus>
            StatusByProvider =
                new Dictionary<int,
                    AdvertisingConsentProviderEditorStatus>();

        static AdvertisingConsentProviderEditorIntegrationRegistry()
        {
            EditorApplication.projectChanged += Invalidate;
        }

        public static void DrawStatus(
            UnityAdvertisingProviderFactoryAsset provider)
        {
            if (provider == null ||
                !Integrations.TryGetValue(
                    provider.GetType(),
                    out IAdvertisingConsentProviderEditorIntegration
                        integration))
            {
                return;
            }

            AdvertisingConsentProviderEditorStatus status =
                GetStatus(provider, integration);
            EditorGUILayout.HelpBox(
                status.Message,
                status.IsSynchronized
                    ? MessageType.Info
                    : MessageType.Error);

            if (status.IsSynchronized || !status.CanRepair)
            {
                return;
            }

            using (new EditorGUI.DisabledScope(
                       EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (!EditorUiLayout.CompactButton(
                        "Repair",
                        EditorUiMetrics.StandardActionWidth,
                        status.RepairLabel))
                {
                    return;
                }

                try
                {
                    integration.Repair(provider);
                    Invalidate(provider);
                }
                catch (Exception exception)
                {
                    StatusByProvider[provider.GetInstanceID()] =
                        new AdvertisingConsentProviderEditorStatus(
                            false,
                            exception.Message,
                            true,
                            status.RepairLabel);
                }
            }
        }

        public static void Invalidate()
        {
            StatusByProvider.Clear();
        }

        private static void Invalidate(
            UnityAdvertisingProviderFactoryAsset provider)
        {
            if (provider != null)
            {
                StatusByProvider.Remove(provider.GetInstanceID());
            }
        }

        private static AdvertisingConsentProviderEditorStatus GetStatus(
            UnityAdvertisingProviderFactoryAsset provider,
            IAdvertisingConsentProviderEditorIntegration integration)
        {
            int instanceId = provider.GetInstanceID();

            if (StatusByProvider.TryGetValue(
                    instanceId,
                    out AdvertisingConsentProviderEditorStatus status))
            {
                return status;
            }

            try
            {
                status = integration.GetStatus(provider);
            }
            catch (Exception exception)
            {
                status = new AdvertisingConsentProviderEditorStatus(
                    false,
                    exception.Message);
            }

            StatusByProvider[instanceId] = status;
            return status;
        }

        private static Dictionary<Type,
            IAdvertisingConsentProviderEditorIntegration>
            LoadIntegrations()
        {
            var integrations = new Dictionary<Type,
                IAdvertisingConsentProviderEditorIntegration>();

            foreach (Type type in TypeCache.GetTypesDerivedFrom<
                         IAdvertisingConsentProviderEditorIntegration>())
            {
                if (type.IsAbstract || type.IsGenericTypeDefinition)
                {
                    continue;
                }

                IAdvertisingConsentProviderEditorIntegration integration;

                try
                {
                    integration = Activator.CreateInstance(type) as
                        IAdvertisingConsentProviderEditorIntegration;
                }
                catch (Exception exception)
                {
                    Debug.LogWarning(
                        $"Advertising consent Editor integration '{type.FullName}' could not be created: {exception.Message}");
                    continue;
                }

                if (integration == null ||
                    integration.ProviderType == null ||
                    integrations.ContainsKey(integration.ProviderType))
                {
                    continue;
                }

                integrations.Add(integration.ProviderType, integration);
            }

            return integrations;
        }
    }
}
