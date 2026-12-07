using System;
using System.Collections;
using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using UnityEngine;

namespace PixelFrontier.World
{
    public readonly struct GeneratedSpawnPoint
    {
        public float X { get; }
        public float Y { get; }
        public int PoolIndex { get; }

        public GeneratedSpawnPoint(float x, float y, int poolIndex)
        {
            X = x;
            Y = y;
            PoolIndex = poolIndex;
        }
    }

    public sealed class GeneratedWorldLayout
    {
        public readonly List<GeneratedSpawnPoint> Platforms = new();
        public readonly List<GeneratedSpawnPoint> Resources = new();
        public readonly List<GeneratedSpawnPoint> Enemies = new();
        public readonly List<float> ChestXs = new();
    }

    /// <summary>
    /// Deterministic procedural world generator for Exploration mode (GDD 5.2).
    /// </summary>
    public sealed class WorldGenerator : MonoBehaviour
    {
        [SerializeField] private WorldConfigSO defaultWorldConfig;
        [SerializeField] private WorldCatalogSO worldCatalog;
        [SerializeField] private Sprite groundSprite;
        [SerializeField] private Sprite platformSprite;
        [SerializeField] private GameObject lootChestPrefab;
        [SerializeField] private float worldHalfWidth = 28f;

        private bool _generated;

        private void Awake()
        {
            if (worldCatalog != null && worldCatalog.worlds != null)
            {
                CoopCombatRegistry.RegisterWorlds(worldCatalog.worlds);
            }
        }

        private void Start()
        {
            if (CoopRuntimeBridge.IsCoopClient && !CoopRuntimeBridge.HasSyncedWorldState)
            {
                StartCoroutine(WaitForCoopWorldSyncAndGenerate());
                return;
            }

            GenerateActiveWorld();
        }

        private IEnumerator WaitForCoopWorldSyncAndGenerate()
        {
            float timeout = 2.0f;
            while (timeout > 0f && !CoopRuntimeBridge.HasSyncedWorldState)
            {
                timeout -= Time.unscaledDeltaTime;
                yield return null;
            }

            GenerateActiveWorld();
        }

        private void GenerateActiveWorld()
        {
            if (_generated) return;
            _generated = true;

            WorldConfigSO config = ResolveActiveWorldConfig();
            int seed = CoopRuntimeBridge.IsCoopSessionActive && CoopRuntimeBridge.ActiveWorldSeed != 0
                ? CoopRuntimeBridge.ActiveWorldSeed
                : (config != null ? config.defaultSeed : 12345);

            if (config != null)
            {
                GenerateFromConfig(config, seed);
            }
        }

        private WorldConfigSO ResolveActiveWorldConfig()
        {
            if (CoopRuntimeBridge.IsCoopSessionActive && !string.IsNullOrEmpty(CoopRuntimeBridge.ActiveWorldId))
            {
                WorldConfigSO synced = worldCatalog != null
                    ? worldCatalog.FindById(CoopRuntimeBridge.ActiveWorldId)
                    : CoopCombatRegistry.ResolveWorldById(CoopRuntimeBridge.ActiveWorldId);
                if (synced != null && synced.mode == GameModeType.Exploration)
                {
                    WorldSelectionState.SelectedWorld = synced;
                    return synced;
                }
            }

            return WorldSelectionState.SelectedWorld != null &&
                   WorldSelectionState.SelectedWorld.mode == GameModeType.Exploration
                ? WorldSelectionState.SelectedWorld
                : defaultWorldConfig;
        }

        public static GeneratedWorldLayout GenerateLayout(
            int seed,
            float halfWidth,
            int resourcePoolLength,
            int enemyPoolLength)
        {
            var rng = new System.Random(seed);
            var layout = new GeneratedWorldLayout();

            // Platforms
            int platformCount = 4;
            for (int i = 0; i < platformCount; i++)
            {
                float px = -halfWidth + 8f + (i * ((halfWidth * 2f - 16f) / Mathf.Max(1, platformCount - 1)));
                float py = 2.4f + (float)(rng.NextDouble() * 1.6);
                layout.Platforms.Add(new GeneratedSpawnPoint(px, py, 0));
            }

            // Resources
            if (resourcePoolLength > 0)
            {
                int resCount = 10;
                for (int i = 0; i < resCount; i++)
                {
                    float rx = -halfWidth + 4f + (float)(rng.NextDouble() * (halfWidth * 2f - 8f));
                    if (Mathf.Abs(rx) < 2.2f) rx += 3f; // Keep spawn clear
                    layout.Resources.Add(new GeneratedSpawnPoint(rx, 0f, rng.Next(0, resourcePoolLength)));
                }
            }

            // Enemies
            if (enemyPoolLength > 0)
            {
                int enemyCount = 6;
                for (int i = 0; i < enemyCount; i++)
                {
                    float ex = -halfWidth + 6f + (float)(rng.NextDouble() * (halfWidth * 2f - 12f));
                    if (Mathf.Abs(ex) < 4.5f) ex += ex >= 0 ? 5f : -5f;
                    layout.Enemies.Add(new GeneratedSpawnPoint(ex, 0.05f, rng.Next(0, enemyPoolLength)));
                }
            }

            // Loot Chests
            for (int i = 0; i < 2; i++)
            {
                float cx = i == 0 ? -halfWidth * 0.55f : halfWidth * 0.55f;
                cx += (float)(rng.NextDouble() * 3.0 - 1.5);
                layout.ChestXs.Add(cx);
            }

            return layout;
        }

