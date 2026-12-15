using UnityEngine;

namespace Game.Tests
{
    /// <summary>A config for Game Setup tests: one object reference and one bare GUID string, like a popup catalog's key.</summary>
    public sealed class GameSetupTestAsset : ScriptableObject
    {
        public GameSetupTestAsset link;
        public string key;
    }
}
