namespace UnityArchitect.Systems.Save
{
    public sealed class SaveLoadResult<TValue>
    {
        public bool Success { get; }

        public TValue Value { get; }

        public SaveLoadResult(
            bool success,
            TValue value)
        {
            Success = success;
            Value = value;
        }

        public static SaveLoadResult<TValue> Succeeded(
            TValue value)
        {
            return new SaveLoadResult<TValue>(
                true,
                value);
        }

        public static SaveLoadResult<TValue> Failed()
        {
            return new SaveLoadResult<TValue>(
                false,
                default);
        }
    }
}