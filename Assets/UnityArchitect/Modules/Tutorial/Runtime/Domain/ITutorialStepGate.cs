namespace UnityArchitect.Systems.Tutorial
{
    /// <summary>
    /// Holds a step back while something on screen is in its way, such as an open popup. Asked each tick once the
    /// step's delay is over, until every gate lets it show. Main thread only.
    /// </summary>
    public interface ITutorialStepGate
    {
        /// <summary>True when the step may show now; false keeps it waiting and is asked again next tick.</summary>
        bool CanShow(TutorialDefinition tutorial, TutorialStep step);
    }
}
