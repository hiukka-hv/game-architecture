namespace UnityArchitect.Systems.Input
{
    /// <summary>Lifecycle phase of an input action.</summary>
    public enum InputActionPhase
    {
        Disabled,
        Waiting,
        Started,
        Performed,
        Canceled
    }
}