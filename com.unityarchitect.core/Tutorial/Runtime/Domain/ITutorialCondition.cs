namespace UnityArchitect.Systems.Tutorial
{
    /// <summary>
    /// When a tutorial starts or a step is done. A new kind (a swipe, a currency reached) is a new class; nothing
    /// that exists changes. Implementations are serializable data, stateless, and safe to share.
    /// </summary>
    public interface ITutorialCondition
    {
        /// <summary>True when <paramref name="context"/> meets the condition.</summary>
        bool IsMet(in TutorialConditionContext context);
    }

    /// <summary>
    /// What a condition is checked against: the signal just raised (empty on a time check), the seconds the step has
    /// shown, and the step's target. Immutable.
    /// </summary>
    public readonly struct TutorialConditionContext
    {
        public TutorialConditionContext(TutorialSignal signal, double elapsedSeconds, string targetId)
        {
            Signal = signal;
            ElapsedSeconds = elapsedSeconds;
            TargetId = targetId ?? string.Empty;
        }

        public TutorialSignal Signal { get; }
        public double ElapsedSeconds { get; }
        public string TargetId { get; }
    }
}
