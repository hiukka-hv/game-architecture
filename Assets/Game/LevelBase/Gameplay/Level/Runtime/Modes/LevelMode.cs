using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Game.Gameplay
{
    /// <summary>
    /// The rules of one gameplay mode. Derive from it, add serialized settings and pick the class on a
    /// <see cref="LevelModeDefinition"/>. The base flow loads the level prefab and calls these hooks once per attempt;
    /// one session runs at a time, so per-attempt state may live in non-serialized fields reset in
    /// <see cref="PrepareAsync"/>. Main thread only.
    /// </summary>
    [Serializable]
    public abstract class LevelMode
    {
        /// <summary>
        /// True when the level prefab is made of world objects: it is placed at the scene root and seen through the
        /// main camera instead of under the UI level root.
        /// </summary>
        public virtual bool UsesWorldSpace => false;

        /// <summary>
        /// True when the gameplay route opens the result popup after each settled outcome. Return false when the
        /// mode presents its own results.
        /// </summary>
        public virtual bool ShowsResultPopup => true;

        /// <summary>
        /// Components every level prefab of this mode must contain, such as the board the mode requires from the
        /// session. The editor checks the mode's level catalog against them.
        /// </summary>
        public virtual IReadOnlyList<Type> RequiredLevelComponents => Array.Empty<Type>();

        /// <summary>
        /// Called once when gameplay opens with this mode, before the first level: create what lives as long as the
        /// route and is shared by every level, such as a HUD under <see cref="GameplaySceneContext.ModeHudRoot"/>.
        /// </summary>
        public virtual Task EnterAsync(LevelModeRoute route, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        /// <summary>
        /// Called once when gameplay closes, after the last level is released, also when entering failed part-way:
        /// release what <see cref="EnterAsync"/> created.
        /// </summary>
        public virtual Task ExitAsync(LevelModeRoute route)
        {
            return Task.CompletedTask;
        }

        /// <summary>The campaign of this mode; null uses the default single-address campaign.</summary>
        public virtual ILevelCampaign CreateCampaign(LevelCampaignContext context)
        {
            return null;
        }

        /// <summary>Wires the loaded level: find its components, spawn extra objects, subscribe to rules.</summary>
        public virtual Task PrepareAsync(LevelSession session, CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        /// <summary>Enables play once the level is ready; report the outcome through the session.</summary>
        public virtual void Begin(LevelSession session)
        {
        }

        /// <summary>
        /// True while the level's opening still moves after <see cref="Begin"/> (pieces arriving, the board settling).
        /// A level tutorial starts only once this is false, so it never points at something still moving.
        /// </summary>
        public virtual bool IsOpening(LevelSession session)
        {
            return false;
        }

        /// <summary>Whether a lost attempt can be revived; return false to settle a loss at once.</summary>
        public virtual bool CanRevive(LevelSession session)
        {
            return false;
        }

        /// <summary>Restores a lost attempt so it can resume; return true only when play can continue.</summary>
        public virtual Task<bool> TryReviveAsync(LevelSession session, CancellationToken cancellationToken)
        {
            return Task.FromResult(false);
        }

        /// <summary>
        /// True while content this mode created could not be released yet. The level is then kept and
        /// <see cref="ReleaseAsync"/> is called again on the next release; retry only what is still pending.
        /// </summary>
        public virtual bool HasPendingCleanup => false;

        /// <summary>Undoes <see cref="PrepareAsync"/> before the level instance is released.</summary>
        public virtual Task ReleaseAsync(LevelSession session)
        {
            return Task.CompletedTask;
        }
    }
}
