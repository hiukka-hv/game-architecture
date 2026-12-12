using System;
using UnityEngine;

namespace Game.Persistent.Network
{
    [CreateAssetMenu(
        fileName = "ConnectivityAccessPolicy",
        menuName = "Game/Network/Connectivity Access Policy")]
    public sealed class ConnectivityAccessPolicy : ScriptableObject
    {
        public enum AccessMode
        {
            OfflineCapable = 0,
            OnlinePreferred = 1,
            OnlineRequired = 2
        }

        public enum ValidationMode
        {
            LocalInterface = 0,
            ActiveProbe = 1
        }

        [SerializeField]
        private AccessMode accessMode = AccessMode.OfflineCapable;

        [SerializeField]
        private ValidationMode validationMode = ValidationMode.LocalInterface;

        public AccessMode Access => accessMode;
        public ValidationMode Validation => validationMode;

        public void Validate()
        {
            if (!Enum.IsDefined(typeof(AccessMode), accessMode))
            {
                throw new InvalidOperationException(
                    $"Connectivity access mode '{accessMode}' is not supported.");
            }

            if (!Enum.IsDefined(
                    typeof(ValidationMode),
                    validationMode))
            {
                throw new InvalidOperationException(
                    $"Connectivity validation mode '{validationMode}' is not supported.");
            }
        }
    }
}
