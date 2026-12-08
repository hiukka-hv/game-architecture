using System;
using UnityArchitect.Platforms.Unity.Resource;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>How levels repeat once the player passes the last one.</summary>
    public enum LevelLoopOrder
    {
        InOrder,
        Shuffle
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
    /// last one: stop, or loop from a level onward in order or reshuffled each round (seeded, so every player and
    /// every session sees the same sequence). Levels are either listed one by one or named by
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
        [SerializeField] private int shuffleSeed = 1;

        [SerializeField]
        [Tooltip("When on, a lost level counts as passed and the player moves on to the next one.")]
        private bool nextLevelWhenLose;

        [SerializeField]
        [Tooltip("Optional remote config key; its string value is appended to every level address (A/B variants).")]
        private string remoteVariantKey;

        public bool UsesAddressFormat => !string.IsNullOrWhiteSpace(addressFormat);
        public string AddressFormat => addressFormat;
        public int Count => UsesAddressFormat ? levelCount : levels.Length;
        public bool Loops => loopFrom >= 1 && loopFrom <= Count;
        public bool NextLevelWhenLose => nextLevelWhenLose;
        public string RemoteVariantKey => remoteVariantKey;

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
            int round = offset / length;
            int position = offset % length;
            return start + (loopOrder == LevelLoopOrder.Shuffle ? Shuffled(length, round)[position] : position);
        }

        internal static LevelCatalog Single(string address)
        {
            var catalog = CreateInstance<LevelCatalog>();
            catalog.levels = new[] { address };
            catalog.hideFlags = HideFlags.DontSave;
            return catalog;
        }

        // A permutation of 0..length-1 for one loop round, the same for a given seed and round.
        private int[] Shuffled(int length, int round)
        {
            var order = new int[length];
            for (int index = 0; index < length; index++)
            {
                order[index] = index;
            }

            // Own generator, not System.Random: its algorithm is not guaranteed across runtimes, and every player on
            // every build must get the same order for a seed. Changing this changes shipped loop orders.
            ulong state = unchecked((ulong)(uint)shuffleSeed << 32 | (uint)round);
            for (int index = length - 1; index > 0; index--)
            {
                int swap = (int)(NextRandom(ref state) % (ulong)(index + 1));
                (order[index], order[swap]) = (order[swap], order[index]);
            }

            return order;
        }

        // SplitMix64: a fixed, well-mixed sequence from any 64-bit state.
        private static ulong NextRandom(ref ulong state)
        {
            unchecked
            {
                ulong value = state += 0x9E3779B97F4A7C15UL;
                value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
                value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
                return value ^ (value >> 31);
            }
        }
    }
}
