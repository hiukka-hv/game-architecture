namespace UnityArchitect.Systems.Save
{
    public interface ISaveSerializer
    {
        byte[] Serialize<TValue>(
            TValue value);

        TValue Deserialize<TValue>(
            byte[] data);
    }
}