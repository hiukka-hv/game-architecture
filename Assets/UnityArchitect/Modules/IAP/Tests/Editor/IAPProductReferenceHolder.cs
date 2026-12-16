using UnityArchitect.Platforms.Unity.IAP;
using UnityEngine;

namespace UnityArchitect.IAP.Tests
{
    /// <summary>Test asset that names a product the way a game's pack does.</summary>
    public sealed class IAPProductReferenceHolder : ScriptableObject
    {
        public IAPProductReference product;
        public string unrelated;
    }
}
