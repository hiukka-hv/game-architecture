using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace UnityArchitect.GameFlow
{
    public abstract class GameFlowCondition :
        ScriptableObject
    {
        public virtual void Validate()
        {
        }

        public abstract UniTask<bool> EvaluateAsync(
            GameFlowContext context,
            CancellationToken cancellationToken = default);
    }
}
