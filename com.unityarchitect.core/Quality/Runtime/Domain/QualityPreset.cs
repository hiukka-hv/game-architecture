using System;

namespace UnityArchitect.Systems.Quality
{
    /// <summary>
    /// A selectable quality preset: a stable id and the target frame rate it applies.
    /// </summary>
    public sealed class QualityPreset
    {
        public string Id { get; }
        public int TargetFrameRate { get; }

        public QualityPreset(string id, int targetFrameRate)
        {
            if (targetFrameRate != -1 && targetFrameRate <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(targetFrameRate),
                    targetFrameRate,
                    "Target frame rate must be -1 or a positive value.");
            }

            Id = QualityPresetIdValidator.Normalize(id);
            TargetFrameRate = targetFrameRate;
        }
    }
}
