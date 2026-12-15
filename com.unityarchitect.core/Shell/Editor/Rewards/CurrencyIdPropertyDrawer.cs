using System;
using System.Linq;
using Game.Rewards;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>Picks a currency from the Rewards config the project runs with (the game's copy when it has one).</summary>
    [CustomPropertyDrawer(typeof(CurrencyIdAttribute))]
    internal sealed class CurrencyIdPropertyDrawer : IdListPropertyDrawer
    {
        private static string[] _cached;

        static CurrencyIdPropertyDrawer()
        {
            EditorApplication.projectChanged += () => _cached = null;
        }

        internal static string[] Currencies =>
            _cached ?? (_cached = GameConfigsInUse.Find<RewardsConfig>()?.CurrencyIds
                .Where(id => !string.IsNullOrEmpty(id)).ToArray() ?? Array.Empty<string>());

        protected override string SourceName => "Rewards Config";

        protected override string[] GetIds(SerializedProperty property) => Currencies;
    }
}
