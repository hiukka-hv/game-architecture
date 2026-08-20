using System.Collections.Generic;
using UnityEngine;
using UnityArchitect.Systems.RemoteConfig;

namespace UnityArchitect.Platforms.Unity.RemoteConfig
{
    public abstract class RemoteConfigSourceAsset :
        ScriptableObject
    {
        public virtual string DisplayName => name;

        public virtual void Validate(
            IReadOnlyDictionary<string, RemoteConfigValue> defaults)
        {
            if (defaults == null)
            {
                throw new System.ArgumentNullException(nameof(defaults));
            }
        }

        public abstract IRemoteConfigSource CreateSource(
            IReadOnlyDictionary<string, RemoteConfigValue> defaults);
    }
}
