using UnityEngine;

namespace Game.Persistent
{
    [CreateAssetMenu(fileName = "PlayerCloudConfig", menuName = "Game/Cloud/Player Cloud")]
    public sealed class PlayerCloudConfig : ScriptableObject
    {
        [SerializeField]
        [Tooltip("Choose one cloud asset. Its login list and backend are used for this application lifetime.")]
        private PlayerProgressCloudConfig selectedCloud;

        public PlayerProgressCloudConfig SelectedCloud => selectedCloud;
        public void Validate() => selectedCloud?.Validate();
    }
}
