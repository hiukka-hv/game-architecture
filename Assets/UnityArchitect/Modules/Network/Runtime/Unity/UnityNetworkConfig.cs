using System;
using UnityEngine;
using UnityArchitect.Systems.Network;

namespace UnityArchitect.Platforms.Unity.Network
{
    public enum UnityNetworkMode
    {
        Disabled,
        LocalInterface,
        BackendConnectivity
    }

    [CreateAssetMenu(
        fileName = "NetworkConfig",
        menuName = "Unity Architect/Network/Config")]
    public sealed class UnityNetworkConfig : ScriptableObject
    {
        [SerializeField]
        private UnityNetworkMode mode =
            UnityNetworkMode.Disabled;

        [SerializeField, Min(0.1f)]
        private float interfacePollIntervalSeconds = 1f;

        [SerializeField]
        private string connectivityEndpoint;

        [SerializeField, Min(0.1f)]
        private float connectivityTimeoutSeconds = 5f;

        [SerializeField, Range(100, 599)]
        private int expectedStatusCode = 204;

        [SerializeField, Min(0.1f)]
        private float onlineCheckIntervalSeconds = 30f;

        [SerializeField, Min(0.1f)]
        private float offlineRetryIntervalSeconds = 3f;

        public UnityNetworkMode Mode => mode;
        public float InterfacePollIntervalSeconds =>
            interfacePollIntervalSeconds;
        public string ConnectivityEndpoint =>
            connectivityEndpoint;
        public float ConnectivityTimeoutSeconds =>
            connectivityTimeoutSeconds;
        public int ExpectedStatusCode => expectedStatusCode;
        public float OnlineCheckIntervalSeconds =>
            onlineCheckIntervalSeconds;
        public float OfflineRetryIntervalSeconds =>
            offlineRetryIntervalSeconds;

        public void Validate()
        {
            if (!Enum.IsDefined(typeof(UnityNetworkMode), mode))
            {
                throw new InvalidOperationException(
                    $"Network mode '{mode}' is not supported.");
            }

            if (mode == UnityNetworkMode.Disabled)
            {
                return;
            }

            ValidatePositiveSeconds(
                interfacePollIntervalSeconds,
                "Interface poll interval");

            if (mode == UnityNetworkMode.LocalInterface)
            {
                return;
            }

            _ = CreateProbeOptions();
            _ = CreateMonitorOptions();
        }

        internal UnityNetworkStatusOptions CreateStatusOptions()
        {
            ValidatePositiveSeconds(
                interfacePollIntervalSeconds,
                "Interface poll interval");

            return new UnityNetworkStatusOptions(
                TimeSpan.FromSeconds(
                    interfacePollIntervalSeconds));
        }

        internal UnityConnectivityProbeOptions CreateProbeOptions()
        {
            if (!Uri.TryCreate(
                    connectivityEndpoint,
                    UriKind.Absolute,
                    out Uri endpoint))
            {
                throw new InvalidOperationException(
                    "Backend connectivity mode requires an absolute HTTP " +
                    "or HTTPS endpoint.");
            }

            ValidatePositiveSeconds(
                connectivityTimeoutSeconds,
                "Connectivity timeout");

            return new UnityConnectivityProbeOptions(
                endpoint,
                TimeSpan.FromSeconds(
                    connectivityTimeoutSeconds),
                expectedStatusCode);
        }

        internal ConnectivityMonitorOptions CreateMonitorOptions()
        {
            ValidatePositiveSeconds(
                onlineCheckIntervalSeconds,
                "Online check interval");
            ValidatePositiveSeconds(
                offlineRetryIntervalSeconds,
                "Offline retry interval");

            return new ConnectivityMonitorOptions(
                TimeSpan.FromSeconds(
                    onlineCheckIntervalSeconds),
                TimeSpan.FromSeconds(
                    offlineRetryIntervalSeconds));
        }

        private static void ValidatePositiveSeconds(
            float value,
            string fieldName)
        {
            if (float.IsNaN(value) ||
                float.IsInfinity(value) ||
                value <= 0f)
            {
                throw new InvalidOperationException(
                    $"{fieldName} must be a finite value greater than zero.");
            }
        }
    }
}
