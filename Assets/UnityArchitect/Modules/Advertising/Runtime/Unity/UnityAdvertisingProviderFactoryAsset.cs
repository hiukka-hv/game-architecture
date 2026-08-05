using UnityEngine;
using UnityArchitect.Systems.Advertising;

namespace UnityArchitect.Platforms.Unity.Advertising
{
    public abstract class UnityAdvertisingProviderFactoryAsset :
        ScriptableObject
    {
        public abstract IAdvertisingGateway CreateGateway();

        public virtual void Validate(AdvertisingCatalog catalog)
        {
        }
    }
}
