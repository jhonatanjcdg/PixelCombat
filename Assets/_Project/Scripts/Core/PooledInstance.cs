using UnityEngine;

namespace PixelFrontier.Core
{
    /// <summary>
    /// Implemented by components on pooled prefabs that need spawn/despawn lifecycle hooks.
    /// </summary>
    public interface IPoolable
    {
        void OnSpawnFromPool();
        void OnReturnToPool();
    }

    /// <summary>
    /// Tracks pool ownership and caches <see cref="IPoolable"/> callbacks for a pooled instance.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PooledInstance : MonoBehaviour
    {
        public EntityId PrefabId { get; private set; }
        public bool IsInPool { get; private set; }
        public ObjectPool PoolOwner { get; private set; }

        private IPoolable[] _poolables;
        private bool _initialized;

        public void Initialize(EntityId prefabId, ObjectPool owner)
        {
            PrefabId = prefabId;
            PoolOwner = owner;
            if (!_initialized)
            {
                _poolables = GetComponentsInChildren<IPoolable>(true);
                _initialized = true;
            }
        }

        public void MarkInPoolSilently()
        {
            IsInPool = true;
        }

        public void NotifySpawned()
        {
            IsInPool = false;
            if (_poolables == null) return;

            for (int i = 0; i < _poolables.Length; i++)
            {
                _poolables[i].OnSpawnFromPool();
            }
        }

        public void NotifyReturned()
        {
            IsInPool = true;
            if (_poolables == null) return;

            for (int i = 0; i < _poolables.Length; i++)
            {
                _poolables[i].OnReturnToPool();
            }
        }
    }
}
