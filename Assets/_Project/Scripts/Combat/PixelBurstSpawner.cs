using PixelFrontier.Core;
using UnityEngine;

namespace PixelFrontier.Combat
{
    /// <summary>
    /// Prewarms and spawns pooled pixel-art particle bursts for trees, rocks, and enemies.
    /// </summary>
    public sealed class PixelBurstSpawner : MonoBehaviour
    {
        public static PixelBurstSpawner Instance { get; private set; }

        [SerializeField] private GameObject woodChipPrefab;
        [SerializeField] private GameObject stoneSparkPrefab;
        [SerializeField] private GameObject slimeDropPrefab;
        [SerializeField] private int prewarmEach = 18;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            if (ObjectPool.Instance == null) return;
            if (woodChipPrefab != null) ObjectPool.Instance.Prewarm(woodChipPrefab, prewarmEach);
            if (stoneSparkPrefab != null) ObjectPool.Instance.Prewarm(stoneSparkPrefab, prewarmEach);
            if (slimeDropPrefab != null) ObjectPool.Instance.Prewarm(slimeDropPrefab, prewarmEach);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void SpawnResourceHit(Vector3 position, string nodeName, int count = 5)
        {
            bool isTree = !string.IsNullOrEmpty(nodeName) &&
                          (nodeName.IndexOf("Árbol", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                           nodeName.IndexOf("Arbol", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
                           nodeName.IndexOf("Tree", System.StringComparison.OrdinalIgnoreCase) >= 0);

            GameObject prefab = isTree ? woodChipPrefab : stoneSparkPrefab;
            Color tint = isTree
                ? new Color(0.76f, 0.56f, 0.28f, 1f)
                : new Color(1.0f, 0.88f, 0.45f, 1f);
            SpawnBurst(prefab, position, tint, count);
        }

        public void SpawnEnemyHit(Vector3 position, string enemyId, int count = 5)
        {
            Color tint = ResolveEnemyTint(enemyId);
            SpawnBurst(slimeDropPrefab, position, tint, count);
        }

        public void SpawnEnemyDefeat(Vector3 position, string enemyId, int count = 9)
        {
            Color tint = ResolveEnemyTint(enemyId);
            SpawnBurst(slimeDropPrefab, position + new Vector3(0f, 0.4f, 0f), tint, count);
        }

        private void SpawnBurst(GameObject prefab, Vector3 position, Color tint, int count)
        {
            if (prefab == null || ObjectPool.Instance == null) return;

            for (int i = 0; i < count; i++)
            {
                Vector3 spawnPos = position + new Vector3(Random.Range(-0.18f, 0.18f), Random.Range(-0.12f, 0.18f), 0f);
                GameObject go = ObjectPool.Instance.Spawn(prefab, spawnPos, Quaternion.identity);
                if (go != null && go.TryGetComponent(out PixelBurstParticle particle))
                {
                    Vector2 vel = new Vector2(Random.Range(-3.2f, 3.2f), Random.Range(2.2f, 5.4f));
                    particle.Launch(vel, tint, Random.Range(-360f, 360f));
                }
            }
        }

        private static Color ResolveEnemyTint(string enemyId)
        {
            if (string.IsNullOrEmpty(enemyId)) return new Color(0.45f, 0.92f, 0.50f, 1f);
            string lower = enemyId.ToLowerInvariant();
            if (lower.Contains("slime") || lower.Contains("toxic")) return new Color(0.42f, 0.95f, 0.48f, 1f);
            if (lower.Contains("lava") || lower.Contains("demon")) return new Color(1.0f, 0.48f, 0.22f, 1f);
            if (lower.Contains("ice") || lower.Contains("arctic")) return new Color(0.65f, 0.90f, 1.0f, 1f);
            if (lower.Contains("skeleton") || lower.Contains("stone")) return new Color(0.86f, 0.86f, 0.88f, 1f);
            return new Color(0.74f, 0.48f, 0.95f, 1f);
        }
    }
}
