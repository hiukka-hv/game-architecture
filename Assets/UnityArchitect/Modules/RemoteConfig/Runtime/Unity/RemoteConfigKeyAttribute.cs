using UnityEngine;
using UnityArchitect.Systems.RemoteConfig;

namespace UnityArchitect.Platforms.Unity.RemoteConfig
{
    public sealed class RemoteConfigKeyAttribute : PropertyAttribute
    {
        public RemoteConfigValueType? RequiredType { get; }

        public RemoteConfigKeyAttribute()
        {
        }

        public RemoteConfigKeyAttribute(RemoteConfigValueType requiredType)
        {
            RequiredType = requiredType;
        }
    }
}
