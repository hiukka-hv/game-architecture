using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Game.ApplicationRouting;
using UnityEngine;
using UnityArchitect.GameFlow;

namespace Game.Flow
{
    [CreateAssetMenu(fileName = "LoadInitialRouteGameFlowStep", menuName = "Unity Architect/Game Flow/Steps/Load Initial Route")]
    public sealed class LoadInitialRouteGameFlowStep : GameFlowStep
    {
        public override async UniTask ExecuteAsync(GameFlowContext context, CancellationToken cancellationToken = default)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            cancellationToken.ThrowIfCancellationRequested();
            IApplicationRouteStartup routing = context.GetRequiredService<IApplicationRouteStartup>();
            await routing.LoadInitialRouteAsync(new SynchronousStepProgress(context, routing.InitialRoute.LoadingMessageKey), cancellationToken);
        }

        private sealed class SynchronousStepProgress : IProgress<float>
        {
            private readonly GameFlowContext _context;
            private readonly string _message;

            public SynchronousStepProgress(GameFlowContext context, string message)
            {
                _context = context ?? throw new ArgumentNullException(nameof(context));
                _message = message;
            }

            public void Report(float value)
            {
                _context.ReportProgress(value, _message);
            }
        }
    }
}
