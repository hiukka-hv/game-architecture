using System;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.TestTools;

namespace UnityArchitect.Platforms.Unity.Transition.Tests
{
    public sealed partial class UnityTransitionServiceTests
    {
        private sealed class StubTransitionVisual :
            UnityTransitionVisual
        {
            private bool _isCovered;

            public Exception CoverException { get; set; }

            public Exception RevealException { get; set; }

            public bool WaitForCancellation { get; set; }
            public UniTaskCompletionSource Completion { get; set; }
            public int AnimationCount { get; private set; }
            public int ImmediateCount { get; private set; }
            public Exception CoverImmediateException { get; set; }
            public Exception RevealImmediateException { get; set; }

            public override bool IsCovered =>
                _isCovered;

            public override UniTask CoverAsync(
                float duration,
                CancellationToken cancellationToken = default)
            {
                return ExecuteAsync(
                    true,
                    CoverException,
                    cancellationToken);
            }

            public override UniTask RevealAsync(
                float duration,
                CancellationToken cancellationToken = default)
            {
                return ExecuteAsync(
                    false,
                    RevealException,
                    cancellationToken);
            }

            public override void SetCoveredImmediate()
            {
                ImmediateCount++;
                _isCovered = true;
                if (CoverImmediateException != null)
                {
                    throw CoverImmediateException;
                }
            }

            public override void SetRevealedImmediate()
            {
                ImmediateCount++;
                _isCovered = false;
                if (RevealImmediateException != null)
                {
                    throw RevealImmediateException;
                }
            }

            public override void Validate()
            {
            }

            private async UniTask ExecuteAsync(
                bool covered,
                Exception exception,
                CancellationToken cancellationToken)
            {
                AnimationCount++;
                _isCovered = covered;

                if (exception != null)
                {
                    throw exception;
                }

                if (Completion != null)
                {
                    await Completion.Task;
                }

                while (WaitForCancellation)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    await UniTask.Yield(
                        PlayerLoopTiming.Update,
                        cancellationToken);
                }
            }
        }
    }
}
