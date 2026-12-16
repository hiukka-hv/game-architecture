using System;
using System.Collections.Generic;
using System.Linq;
using Game.Rewards;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Picks a reward kind: the currencies of the Rewards config in use and the kinds of every ScriptableObject that
    /// is an <see cref="IRewardKindSource"/>. Cached until the project changes. Editor only, main thread.
    /// </summary>
    [CustomPropertyDrawer(typeof(RewardKindAttribute))]
    internal sealed class RewardKindPropertyDrawer : IdListPropertyDrawer
    {
        private static string[] _cached;

        static RewardKindPropertyDrawer()
        {
            EditorApplication.projectChanged += () => _cached = null;
        }

        internal static string[] Kinds => _cached ?? (_cached = CurrencyIdPropertyDrawer.Currencies
            .Concat(ConfigKinds()).Where(kind => !string.IsNullOrEmpty(kind)).Distinct().ToArray());

        protected override string SourceName => "Rewards Config or a reward kind config";

        protected override string[] GetIds(SerializedProperty property) => Kinds;

        private static IEnumerable<string> ConfigKinds()
        {
            foreach (Type type in TypeCache.GetTypesDerivedFrom<IRewardKindSource>()
                         .Where(type => typeof(ScriptableObject).IsAssignableFrom(type) && !type.IsAbstract))
            {
                foreach (string guid in AssetDatabase.FindAssets("t:" + type.Name))
                {
                    if (AssetDatabase.LoadAssetAtPath(AssetDatabase.GUIDToAssetPath(guid), type) is IRewardKindSource
                        source)
                    {
                        foreach (string kind in source.Kinds ?? Array.Empty<string>())
                        {
                            yield return kind;
                        }
                    }
                }
            }
        }
    }
}
