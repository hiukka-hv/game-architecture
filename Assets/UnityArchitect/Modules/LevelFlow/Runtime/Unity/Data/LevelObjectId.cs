using UnityEngine;

namespace UnityArchitect.Platforms.Unity.LevelFlow
{
    /// <summary>
    /// A stable identity for one object inside a level, so its data keeps its key when it is renamed or moved.
    /// The editor assigns a GUID and re-rolls it when a duplicated object repeats another id in the same root.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Unity Architect/Level Flow/Level Object Id")]
    public sealed class LevelObjectId : MonoBehaviour
    {
        [SerializeField] private string id;

        public string Id => id;

#if UNITY_EDITOR
        private void Reset()
        {
            AssignIfNeeded();
        }

        private void OnValidate()
        {
            if (!Application.isPlaying)
            {
                AssignIfNeeded();
            }
        }

        private void AssignIfNeeded()
        {
            if (string.IsNullOrEmpty(id) || RepeatsAnEarlierId())
            {
                id = System.Guid.NewGuid().ToString("N");
                UnityEditor.EditorUtility.SetDirty(this);
            }
        }

        private bool RepeatsAnEarlierId()
        {
            foreach (LevelObjectId other in transform.root.GetComponentsInChildren<LevelObjectId>(true))
            {
                if (other == this)
                {
                    return false;
                }

                if (other.id == id)
                {
                    return true;
                }
            }

            return false;
        }
#endif
    }
}
