using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.LevelFlow;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.LevelFlow
{
    /// <summary>Owns an Addressable level instance for each attempt on the Unity main thread.</summary>
    public abstract class AddressableLevelFlowBase : LevelFlowBase
    {
        private readonly IUnityResourceService _resources;
        private readonly Transform _parent;
        private IUnityResourceInstanceHandle _instance;

        protected AddressableLevelFlowBase(
            ILevelProgression progression,
            IUnityResourceService resources,
            Transform parent,
            ILevelRevive revive = null)
            : base(progression, revive)
        {
            _resources = resources ?? throw new ArgumentNullException(nameof(resources));
            _parent = parent ? parent : throw new ArgumentNullException(nameof(parent));
        }

        protected sealed override async Task PrepareLevelAsync(LevelRun run, CancellationToken token)
        {
            _instance = await _resources.InstantiateHandleAsync(
                run.Selection.ContentKey, _parent, cancellationToken: token);
            token.ThrowIfCancellationRequested();
            await ConfigureLevelAsync(run, _instance.Instance, token);
        }

        protected sealed override async Task ReleaseGameplayAsync(LevelRun run)
        {
            if (_instance == null)
            {
                return;
            }

            try
            {
                await UnbindLevelAsync(run, _instance.Instance);
            }
            finally
            {
                _instance.Release();
                _instance = null;
            }
        }

        protected abstract Task ConfigureLevelAsync(LevelRun run, GameObject instance, CancellationToken token);

        protected virtual Task UnbindLevelAsync(LevelRun run, GameObject instance)
        {
            return Task.CompletedTask;
        }
    }
}
