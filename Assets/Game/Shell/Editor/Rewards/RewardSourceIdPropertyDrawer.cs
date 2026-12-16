using System;
using System.Linq;
using System.Reflection;
using Game.Rewards;
using UnityEditor;

namespace Game.Editor
{
    /// <summary>Picks a reward source: the <c>public const string</c> ids of <see cref="RewardSource"/>.</summary>
    [CustomPropertyDrawer(typeof(RewardSourceIdAttribute))]
    internal sealed class RewardSourceIdPropertyDrawer : IdListPropertyDrawer
    {
        private static readonly string[] Sources = typeof(RewardSource)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.IsLiteral && field.FieldType == typeof(string))
            .Select(field => (string)field.GetRawConstantValue())
            .OrderBy(id => id, StringComparer.Ordinal)
            .ToArray();

        protected override string SourceName => nameof(RewardSource);

        protected override string[] GetIds(SerializedProperty property) => Sources;
    }
}
