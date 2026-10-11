using System;
using UnityEngine;
using UnityArchitect.Systems.Threading;

namespace Game.Persistent
{
    [CreateAssetMenu(fileName = "UnityCloudCodeLookupConfig", menuName = "Game/Cloud/Lookup/Unity Cloud Code")]
    public sealed class UnityCloudCodeProgressLookupConfig : PlayerProgressLookupConfig
    {
        [SerializeField, Tooltip("Name of the deployed C# Cloud Code module in the owning cloud environment.")]
        private string moduleName = string.Empty;

        [SerializeField, Tooltip("Public CloudCodeFunction endpoint name.")]
        private string functionName = "Lookup";

        public string ModuleName => moduleName;
        public string FunctionName => functionName;

        internal static void ValidateRoute(string module, string function)
        {
            ValidateName(module, "Module Name");
            ValidateName(function, "Function Name");
        }

        private static void ValidateName(string value, string label)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > 50)
            {
                throw new InvalidOperationException(label + " requires 1 to 50 ASCII letters, digits, '_' or '-'.");
            }
            foreach (char character in value)
            {
                if (!(character >= 'a' && character <= 'z') && !(character >= 'A' && character <= 'Z') &&
                    !(character >= '0' && character <= '9') && character != '_' && character != '-')
                {
                    throw new InvalidOperationException(label + " contains an unsupported character.");
                }
            }
        }

        public override void Validate(PlayerProgressCloudConfig cloud)
        {
            if (cloud == null)
            {
                throw new ArgumentNullException(nameof(cloud));
            }
            if (!(cloud is UnityPlayerProgressCloudConfig))
            {
                throw new InvalidOperationException("Unity Cloud Code lookup requires a Unity cloud configuration.");
            }
            ValidateRoute(moduleName, functionName);
        }

        public override IPlayerProgressQaLookupProvider CreateProvider(PlayerProgressCloudConfig cloud,
            PlayerCloudRuntime runtime, IMainThreadDispatcher dispatcher)
        {
            Validate(cloud);
            UnityPlayerProgressCloudConfig unityCloud = (UnityPlayerProgressCloudConfig)cloud;
            return new UnityCloudCodeProgressQaLookupProvider(runtime, dispatcher, moduleName, functionName,
                unityCloud.CaptureCapacity(), unityCloud.CaptureTiming());
        }
    }
}
