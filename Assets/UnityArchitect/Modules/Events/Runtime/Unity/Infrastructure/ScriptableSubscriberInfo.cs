using UnityEngine;

namespace UnityArchitect.Platforms.Unity.Events
{
    public readonly struct ScriptableSubscriberInfo
    {
        public Object Owner { get; }
        public string Description { get; }
        public string TargetType { get; }
        public string MethodName { get; }
        public int Priority { get; }
        public bool IsActive { get; }

        internal ScriptableSubscriberInfo(
            Object owner,
            string description,
            string targetType,
            string methodName,
            int priority,
            bool isActive)
        {
            Owner = owner;
            Description = description ?? string.Empty;
            TargetType = targetType ?? string.Empty;
            MethodName = methodName ?? string.Empty;
            Priority = priority;
            IsActive = isActive;
        }
    }
}
