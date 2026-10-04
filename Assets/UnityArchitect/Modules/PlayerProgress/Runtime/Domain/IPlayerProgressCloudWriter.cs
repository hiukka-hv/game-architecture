namespace UnityArchitect.Systems.PlayerProgress
{
    public interface IPlayerProgressCloudWriter
    {
        bool TryCaptureWrite(out IPlayerProgressCloudWriteOperation operation);
    }
}
