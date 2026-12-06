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

    /// <summary>
    /// The levels of a mode in play order, as Addressables addresses of level prefabs, and what happens after the
    /// last one: stop, or loop from a level onward in order or reshuffled each round (seeded, so every player and
    /// every session sees the same sequence). Edit it in the Inspector; immutable at run time.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Gameplay/Level Catalog", fileName = "LevelCatalog")]
    public sealed class LevelCatalog : ScriptableObject
    {
        [SerializeField]
        [ResourceAddress(typeof(GameObject))]
        private string[] levels = Array.Empty<string>();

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

        public int Count => levels.Length;
        public bool Loops => loopFrom >= 1 && loopFrom <= levels.Length;
        public bool NextLevelWhenLose => nextLevelWhenLose;
        public string RemoteVariantKey => remoteVariantKey;

        /// <summary>Whether player level <paramref name="number"/> (1-based, unbounded when looping) exists.</summary>
        public bool Has(int number) => number >= 1 && (number <= levels.Length || Loops);

        /// <summary>The level prefab address the player plays as level <paramref name="number"/>.</summary>
        public string AddressOf(int number)
        {
            if (!Has(number))
            {
                throw new ArgumentOutOfRangeException(nameof(number), $"Level catalog '{name}' has no level {number}.");
            }

            return levels[IndexOf(number)];
        }

        /// <summary>The 0-based catalog index of player level <paramref name="number"/>.</summary>
        public int IndexOf(int number)
        {
            if (number <= levels.Length)
            {
                return number - 1;
            }

            int start = loopFrom - 1;
            int length = levels.Length - start;
            int offset = number - levels.Length - 1;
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

            var random = new System.Random(unchecked(shuffleSeed * 7919 + round * 104729));
            for (int index = length - 1; index > 0; index--)
            {
                int swap = random.Next(index + 1);
                (order[index], order[swap]) = (order[swap], order[index]);
            }

            return order;
        }
    }
}
