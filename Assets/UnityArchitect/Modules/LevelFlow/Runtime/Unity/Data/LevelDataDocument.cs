using System;
using System.Collections.Generic;

namespace UnityArchitect.Platforms.Unity.LevelFlow
{
    /// <summary>The exported content of one level: one entry per participant.</summary>
    [Serializable]
    public sealed class LevelDataDocument
    {
        public List<LevelDataEntry> entries = new List<LevelDataEntry>();
    }
}
