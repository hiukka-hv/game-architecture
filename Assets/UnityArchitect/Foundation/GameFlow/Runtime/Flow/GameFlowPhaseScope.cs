using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

namespace UnityArchitect.GameFlow
{
    /// <summary>Wraps execution of a phase's steps in a project-defined scope.</summary>
    /// <remarks>
    /// Invoke the operation once unless setup fails or is cancelled before admission.
    /// Await settlement and propagate failure or cancellation; never detach or retry it.
    /// Keep scope dependencies available through retained attempt cleanup.
    /// </remarks>
    public abstract class GameFlowPhaseScope :
        ScriptableObject
    {
        public virtual void Validate()
        {
        }

        public abstract UniTask ExecuteAsync(
            Func<CancellationToken, UniTask> operation,
            GameFlowContext context,
            CancellationToken cancellationToken = default);

        protected TReference Require<TReference>(
            TReference reference,
            string fieldName)
            where TReference : UnityEngine.Object
        {
            if (reference == null)
            {
                throw new InvalidOperationException(
                    $"Game flow phase scope '{name}' requires '{fieldName}'.");
            }

            return reference;
        }
    }
}
