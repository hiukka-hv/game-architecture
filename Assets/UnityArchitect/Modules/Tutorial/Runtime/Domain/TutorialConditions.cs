using System;

namespace UnityArchitect.Systems.Tutorial
{
    /// <summary>Met by a signal with this name, and this argument when one is set.</summary>
    [Serializable]
    public sealed class SignalCondition : ITutorialCondition
    {
        public string name;
        public string argument;

        public SignalCondition()
        {
        }

        public SignalCondition(string name, string argument = null)
        {
            this.name = name;
            this.argument = argument;
        }

        public bool IsMet(in TutorialConditionContext context) =>
            !context.Signal.IsEmpty && context.Signal.Name == name &&
            (string.IsNullOrEmpty(argument) || context.Signal.Argument == argument);
    }

    /// <summary>Met by a tap on the step's target.</summary>
    [Serializable]
    public sealed class TapTargetCondition : ITutorialCondition
    {
        public bool IsMet(in TutorialConditionContext context) =>
            !context.Signal.IsEmpty && context.Signal.Name == TutorialSignal.TapTargetName;
    }

    /// <summary>Met by a tap anywhere, or on the target.</summary>
    [Serializable]
    public sealed class TapAnywhereCondition : ITutorialCondition
    {
        public bool IsMet(in TutorialConditionContext context) =>
            !context.Signal.IsEmpty && (context.Signal.Name == TutorialSignal.TapAnywhereName ||
                context.Signal.Name == TutorialSignal.TapTargetName);
    }

    /// <summary>Met once the step has shown for this many seconds.</summary>
    [Serializable]
    public sealed class DelayCondition : ITutorialCondition
    {
        public double seconds = 2.0;

        public bool IsMet(in TutorialConditionContext context) => context.ElapsedSeconds >= seconds;
    }
}
