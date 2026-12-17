using System;
using UnityEditor;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Optimization.Editor
{
    public static partial class OptimizationModels
    {
        [Serializable]
        public sealed class OptimizationPathRule
        {
            [SerializeField]
            private string pathPrefix = "Assets/";

            [SerializeField]
            private AssetKind assetKind = AssetKind.Unknown;

            [SerializeField]
            private string profileId = "balanced";

            [SerializeField]
            private bool isExcluded;

            [SerializeField]
            [Tooltip("Match this folder path anywhere, such as Audio/Sfx inside any parent folder, instead of " +
                     "only as a prefix from Assets/.")]
            private bool matchAnywhere;

            public string PathPrefix => pathPrefix;
            public AssetKind AssetKind => assetKind;
            public string ProfileId => profileId;
            public bool IsExcluded => isExcluded;
            public bool MatchAnywhere => matchAnywhere;

            internal static OptimizationPathRule Create(
                string pathPrefix,
                AssetKind assetKind,
                string profileId,
                bool isExcluded,
                bool matchAnywhere = false)
            {
                return new OptimizationPathRule
                {
                    pathPrefix = pathPrefix,
                    assetKind = assetKind,
                    profileId = profileId,
                    isExcluded = isExcluded,
                    matchAnywhere = matchAnywhere
                };
            }
        }
    }
}
