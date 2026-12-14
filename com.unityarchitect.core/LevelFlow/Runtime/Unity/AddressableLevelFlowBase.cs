using System;
using System.Threading;
using System.Threading.Tasks;
using UnityArchitect.Platforms.Unity.Resource;
using UnityArchitect.Systems.LevelFlow;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.LevelFlow
{
    /// <summary>
    /// Owns an Addressable level instance for each attempt on the Unity main thread. A null parent puts the level at
    /// the root of the active scene, for levels made of world objects.
    /// </summary>
    public abstract class AddressableLevelFlowBase : LevelFlowBase
    {
        private readonly IUnityResourceService _resources;
        private readonly Transform _parent;
        private IUnityResourceInstanceHandle _instance;
        // Read once at creation: leaving Play Mode or quitting can destroy it before the release runs, and the
        // handle then refuses to return it.
        private GameObject _levelObject;
        private bool _unbound;

        protected AddressableLevelFlowBase(
            ILevelProgression progression,
            IUnityResourceService resources,
            Transform parent,
            ILevelRevive revive = null)
            : base(progression, revive)
        {
            _resources = resources ?? throw new ArgumentNullException(nameof(resources));
            _parent = parent;
        }

        protected sealed override async Task PrepareLevelAsync(LevelRun run, CancellationToken token)
        {
            _instance = await _resources.InstantiateHandleAsync(
                run.Selection.ContentKey, _parent, cancellationToken: token);
            _levelObject = _instance.Instance;
            token.ThrowIfCancellationRequested();
            await ConfigureLevelAsync(run, _levelObject, token);
        }

        /// <summary>
        /// True while the level instance could not be released yet; the next release retries it without
        /// unbinding again.
        /// </summary>
        public bool HasPendingCleanup => _instance != null && _unbound;

        protected sealed override async Task ReleaseGameplayAsync(LevelRun run)
        {
            IUnityResourceInstanceHandle instance = _instance;
            if (instance == null)
            {
                return;
            }

            Exception unbindFailure = null;
            if (!_unbound || HasPendingUnbind)
            {
                _unbound = true;
                try
                {
                    await UnbindLevelAsync(run, _levelObject);
                }
                catch (Exception exception)
                {
                    unbindFailure = exception;
                }
            }

            if (HasPendingUnbind)
            {
                throw unbindFailure ?? new InvalidOperationException(
                    $"Content bound to level '{instance.Key}' still owns cleanup.");
            }

            Exception releaseFailure = null;
            try
            {
                instance.Release();
            }
            catch (Exception exception)
            {
                releaseFailure = exception;
            }

            if (!instance.IsReleased)
            {
                releaseFailure ??= new InvalidOperationException(
                    $"Level instance '{instance.Key}' still owns cleanup.");
                throw Combine(unbindFailure, releaseFailure);
            }

            _instance = null;
            _levelObject = null;
            _unbound = false;
            if (unbindFailure != null || releaseFailure != null)
            {
                throw Combine(unbindFailure, releaseFailure);
            }
        }

        private static Exception Combine(Exception first, Exception second)
        {
            if (first == null || second == null)
            {
                return first ?? second;
            }

            return new AggregateException("Releasing the level failed.", first, second);
        }

        /// <summary>
        /// True while content bound in <see cref="UnbindLevelAsync"/> could not be released yet. The level instance
        /// is then kept and the next release calls <see cref="UnbindLevelAsync"/> again, which must retry only what
        /// is still pending.
        /// </summary>
        protected virtual bool HasPendingUnbind => false;

        protected abstract Task ConfigureLevelAsync(LevelRun run, GameObject instance, CancellationToken token);

        /// <summary>
        /// Undoes <see cref="ConfigureLevelAsync"/>. The instance may already be destroyed (it compares equal to
        /// null) when Play Mode ends or the application quits; release what was bound without touching it.
        /// </summary>
        protected virtual Task UnbindLevelAsync(LevelRun run, GameObject instance)
        {
            return Task.CompletedTask;
        }
    }
}
