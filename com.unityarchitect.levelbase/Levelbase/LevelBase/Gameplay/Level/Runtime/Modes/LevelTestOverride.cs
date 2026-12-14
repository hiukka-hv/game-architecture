namespace Game.Gameplay
{
    /// <summary>
    /// Editor-only request to open one level prefab, set by "Play This Level"; the gameplay route then plays it
    /// without saving progress. Always empty in a player build. Main thread only.
    /// </summary>
    public static class LevelTestOverride
    {
        private const string Key = "Game.Gameplay.LevelTestOverride";

        public static void Set(string address)
        {
#if UNITY_EDITOR
            UnityEditor.SessionState.SetString(Key, address ?? string.Empty);
#endif
        }

        public static void Clear() => Set(null);

        public static bool TryGet(out string address)
        {
#if UNITY_EDITOR
            address = UnityEditor.SessionState.GetString(Key, string.Empty);
            return !string.IsNullOrEmpty(address);
#else
            address = null;
            return false;
#endif
        }
    }
}
