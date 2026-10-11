using UnityEngine;
using UnityArchitect.Systems.Threading;

namespace Game.Persistent
{
    /// <summary>Lookup settings and factory; each provider owns its runtime requests and credentials.</summary>
    public abstract class PlayerProgressLookupConfig : ScriptableObject
    {
        /// <summary>Reject invalid settings or an incompatible owning cloud without starting a request.</summary>
        public abstract void Validate(PlayerProgressCloudConfig cloud);

        /// <summary>Create an independent provider whose lifetime is owned by the lookup service.</summary>
        public abstract IPlayerProgressQaLookupProvider CreateProvider(PlayerProgressCloudConfig cloud,
            PlayerCloudRuntime runtime, IMainThreadDispatcher dispatcher);
    }
}
