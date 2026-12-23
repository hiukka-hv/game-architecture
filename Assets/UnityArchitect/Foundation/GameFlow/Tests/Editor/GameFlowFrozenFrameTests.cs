using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityEngine;

namespace UnityArchitect.GameFlow.Tests
{
    [Timeout(10000)]
    public sealed class GameFlowFrozenFrameTests
    {
        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            _created.ForEach(Object.DestroyImmediate);
            _created.Clear();
        }

        [Test]
        public async Task RunAsync_WhenOneFrameOutlastsTheTimeout_LetsTheStepFinish()
        {
            FrozenFrameStep step = Create<FrozenFrameStep>();
            SetField(step, "failureMode", GameFlowFailureMode.Abort);
            SetField(step, "timeoutSeconds", 1.5f);

            using (IApplication application = BuildApplication(step))
            {
                await application.Services.GetRequiredService<IGameFlow>().RunAsync();
            }

            Assert.That(step.Finished, Is.True);
        }

        private IApplication BuildApplication(GameFlowStep step)
        {
            var phase = new GameFlowPhase();
            SetField(phase, "name", "Startup");
            SetField(phase, "steps", new[] { step });
            GameFlowPipelineConfig pipeline = Create<GameFlowPipelineConfig>();
            SetField(pipeline, "phases", new[] { phase });
            var builder = new ApplicationBuilder();
            builder.Services.AddSingleton(pipeline);
            builder.Modules.Add(new GameFlowModule());
            return builder.Build();
        }

        private T Create<T>() where T : ScriptableObject
        {
            T asset = ScriptableObject.CreateInstance<T>();
            _created.Add(asset);
            return asset;
        }

        private static void SetField(object target, string name, object value)
        {
            for (System.Type type = target.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
                if (field != null)
                {
                    field.SetValue(target, value);
                    return;
                }
            }

            Assert.Fail($"{target.GetType().Name} has no field '{name}'.");
        }

        // Blocks one frame for longer than the timeout, as an app in the background does, then needs a few more.
        private sealed class FrozenFrameStep : GameFlowStep
        {
            public bool Finished { get; private set; }

            public override async UniTask ExecuteAsync(GameFlowContext context,
                CancellationToken cancellationToken = default)
            {
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
                Thread.Sleep(2000);
                for (int frame = 0; frame < 5; frame++)
                {
                    await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
                }

                Finished = true;
            }
        }
    }
}
