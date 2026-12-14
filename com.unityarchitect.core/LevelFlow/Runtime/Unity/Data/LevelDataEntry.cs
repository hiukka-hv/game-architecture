using System;

namespace UnityArchitect.Platforms.Unity.LevelFlow
{
    /// <summary>The JSON of one participant inside a <see cref="LevelDataDocument"/>.</summary>
    [Serializable]
    public sealed class LevelDataEntry
    {
        public string key;
        public string json;
    }
}
