namespace Game.Gameplay
{
    /// <summary>
    /// A component in a level prefab that needs the running session, for example to report a win. The base
    /// flow binds every receiver under the level before the mode prepares, and unbinds them on release.
    /// Main thread only.
    /// </summary>
    public interface ILevelSessionReceiver
    {
        void Bind(LevelSession session);

        void Unbind(LevelSession session);
    }
}
