using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PixelFrontier.Core
{
    /// <summary>
    /// Central object pool for projectiles, enemies, particles, pickups, and floating damage numbers.
    /// </summary>
    public class ObjectPool : MonoBehaviour
    {
        private sealed class PoolEntry
        {
            public readonly GameObject Prefab;
            public readonly Transform Container;
            public readonly Stack<GameObject> Available = new();
            public int ActiveCount;

            public PoolEntry(GameObject prefab, Transform container)
            {
                Prefab = prefab;
                Container = container;
            }
        }

        public static ObjectPool Instance { get; private set; }

        private readonly Dictionary<EntityId, PoolEntry> _pools = new();
        private readonly List<GameObject> _activeInstances = new();

        public int ActiveTotalCount => _activeInstances.Count;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                enabled = false;
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (Application.isPlaying && transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        private void OnEnable()
        {
            SceneManager.sceneUnloaded += HandleSceneUnloaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
        }

        private void HandleSceneUnloaded(Scene unloadedScene)
        {
            DespawnAllActive();
        }

        public int DespawnAllActive()
        {
            int count = 0;
            for (int i = _activeInstances.Count - 1; i >= 0; i--)
            {
                GameObject go = _activeInstances[i];
                if (go == null)
                {
                    _activeInstances.RemoveAt(i);
                    continue;
                }
                bool wasActive = !go.TryGetComponent(out PooledInstance pooled) || !pooled.IsInPool;
                Despawn(go);
                if (wasActive)
                {
                    count++;
                }
            }
            _activeInstances.Clear();
            foreach (PoolEntry entry in _pools.Values)
            {
                entry.ActiveCount = 0;
            }
            return count;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void Prewarm(GameObject prefab, int count)
        {
            if (prefab == null || count <= 0) return;

            PoolEntry entry = GetOrCreatePool(prefab);
            EntityId prefabId = prefab.GetEntityId();

            for (int i = 0; i < count; i++)
            {
                GameObject instance = CreateInstance(entry, prefabId);
                instance.SetActive(false);
                if (instance.TryGetComponent(out PooledInstance pooled))
                {
                    pooled.MarkInPoolSilently();
                }
                entry.Available.Push(instance);
            }
        }

        public GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation, Transform parent = null)
        {
            if (Instance == null) Instance = this;
            if (prefab == null) return null;

            PoolEntry entry = GetOrCreatePool(prefab);
            EntityId prefabId = prefab.GetEntityId();
            GameObject instance = null;

            while (entry.Available.Count > 0 && instance == null)
            {
                instance = entry.Available.Pop();
            }

            if (instance == null)
            {
                instance = CreateInstance(entry, prefabId);
            }

            Transform instanceTransform = instance.transform;
            if (parent != null)
            {
                instanceTransform.SetParent(parent, worldPositionStays: false);
            }
            else if (instanceTransform.parent != null)
            {
                instanceTransform.SetParent(null, worldPositionStays: false);
            }

            instanceTransform.SetPositionAndRotation(position, rotation);
            instance.SetActive(true);
            entry.ActiveCount++;
            if (!_activeInstances.Contains(instance))
            {
                _activeInstances.Add(instance);
            }

            if (instance.TryGetComponent(out PooledInstance pooled))
            {
                pooled.NotifySpawned();
            }

            return instance;
        }

        public T Spawn<T>(T prefab, Vector3 position, Quaternion rotation, Transform parent = null) where T : Component
        {
            if (prefab == null) return null;
            GameObject spawned = Spawn(prefab.gameObject, position, rotation, parent);
            return spawned != null ? spawned.GetComponent<T>() : null;
        }

        public void Despawn(GameObject instance)
        {
            if (instance == null) return;

            if (!instance.TryGetComponent(out PooledInstance pooled) || pooled.PoolOwner != this)
            {
                Destroy(instance);
                return;
            }

            if (pooled.IsInPool)
            {
                return;
            }

            if (!_pools.TryGetValue(pooled.PrefabId, out PoolEntry entry))
            {
                Destroy(instance);
                return;
            }

            pooled.NotifyReturned();
            instance.SetActive(false);
            instance.transform.SetParent(entry.Container, worldPositionStays: false);
            _activeInstances.Remove(instance);

            if (entry.ActiveCount > 0)
            {
                entry.ActiveCount--;
            }

            entry.Available.Push(instance);
        }

        public void Despawn(Component component)
        {
            if (component != null)
            {
                Despawn(component.gameObject);
            }
        }

        public int GetAvailableCount(GameObject prefab)
        {
            if (prefab == null) return 0;
            return _pools.TryGetValue(prefab.GetEntityId(), out PoolEntry entry) ? entry.Available.Count : 0;
        }

        public int GetActiveCount(GameObject prefab)
        {
            if (prefab == null) return 0;
            return _pools.TryGetValue(prefab.GetEntityId(), out PoolEntry entry) ? entry.ActiveCount : 0;
        }

        public void ClearPool(GameObject prefab)
        {
            if (prefab == null) return;

            EntityId prefabId = prefab.GetEntityId();
            if (!_pools.TryGetValue(prefabId, out PoolEntry entry))
            {
                return;
            }

            for (int i = _activeInstances.Count - 1; i >= 0; i--)
            {
                GameObject active = _activeInstances[i];
                if (active == null)
                {
                    _activeInstances.RemoveAt(i);
                    continue;
                }
                if (active.TryGetComponent(out PooledInstance pooled) && pooled.PrefabId == prefabId)
                {
                    _activeInstances.RemoveAt(i);
                    DestroyObjectSafely(active);
                }
            }
            entry.ActiveCount = 0;

            while (entry.Available.Count > 0)
            {
                GameObject instance = entry.Available.Pop();
                DestroyObjectSafely(instance);
            }

            if (entry.Container != null)
            {
                DestroyObjectSafely(entry.Container.gameObject);
            }

            _pools.Remove(prefabId);
        }

        public void ClearAllPools()
        {
            for (int i = _activeInstances.Count - 1; i >= 0; i--)
            {
                DestroyObjectSafely(_activeInstances[i]);
            }
            _activeInstances.Clear();

            foreach (KeyValuePair<EntityId, PoolEntry> kvp in _pools)
            {
                PoolEntry entry = kvp.Value;
                entry.ActiveCount = 0;
                while (entry.Available.Count > 0)
                {
                    DestroyObjectSafely(entry.Available.Pop());
                }

                if (entry.Container != null)
                {
                    DestroyObjectSafely(entry.Container.gameObject);
                }
            }

            _pools.Clear();
        }

        private PoolEntry GetOrCreatePool(GameObject prefab)
        {
            EntityId prefabId = prefab.GetEntityId();
            if (_pools.TryGetValue(prefabId, out PoolEntry existing))
            {
                return existing;
            }

            var containerGo = new GameObject($"Pool_{prefab.name}");
            containerGo.transform.SetParent(transform, worldPositionStays: false);

            var entry = new PoolEntry(prefab, containerGo.transform);
            _pools.Add(prefabId, entry);
            return entry;
        }

        private GameObject CreateInstance(PoolEntry entry, EntityId prefabId)
        {
            GameObject instance = Instantiate(entry.Prefab, entry.Container);
            if (!instance.TryGetComponent(out PooledInstance pooled))
            {
                pooled = instance.AddComponent<PooledInstance>();
            }
            pooled.Initialize(prefabId, this);
            return instance;
        }

        private static void DestroyObjectSafely(Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying)
            {
                Destroy(obj);
            }
            else
            {
                DestroyImmediate(obj);
            }
        }
    }
}
