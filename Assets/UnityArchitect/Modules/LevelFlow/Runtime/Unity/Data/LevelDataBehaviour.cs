using System;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace UnityArchitect.Platforms.Unity.LevelFlow
{
    /// <summary>
    /// Base for a component that saves its data as a serializable class through JsonUtility. The key is the
    /// object's <see cref="LevelObjectId"/> plus the component type, or the type alone without an id.
    /// </summary>
    public abstract class LevelDataBehaviour<TData> : MonoBehaviour, ILevelDataParticipant
        where TData : class
    {
        public virtual string DataKey
        {
            get
            {
                LevelObjectId objectId = GetComponent<LevelObjectId>();
                return objectId ? $"{objectId.Id}:{GetType().Name}" : GetType().Name;
            }
        }

        public string Capture()
        {
            return JsonUtility.ToJson(CaptureData());
        }

        public Task RestoreAsync(string json, CancellationToken cancellationToken)
        {
            TData data = JsonUtility.FromJson<TData>(json)
                ?? throw new InvalidOperationException($"'{DataKey}' received empty level data.");
            RestoreData(data);
            return Task.CompletedTask;
        }

        protected abstract TData CaptureData();

        protected abstract void RestoreData(TData data);
    }
}
