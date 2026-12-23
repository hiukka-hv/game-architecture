using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Gameplay
{
    internal sealed class LevelTransitionCover
    {
        private LevelTransitionFade _fade;

        public void Create(LevelTransitionFade prefab, GameplaySceneContext scene)
        {
            if (prefab == null || scene == null)
            {
                return;
            }

            // One cover per visit, in the gameplay scene so it goes with it.
            _fade = Object.Instantiate(prefab);
            SceneManager.MoveGameObjectToScene(_fade.gameObject, scene.gameObject.scene);
        }

        public void Destroy()
        {
            if (_fade != null && Application.isPlaying)
            {
                Object.Destroy(_fade.gameObject);
            }
            else if (_fade != null)
            {
                Object.DestroyImmediate(_fade.gameObject);
            }

            _fade = null;
        }

        public Task<bool> RetryAsync(GameplayLevelFlow flow) => RetryBehindAsync(flow, _fade);

        // The level is replaced while the cover hides it; the cover lifts even when the retry fails.
        internal static async Task<bool> RetryBehindAsync(GameplayLevelFlow flow, LevelTransitionFade cover)
        {
            if (cover == null)
            {
                return await flow.ReplayAsync();
            }

            await cover.CoverAsync();
            try
            {
                return await flow.ReplayAsync();
            }
            finally
            {
                if (cover != null)
                {
                    await cover.RevealAsync();
                }
            }
        }
    }
}
