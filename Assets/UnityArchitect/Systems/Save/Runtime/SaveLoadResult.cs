namespace UnityArchitect.Systems.Save
{
    public enum SaveLoadStatus
    {
        Succeeded = 0,
        NotFound = 1,
        Corrupted = 2
    }

    public sealed class SaveLoadResult<TValue>
    {
        public SaveLoadStatus Status { get; }

        public bool Success =>
            Status == SaveLoadStatus.Succeeded;

        public TValue Value { get; }

        public SaveLoadResult(
            bool success,
            TValue value)
            : this(
                success
                    ? SaveLoadStatus.Succeeded
                    : SaveLoadStatus.Corrupted,
                value)
        {
        }

        private SaveLoadResult(
            SaveLoadStatus status,
            TValue value)
        {
            Status = status;
            Value = value;
        }

        public static SaveLoadResult<TValue> Succeeded(
            TValue value)
        {
            return new SaveLoadResult<TValue>(
                SaveLoadStatus.Succeeded,
                value);
        }

        public static SaveLoadResult<TValue> NotFound()
        {
            return new SaveLoadResult<TValue>(
                SaveLoadStatus.NotFound,
                default);
        }

        public static SaveLoadResult<TValue> Corrupted()
        {
            return new SaveLoadResult<TValue>(
                SaveLoadStatus.Corrupted,
                default);
        }
    }
}
