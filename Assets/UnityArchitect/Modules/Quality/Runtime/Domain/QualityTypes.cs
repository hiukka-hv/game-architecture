namespace UnityArchitect.Systems.Quality
{
    public enum QualityApplyResult
    {
        Applied = 0,
        Unchanged = 1,
        PresetNotFound = 2,
        WrongThread = 3,
        Failed = 4
    }

    public sealed class QualityPreset
    {
        public string Id { get; }
        public int TargetFrameRate { get; }

        public QualityPreset(
            string id,
            int targetFrameRate)
        {
            if (targetFrameRate != -1 && targetFrameRate <= 0)
            {
                throw new System.ArgumentOutOfRangeException(
                    nameof(targetFrameRate),
                    targetFrameRate,
                    "Target frame rate must be -1 or a positive value.");
            }

            Id = QualityPresetIdValidator.Normalize(id);
            TargetFrameRate = targetFrameRate;
        }
    }
}
