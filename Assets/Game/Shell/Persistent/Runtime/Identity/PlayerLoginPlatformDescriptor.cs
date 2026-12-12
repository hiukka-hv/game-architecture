using System;
using UnityEngine;

namespace Game.Persistent
{
    /// <summary>Immutable identity and execution mapping. A null player platform denotes the Editor.</summary>
    public sealed class PlayerLoginPlatformDescriptor
    {
        public PlayerLoginPlatformDescriptor(string id, string displayName, RuntimePlatform? playerPlatform = null)
        {
            GameLoginProviderCatalog.ValidateId(id, "Login platform ID");
            if (string.IsNullOrWhiteSpace(displayName) || displayName.Length > 128 ||
                displayName != displayName.Trim())
            {
                throw new ArgumentException("Platform display name must be unpadded and 1-128 characters.",
                    nameof(displayName));
            }
            if (playerPlatform.HasValue && (!Enum.IsDefined(typeof(RuntimePlatform), playerPlatform.Value) ||
                playerPlatform == RuntimePlatform.OSXEditor || playerPlatform == RuntimePlatform.WindowsEditor ||
                playerPlatform == RuntimePlatform.LinuxEditor))
            {
                throw new ArgumentException("Use a defined player platform, or null for Editor execution.",
                    nameof(playerPlatform));
            }
            Id = id;
            DisplayName = displayName;
            PlayerPlatform = playerPlatform;
        }

        public string Id { get; }
        public string DisplayName { get; }
        public RuntimePlatform? PlayerPlatform { get; }
        public bool IsEditor => !PlayerPlatform.HasValue;
    }
}
