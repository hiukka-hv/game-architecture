using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using UnityArchitect.Core.Application;
using UnityArchitect.Core.DependencyInjection;
using UnityArchitect.Systems.Scene;

namespace UnityArchitect.Platforms.Unity.Scene.Tests
{
    // Test doubles shared by the SceneDomainTests partials.
    public sealed partial class SceneDomainTests
    {
        private ISceneService CreateService(
            SceneRegistry registry,
            ISceneLoader loader)
        {
            ApplicationBuilder builder = new ApplicationBuilder();
            builder.Services.AddSingleton<ISceneLoader>(loader);
            builder.Modules.Add(new SceneModule(registry));
            _application = builder.Build();
            return _application.Services.GetRequiredService<ISceneService>();
        }

        private sealed class RecordingSceneLoader : IProgressSceneLoader
        {
            private readonly Queue<ISceneOperation> _operations;

            public RecordingSceneLoader(params ISceneOperation[] operations)
            {
                _operations = new Queue<ISceneOperation>(operations);
            }

            public int LoadCount { get; private set; }

            public int ProgressLoadCount { get; private set; }

            public SceneDefinition LastDefinition { get; private set; }

            public IProgress<float> LastProgress { get; private set; }

            public Task<ISceneOperation> PendingLoad { get; set; }
            public Action<CancellationToken> OnLoad { get; set; }

            public Task<ISceneOperation> LoadAsync(
                SceneDefinition definition,
                CancellationToken cancellationToken = default)
            {
                LoadCount++;
                LastDefinition = definition;
                OnLoad?.Invoke(cancellationToken);
                return PendingLoad ?? Task.FromResult(_operations.Dequeue());
            }

            public Task<ISceneOperation> LoadAsync(
                SceneDefinition definition,
                IProgress<float> progress,
                CancellationToken cancellationToken = default)
            {
                LoadCount++;
                ProgressLoadCount++;
                LastDefinition = definition;
                LastProgress = progress;
                return Task.FromResult(_operations.Dequeue());
            }
        }

        private sealed class RecordingSceneOperation : ISceneOperation
        {
            public RecordingSceneOperation(string sceneId)
            {
                SceneId = sceneId;
            }

            public string SceneId { get; }

            public bool IsContentActivated { get; private set; }

            public bool IsInitialized { get; private set; }

            public bool IsEntered { get; private set; }

            public int ActivateCount { get; private set; }

            public int SetActiveCount { get; private set; }

            public int EnterCount { get; private set; }

            public int ExitCount { get; private set; }

            public int UnloadCount { get; private set; }

            public Exception EnterException { get; set; }

            public Exception ExitException { get; set; }

            public Exception UnloadException { get; set; }

            public CancellationToken LastUnloadToken { get; private set; }

            public List<string> UnloadOrder { get; set; }

            public Task PendingActivation { get; set; }

            public async Task ActivateContentAsync(
                CancellationToken cancellationToken = default)
            {
                ActivateCount++;
                if (PendingActivation != null)
                {
                    await PendingActivation;
                }

                cancellationToken.ThrowIfCancellationRequested();
                IsContentActivated = true;
                IsInitialized = true;
            }

            public Task SetAsActiveSceneAsync(
                CancellationToken cancellationToken = default)
            {
                SetActiveCount++;
                return Task.CompletedTask;
            }

            public Task EnterAsync(CancellationToken cancellationToken = default)
            {
                EnterCount++;
                IsInitialized = true;
                if (EnterException != null)
                {
                    throw EnterException;
                }

                IsEntered = true;
                return Task.CompletedTask;
            }

            public Task ExitAsync(CancellationToken cancellationToken = default)
            {
                ExitCount++;
                IsEntered = false;
                if (ExitException != null)
                {
                    throw ExitException;
                }
                return Task.CompletedTask;
            }

            public Task UnloadAsync(CancellationToken cancellationToken = default)
            {
                UnloadCount++;
                UnloadOrder?.Add(SceneId);
                LastUnloadToken = cancellationToken;
                if (UnloadException != null)
                {
                    throw UnloadException;
                }

                IsContentActivated = false;
                IsEntered = false;
                IsInitialized = false;
                return Task.CompletedTask;
            }
        }
    }
}
