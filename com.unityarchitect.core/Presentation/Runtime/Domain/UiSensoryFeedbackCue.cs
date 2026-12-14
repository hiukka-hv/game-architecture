namespace UnityArchitect.Systems.Presentation
{
    /// <summary>
    /// The meaning of a UI action, used to pick matching feedback.
    /// </summary>
    public enum UiSensoryFeedbackCue
    {
        None = 0,
        Selection = 1,
        Confirm = 2,
        Cancel = 3,
        Destructive = 4,
        Success = 5,
        Warning = 6,
        Error = 7
    }
}
