namespace UnityArchitect.Systems.Save
{
    /// <summary>
    /// Converts values to and from bytes. Implementations throw when a value cannot be converted and
    /// never return null or empty data.
    /// </summary>
    public interface ISaveSerializer
    {
        byte[] Serialize<TValue>(TValue value);

        TValue Deserialize<TValue>(byte[] data);
    }
}