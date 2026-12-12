using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Persistent
{
    /// <summary>Validated platform metadata. Registration does not enable a login or grant SDK support.</summary>
    public sealed class PlayerLoginPlatformCatalog
    {
        public const string EditorId = "editor";
        public const string AndroidId = "android";
        public const string IosId = "ios";
        public const string WindowsId = "windows";
        public const string MacosId = "macos";
        public const string LinuxId = "linux";
        public const string WebglId = "webgl";

        private readonly Dictionary<string, PlayerLoginPlatformDescriptor> _byId =
            new Dictionary<string, PlayerLoginPlatformDescriptor>(StringComparer.Ordinal);
        private readonly Dictionary<RuntimePlatform, PlayerLoginPlatformDescriptor> _byPlayerPlatform =
            new Dictionary<RuntimePlatform, PlayerLoginPlatformDescriptor>();
        private readonly PlayerLoginPlatformDescriptor _editor;

        public static PlayerLoginPlatformCatalog Default { get; } = new PlayerLoginPlatformCatalog(new[]
        {
            new PlayerLoginPlatformDescriptor(EditorId, "Unity Editor"),
            new PlayerLoginPlatformDescriptor(AndroidId, "Android", RuntimePlatform.Android),
            new PlayerLoginPlatformDescriptor(IosId, "iOS", RuntimePlatform.IPhonePlayer),
            new PlayerLoginPlatformDescriptor(WindowsId, "Windows", RuntimePlatform.WindowsPlayer),
            new PlayerLoginPlatformDescriptor(MacosId, "macOS", RuntimePlatform.OSXPlayer),
            new PlayerLoginPlatformDescriptor(LinuxId, "Linux", RuntimePlatform.LinuxPlayer),
            new PlayerLoginPlatformDescriptor(WebglId, "WebGL", RuntimePlatform.WebGLPlayer)
        });

        public PlayerLoginPlatformCatalog(IEnumerable<PlayerLoginPlatformDescriptor> platforms)
        {
            if (platforms == null)
            {
                throw new ArgumentNullException(nameof(platforms));
            }
            List<PlayerLoginPlatformDescriptor> captured = new List<PlayerLoginPlatformDescriptor>();
            foreach (PlayerLoginPlatformDescriptor platform in platforms)
            {
                if (platform == null)
                {
                    throw new ArgumentException("Platform descriptors cannot be null.", nameof(platforms));
                }
                if (!_byId.TryAdd(platform.Id, platform))
                {
                    throw new ArgumentException($"Platform ID '{platform.Id}' is duplicated.", nameof(platforms));
                }
                if (platform.IsEditor)
                {
                    if (_editor != null)
                    {
                        throw new ArgumentException("Only one platform may map Editor execution.", nameof(platforms));
                    }
                    _editor = platform;
                }
                else if (!_byPlayerPlatform.TryAdd(platform.PlayerPlatform.Value, platform))
                {
                    throw new ArgumentException($"Player execution '{platform.PlayerPlatform}' is ambiguous.",
                        nameof(platforms));
                }
                captured.Add(platform);
            }
            if (_editor == null)
            {
                throw new ArgumentException("The platform catalog requires one Editor mapping.", nameof(platforms));
            }
            Platforms = captured.AsReadOnly();
        }

        public IReadOnlyList<PlayerLoginPlatformDescriptor> Platforms { get; }

        public bool TryGet(string id, out PlayerLoginPlatformDescriptor platform)
        {
            platform = null;
            return id != null && _byId.TryGetValue(id, out platform);
        }

        public PlayerLoginPlatformDescriptor GetRequired(string id)
        {
            GameLoginProviderCatalog.ValidateId(id, "Login platform ID");
            if (TryGet(id, out PlayerLoginPlatformDescriptor platform))
            {
                return platform;
            }
            throw new InvalidOperationException($"Platform '{id}' is not registered in this cloud's platform " +
                "catalog. Register its execution mapping or remove the ID from Advanced platform IDs.");
        }

        public PlayerLoginPlatformDescriptor Resolve(bool isEditor, RuntimePlatform playerPlatform)
        {
            if (isEditor)
            {
                return _editor;
            }
            if (_byPlayerPlatform.TryGetValue(playerPlatform, out PlayerLoginPlatformDescriptor platform))
            {
                return platform;
            }
            throw new NotSupportedException($"Execution platform '{playerPlatform}' requires an explicit " +
                "login platform mapping in the selected cloud catalog.");
        }
    }
}
