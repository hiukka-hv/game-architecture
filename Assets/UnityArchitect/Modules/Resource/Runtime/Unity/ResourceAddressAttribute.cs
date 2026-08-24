using System;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Resource
{
    public sealed class ResourceAddressAttribute : PropertyAttribute
    {
        public Type AssetType { get; }
        public string AddressPrefix { get; }

        public ResourceAddressAttribute(
            Type assetType,
            string addressPrefix = null)
        {
            if (assetType == null ||
                !typeof(UnityEngine.Object).IsAssignableFrom(assetType))
            {
                throw new ArgumentException(
                    "Resource asset type must derive from UnityEngine.Object.",
                    nameof(assetType));
            }

            AssetType = assetType;
            AddressPrefix = addressPrefix?.Trim() ?? string.Empty;
        }
    }
}
