using System;
using System.Linq;
using System.Reflection;
using Game.Rewards;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Picks a reward presentation style. Lists every <see cref="IRewardPresentationStyle"/> type that declares a
    /// <c>public const string StyleId</c>, such as <see cref="FlyRewardPresentationStyle"/>.
    /// </summary>
    [CustomPropertyDrawer(typeof(RewardPresentationStyleIdAttribute))]
    internal sealed class RewardPresentationStyleIdPropertyDrawer : IdListPropertyDrawer
    {
        private static string[] _cached;

        internal static string[] Styles => _cached ?? (_cached = TypeCache
            .GetTypesDerivedFrom<IRewardPresentationStyle>()
            .Select(type => type.GetField("StyleId", BindingFlags.Public | BindingFlags.Static)?.GetRawConstantValue()
                as string)
            .Where(id => !string.IsNullOrEmpty(id))
            .Distinct()
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray());

        protected override string SourceName => "the presentation styles";

        protected override string[] GetIds(SerializedProperty property) => Styles;
    }
}
