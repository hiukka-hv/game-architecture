using UnityEditor;

namespace Game.Gameplay.Editor
{
    public static class LevelLoopOrderGenerator
    {
        public static int[][] Generate(int count, int loopFrom, int seed, int rounds)
        {
            if (loopFrom < 1 || loopFrom > count || rounds < 1)
            {
                return new int[0][];
            }

            int length = count - loopFrom + 1;
            var result = new int[rounds][];
            int previousLast = 0;
            for (int round = 0; round < rounds; round++)
            {
                var order = new int[length];
                for (int index = 0; index < length; index++)
                {
                    order[index] = loopFrom + index;
                }

                // SplitMix64 rather than System.Random, whose algorithm is not guaranteed across runtimes.
                ulong state = unchecked((ulong)(uint)seed << 32 | (uint)round);
                for (int index = length - 1; index > 0; index--)
                {
                    int swap = (int)(Next(ref state) % (ulong)(index + 1));
                    (order[index], order[swap]) = (order[swap], order[index]);
                }

                if (length > 1 && order[0] == previousLast)
                {
                    int swap = 1 + (int)(Next(ref state) % (ulong)(length - 1));
                    (order[0], order[swap]) = (order[swap], order[0]);
                }

                previousLast = order[length - 1];
                result[round] = order;
            }

            return result;
        }

        public static void Apply(LevelCatalog catalog)
        {
            int[][] rounds = Generate(catalog.Count, catalog.LoopFrom, catalog.ShuffleSeed, catalog.LoopRoundCount);
            var serialized = new SerializedObject(catalog);
            SerializedProperty list = serialized.FindProperty("loopRounds");
            list.arraySize = rounds.Length;
            for (int round = 0; round < rounds.Length; round++)
            {
                SerializedProperty levels = list.GetArrayElementAtIndex(round).FindPropertyRelative("levels");
                levels.arraySize = rounds[round].Length;
                for (int index = 0; index < rounds[round].Length; index++)
                {
                    levels.GetArrayElementAtIndex(index).intValue = rounds[round][index];
                }
            }

            serialized.FindProperty("generatedCount").intValue = catalog.Count;
            serialized.FindProperty("generatedLoopFrom").intValue = catalog.LoopFrom;
            serialized.FindProperty("generatedSeed").intValue = catalog.ShuffleSeed;
            serialized.ApplyModifiedProperties();
        }

        private static ulong Next(ref ulong state)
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
