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

        public string Error { get; }

        public SaveLoadResult(
            bool success,
            TValue value)
            : this(
                success
                    ? SaveLoadStatus.Succeeded
                    : SaveLoadStatus.Corrupted,
                value,
                null)
        {
        }

        private SaveLoadResult(
            SaveLoadStatus status,
            TValue value,
            string error)
        {
            Status = status;
            Value = value;
            Error = error;
        }

        public static SaveLoadResult<TValue> Succeeded(
            TValue value)
        {
            return new SaveLoadResult<TValue>(
                SaveLoadStatus.Succeeded,
                value,
                null);
        }

        public static SaveLoadResult<TValue> NotFound()
        {
            return new SaveLoadResult<TValue>(
                SaveLoadStatus.NotFound,
                default,
                null);
        }

        public static SaveLoadResult<TValue> Corrupted(
            string error = null)
        {
            return new SaveLoadResult<TValue>(
                SaveLoadStatus.Corrupted,
                default,
                error);
        }
    }
}
