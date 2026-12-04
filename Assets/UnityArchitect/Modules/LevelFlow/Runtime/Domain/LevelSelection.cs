using System;

namespace UnityArchitect.Systems.LevelFlow
{
    /// <summary>Identifies resolved content independently of campaign progress.</summary>
    public sealed class LevelSelection
    {
        public LevelSelection(string modeId, int number, string contentKey)
        {
            ModeId = !string.IsNullOrWhiteSpace(modeId)
                ? modeId : throw new ArgumentException("A mode identifier is required.", nameof(modeId));
            Number = number > 0 ? number : throw new ArgumentOutOfRangeException(nameof(number));
            ContentKey = !string.IsNullOrWhiteSpace(contentKey)
                ? contentKey : throw new ArgumentException("A content key is required.", nameof(contentKey));
        }

        public string ModeId { get; }
        public int Number { get; }
        public string ContentKey { get; }
    }
}
