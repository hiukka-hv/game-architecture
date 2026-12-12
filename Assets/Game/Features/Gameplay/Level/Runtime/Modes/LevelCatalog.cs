using System;
using System.Collections.Generic;
using UnityArchitect.Platforms.Unity.RemoteConfig;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.RemoteConfig;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>How levels repeat once the player passes the last one.</summary>
    public enum LevelLoopOrder
    {
        InOrder,
        Shuffle
    }

    /// <summary>One generated loop round: catalog level numbers in the order players meet them.</summary>
    [Serializable]
    public struct LevelLoopRound
    {
        public int[] levels;
    }

    /// <summary>Replaces the address of one catalog level when the catalog names its levels by a format.</summary>
    [Serializable]
    public struct LevelAddressOverride
    {
        [Min(1)] public int level;
        [ResourceAddress(typeof(GameObject))] public string address;
    }

    /// <summary>
    /// The levels of a mode in play order, as Addressables addresses of level prefabs, and what happens after the
    /// last one: stop, or loop from a level onward in order or by a generated loop order (rounds stored in the asset,
    /// so every player on every build meets the same levels, and the order only changes when it is regenerated). Levels are either listed one by one or named by
    /// <see cref="AddressFormat"/> and a count, with optional overrides for single levels. Edit it in the
    /// Inspector; immutable at run time.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Gameplay/Level Catalog", fileName = "LevelCatalog")]
    public sealed class LevelCatalog : ScriptableObject
    {
        [SerializeField]
        [ResourceAddress(typeof(GameObject))]
        private string[] levels = Array.Empty<string>();

        [SerializeField]
        [Tooltip("Names levels instead of listing them, e.g. 'Level{0}' for Level1, Level2, ... (no zero padding, so more levels need no renaming). " +
            "Leave empty to use the list.")]
        private string addressFormat;

        [SerializeField, Min(0)]
        [Tooltip("How many levels the address format names.")]
        private int levelCount;

        [SerializeField]
        [Tooltip("Levels that use another prefab than the format names, by catalog level number.")]
        private LevelAddressOverride[] overrides = Array.Empty<LevelAddressOverride>();

        [SerializeField, Min(0)]
        [Tooltip("1-based level the loop restarts from after the last level; 0 ends the campaign instead.")]
        private int loopFrom;

        [SerializeField] private LevelLoopOrder loopOrder = LevelLoopOrder.InOrder;

        [SerializeField]
        [Tooltip("Seed of Generate Loop Order; the same seed generates the same rounds.")]
        private int shuffleSeed = 1;

        [SerializeField, Min(1)]
        [Tooltip("How many shuffled rounds Generate Loop Order stores; play repeats them after the last one.")]
        private int loopRoundCount = 10;

        // Written by Generate Loop Order with the settings it used, so the inspector can tell when they changed.
        [SerializeField, HideInInspector] private LevelLoopRound[] loopRounds = Array.Empty<LevelLoopRound>();
        [SerializeField, HideInInspector] private int generatedCount;
        [SerializeField, HideInInspector] private int generatedLoopFrom;
        [SerializeField, HideInInspector] private int generatedSeed;

        [SerializeField]
        [Tooltip("When on, a lost level counts as passed and the player moves on to the next one.")]
        private bool nextLevelWhenLose;

        [SerializeField]
        [RemoteConfigKey(RemoteConfigValueType.String)]
        [Tooltip("Optional remote config key; its string value is appended to every level address (A/B variants).")]
        private string remoteVariantKey;

        public bool UsesAddressFormat => !string.IsNullOrWhiteSpace(addressFormat);
        public string AddressFormat => addressFormat;
        public int Count => UsesAddressFormat ? levelCount : levels.Length;
        public bool Loops => loopFrom >= 1 && loopFrom <= Count;
        public bool NextLevelWhenLose => nextLevelWhenLose;
        public string RemoteVariantKey => remoteVariantKey;
        public LevelLoopOrder LoopOrder => loopOrder;
        public int LoopFrom => loopFrom;
        public int ShuffleSeed => shuffleSeed;
        public int LoopRoundCount => loopRoundCount;
        public IReadOnlyList<LevelLoopRound> LoopRounds => loopRounds ?? Array.Empty<LevelLoopRound>();

        /// <summary>Whether the stored loop order was generated for the current count, loop start and seed.</summary>
        public bool LoopOrderMatchesSettings => LoopRounds.Count > 0 && generatedCount == Count &&
            generatedLoopFrom == loopFrom && generatedSeed == shuffleSeed;

        /// <summary>Whether player level <paramref name="number"/> (1-based, unbounded when looping) exists.</summary>
        public bool Has(int number) => number >= 1 && (number <= Count || Loops);

        /// <summary>The level prefab address the player plays as level <paramref name="number"/>.</summary>
        public string AddressOf(int number)
        {
            if (!Has(number))
            {
                throw new ArgumentOutOfRangeException(nameof(number), $"Level catalog '{name}' has no level {number}.");
            }

            return AddressAt(IndexOf(number) + 1);
        }

        /// <summary>The address of catalog level <paramref name="catalogNumber"/> (1-based, before any loop).</summary>
        public string AddressAt(int catalogNumber)
        {
            if (catalogNumber < 1 || catalogNumber > Count)
            {
                throw new ArgumentOutOfRangeException(nameof(catalogNumber),
                    $"Level catalog '{name}' has no catalog level {catalogNumber}.");
            }

            if (!UsesAddressFormat)
            {
                return levels[catalogNumber - 1];
            }

            foreach (LevelAddressOverride entry in overrides ?? Array.Empty<LevelAddressOverride>())
            {
                if (entry.level == catalogNumber && !string.IsNullOrWhiteSpace(entry.address))
                {
                    return entry.address;
                }
            }

            return FormatAddress(addressFormat, catalogNumber);
        }

        /// <summary>The address a format gives a level; throws when the format is malformed.</summary>
        public static string FormatAddress(string format, int catalogNumber) =>
            string.Format(System.Globalization.CultureInfo.InvariantCulture, format, catalogNumber);

        /// <summary>The 0-based catalog index of player level <paramref name="number"/>.</summary>
        public int IndexOf(int number)
        {
            int count = Count;
            if (number <= count)
            {
                return number - 1;
            }

            int start = loopFrom - 1;
            int length = count - start;
            int offset = number - count - 1;
            if (loopOrder != LevelLoopOrder.Shuffle)
            {
                return start + offset % length;
            }

            // Play walks the stored rounds one after another and repeats them; rounds keep their own lengths so an
            // order generated before levels were added stays valid.
            IReadOnlyList<LevelLoopRound> rounds = LoopRounds;
            int total = 0;
            foreach (LevelLoopRound round in rounds)
            {
                total += round.levels?.Length ?? 0;
            }

            if (total == 0)
            {
                throw new InvalidOperationException(
                    $"Level catalog '{name}' shuffles its loop but has no loop order; press Generate Loop Order.");
            }

            int position = offset % total;
            foreach (LevelLoopRound round in rounds)
            {
                int size = round.levels?.Length ?? 0;
                if (position < size)
                {
                    return round.levels[position] - 1;
                }

                position -= size;
            }

            throw new InvalidOperationException("Unreachable loop position.");
        }

        internal static LevelCatalog Single(string address)
        {
            var catalog = CreateInstance<LevelCatalog>();
            catalog.levels = new[] { address };
            catalog.hideFlags = HideFlags.DontSave;
            return catalog;
        }
    }
}
