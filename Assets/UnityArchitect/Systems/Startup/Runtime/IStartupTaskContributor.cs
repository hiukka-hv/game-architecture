namespace UnityArchitect.Systems.Startup
{
    public interface IStartupTaskContributor
    {
        void AddTasks(
            StartupTaskCollection tasks);
    }

    public interface ICoreStartupTaskContributor :
        IStartupTaskContributor
    {
    }

    public interface IGameStartupTaskContributor :
        IStartupTaskContributor
    {
    }
}