        public void GenerateFromConfig(WorldConfigSO config, int seed)
        {
            int resLen = config.resourcePool != null ? config.resourcePool.Length : 0;
            int enemyLen = config.enemyPool != null ? config.enemyPool.Length : 0;

            GeneratedWorldLayout layout = GenerateLayout(seed, worldHalfWidth, resLen, enemyLen);

            var root = new GameObject("GeneratedWorld");

            // Apply biome-specific multi-layer parallax sprites & sky color (v0.7.1)
            ApplyBiomeParallaxVisuals(config);

            // Platforms
            if (platformSprite != null)
            {
                for (int i = 0; i < layout.Platforms.Count; i++)
                {
                    GeneratedSpawnPoint p = layout.Platforms[i];
                    var plat = new GameObject($"Platform_{i}");
                    plat.layer = 8; // Ground
                    plat.transform.SetParent(root.transform, false);
                    plat.transform.position = new Vector3(p.X, p.Y, 0f);
                    var sr = plat.AddComponent<SpriteRenderer>();
                    sr.sprite = platformSprite;
                    sr.drawMode = SpriteDrawMode.Tiled;
                    sr.size = new Vector2(5f, 0.75f);
                    sr.sortingOrder = 1;
                    plat.AddComponent<BoxCollider2D>().size = new Vector2(5f, 0.75f);
                }
            }

            // Resources
            for (int i = 0; i < layout.Resources.Count; i++)
            {
                GeneratedSpawnPoint r = layout.Resources[i];
                GameObject prefab = config.resourcePool[r.PoolIndex];
                if (prefab != null)
                {
                    Instantiate(prefab, new Vector3(r.X, r.Y, 0f), Quaternion.identity, root.transform);
                }
            }

            // Enemies (Authoritative Host-only spawning in Co-op; Clients receive NetworkObject enemies from Host)
            if (!CoopRuntimeBridge.IsCoopClient)
            {
                for (int i = 0; i < layout.Enemies.Count; i++)
                {
                    GeneratedSpawnPoint e = layout.Enemies[i];
                    EnemyDataSO data = config.enemyPool[e.PoolIndex];
                    if (data != null && data.prefab != null)
                    {
                        Vector3 pos = new(e.X, e.Y, 0f);
                        if (CoopRuntimeBridge.IsCoopHost && CoopRuntimeBridge.OnHostSpawnNetworkEnemy != null)
                        {
                            CoopRuntimeBridge.OnHostSpawnNetworkEnemy(data.prefab, pos, Quaternion.identity);
                        }
                        else
                        {
                            Instantiate(data.prefab, pos, Quaternion.identity, root.transform);
                        }
                    }
                }

                // Spawn exploration biome boss at the far right edge if configured (e.g., Profundidades Ígneas unlocks Secondary Weapon!)
                if (config.bossPrefab != null)
                {
                    Vector3 bossPos = new(worldHalfWidth - 5.5f, 0.1f, 0f);
                    if (CoopRuntimeBridge.IsCoopHost && CoopRuntimeBridge.OnHostSpawnNetworkEnemy != null)
                    {
                        CoopRuntimeBridge.OnHostSpawnNetworkEnemy(config.bossPrefab, bossPos, Quaternion.identity);
                    }
                    else
                    {
                        Instantiate(config.bossPrefab, bossPos, Quaternion.identity, root.transform);
                    }
                }
            }

            // Loot Chests
            if (lootChestPrefab != null)
            {
                for (int i = 0; i < layout.ChestXs.Count; i++)
                {
                    Instantiate(lootChestPrefab, new Vector3(layout.ChestXs[i], 0f, 0f), Quaternion.identity, root.transform);
                }
            }

            if (Camera.main != null)
            {
                Camera.main.backgroundColor = config.ambientColor;
            }

            ParallaxBackground2D[] parallaxLayers = UnityEngine.Object.FindObjectsByType<ParallaxBackground2D>(FindObjectsInactive.Include);
            for (int i = 0; i < parallaxLayers.Length; i++)
            {
                if (parallaxLayers[i] != null && parallaxLayers[i].TryGetComponent(out SpriteRenderer sr))
                {
                    if (parallaxLayers[i].name.Contains("Sky") && config.skyBackgroundSprite != null)
                    {
                        sr.sprite = config.skyBackgroundSprite;
                        sr.color = Color.white;
                    }
                    else if (parallaxLayers[i].name.Contains("Mountains") && config.farParallaxSprite != null)
                    {
                        sr.sprite = config.farParallaxSprite;
                        sr.color = Color.white;
                    }
                    else if (parallaxLayers[i].name.Contains("Trees") && config.midParallaxSprite != null)
                    {
                        sr.sprite = config.midParallaxSprite;
                        sr.color = Color.white;
                    }
                    else
                    {
                        sr.color = Color.Lerp(Color.white, config.ambientColor, parallaxLayers[i].name.Contains("Mountains") ? 0.45f : 0.25f);
                    }
                }
            }

            if (CoopRuntimeBridge.IsCoopClient)
            {
                CoopRuntimeBridge.OnClientRequestLateJoinWorldDelta?.Invoke();
            }
        }

        private static void ApplyBiomeParallaxVisuals(WorldConfigSO config)
        {
            if (config == null || config.skyBackgroundSprite == null) return;
            GameObject skyGo = GameObject.Find("Parallax_Sky");
            if (skyGo != null && skyGo.TryGetComponent(out SpriteRenderer skySr))
            {
                skySr.sprite = config.skyBackgroundSprite;
                skySr.color = Color.white;
            }
        }
    }
}
