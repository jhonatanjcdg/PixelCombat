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
        public int ZoneIndex { get; }

        public GeneratedSpawnPoint(float x, float y, int poolIndex, int zoneIndex = 0)
        {
            X = x;
            Y = y;
            PoolIndex = poolIndex;
            ZoneIndex = zoneIndex;
        }
    }

    public sealed class GeneratedWorldLayout
    {
        public readonly List<GeneratedSpawnPoint> Platforms = new();
        public readonly List<GeneratedSpawnPoint> Resources = new();
        public readonly List<GeneratedSpawnPoint> Enemies = new();
        public readonly List<float> ChestXs = new();
        public int ZoneCount = 1;
        public float StartX = -28f;
        public float EndX = 28f;
        public bool HasEndBoss;
        public float EndBossX;
    }

    /// <summary>
    /// Deterministic procedural world generator for scalable multi-zone Exploration mode.
    /// </summary>
    public sealed class WorldGenerator : MonoBehaviour
    {
        [SerializeField] private WorldConfigSO defaultWorldConfig;
        [SerializeField] private WorldCatalogSO worldCatalog;
        [SerializeField] private Sprite groundSprite;
        [SerializeField] private Sprite platformSprite;
        [SerializeField] private Sprite returnPortalSprite;
        [SerializeField] private GameObject lootChestPrefab;
        [SerializeField] private float worldHalfWidth = 28f;

        private bool _generated;
        private GameObject _worldRoot;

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
            var layout = new GeneratedWorldLayout
            {
                ZoneCount = 1,
                StartX = -halfWidth,
                EndX = halfWidth
            };

            int platformCount = 4;
            for (int i = 0; i < platformCount; i++)
            {
                float px = -halfWidth + 8f + (i * ((halfWidth * 2f - 16f) / Mathf.Max(1, platformCount - 1)));
                float py = 2.4f + (float)(rng.NextDouble() * 1.6);
                layout.Platforms.Add(new GeneratedSpawnPoint(px, py, 0, 0));
            }

            if (resourcePoolLength > 0)
            {
                int resCount = 10;
                for (int i = 0; i < resCount; i++)
                {
                    float rx = -halfWidth + 4f + (float)(rng.NextDouble() * (halfWidth * 2f - 8f));
                    if (Mathf.Abs(rx) < 2.2f) rx += 3f;
                    layout.Resources.Add(new GeneratedSpawnPoint(rx, 0f, rng.Next(0, resourcePoolLength), 0));
                }
            }

            if (enemyPoolLength > 0)
            {
                int enemyCount = 6;
                for (int i = 0; i < enemyCount; i++)
                {
                    float ex = -halfWidth + 6f + (float)(rng.NextDouble() * (halfWidth * 2f - 12f));
                    if (Mathf.Abs(ex) < 4.5f) ex += ex >= 0 ? 5f : -5f;
                    layout.Enemies.Add(new GeneratedSpawnPoint(ex, 0.05f, rng.Next(0, enemyPoolLength), 0));
                }
            }

            for (int i = 0; i < 2; i++)
            {
                float cx = i == 0 ? -halfWidth * 0.55f : halfWidth * 0.55f;
                cx += (float)(rng.NextDouble() * 3.0 - 1.5);
                layout.ChestXs.Add(cx);
            }

            return layout;
        }

        public static GeneratedWorldLayout GenerateMultizoneLayout(
            int seed,
            int zoneCount,
            float zoneWidth,
            int resourcePoolLength,
            int enemyPoolLength,
            float endBossSpawnChance)
        {
            int zones = Mathf.Clamp(zoneCount, 1, WorldConfigSO.MaxZoneCount);
            float zWidth = Mathf.Max(22f, zoneWidth);
            var rng = new System.Random(seed);

            float startX = -10f;
            float endX = startX + zones * zWidth;
            var layout = new GeneratedWorldLayout
            {
                ZoneCount = zones,
                StartX = startX,
                EndX = endX
            };

            for (int z = 0; z < zones; z++)
            {
                float zStart = startX + z * zWidth;
                float zEnd = zStart + zWidth;

                // 3 platforms per zone
                for (int p = 0; p < 3; p++)
                {
                    float px = zStart + 6f + p * ((zWidth - 12f) / 2f) + (float)(rng.NextDouble() * 2.0 - 1.0);
                    float py = 2.3f + (float)(rng.NextDouble() * 1.8);
                    layout.Platforms.Add(new GeneratedSpawnPoint(px, py, 0, z));
                }

                // Resources per zone (bias rightward toward higher-index rare ore nodes!)
                if (resourcePoolLength > 0)
                {
                    int resPerZone = 5 + (z == 1 || z == 2 ? 1 : 0);
                    for (int r = 0; r < resPerZone; r++)
                    {
                        float rx = zStart + 3.5f + (float)(rng.NextDouble() * (zWidth - 7f));
                        if (z == 0 && Mathf.Abs(rx) < 3.0f) rx += rx >= 0f ? 3.5f : -3.5f;

                        int poolIdx;
                        if (resourcePoolLength > 1 && z >= 2 && rng.NextDouble() < 0.70)
                        {
                            poolIdx = rng.Next(1, resourcePoolLength);
                        }
                        else
                        {
                            poolIdx = rng.Next(0, resourcePoolLength);
                        }
                        layout.Resources.Add(new GeneratedSpawnPoint(rx, 0f, poolIdx, z));
                    }
                }

                // Enemies per zone: increasing count rightward
                if (enemyPoolLength > 0)
                {
                    int enemiesPerZone = 2 + Mathf.Min(z, 5);
                    for (int e = 0; e < enemiesPerZone; e++)
                    {
                        float ex = zStart + 4.5f + (float)(rng.NextDouble() * (zWidth - 9f));
                        if (z == 0 && Mathf.Abs(ex) < 5.0f) ex += ex >= 0f ? 5.2f : -5.2f;
                        int poolIdx = enemyPoolLength > 1 && z >= 2
                            ? rng.Next(Mathf.Min(1, enemyPoolLength - 1), enemyPoolLength)
                            : rng.Next(0, enemyPoolLength);
                        layout.Enemies.Add(new GeneratedSpawnPoint(ex, 0.05f, poolIdx, z));
                    }
                }

                // 1 Chest per zone + bonus Sanctuary Chest in final zone
                float chestX = zStart + zWidth * 0.55f + (float)(rng.NextDouble() * 4.0 - 2.0);
                if (z == 0 && Mathf.Abs(chestX) < 3.5f) chestX += 4.0f;
                layout.ChestXs.Add(chestX);
                if (z == zones - 1 && zones >= 2)
                {
                    layout.ChestXs.Add(zEnd - 4.5f);
                }
            }

            if (endBossSpawnChance > 0f && rng.NextDouble() <= Mathf.Clamp01(endBossSpawnChance))
            {
                layout.HasEndBoss = true;
                layout.EndBossX = endX - 10.5f;
            }

            return layout;
        }

        public void GenerateFromConfig(WorldConfigSO config, int seed)
        {
            int resLen = config.resourcePool != null ? config.resourcePool.Length : 0;
            int enemyLen = config.enemyPool != null ? config.enemyPool.Length : 0;

            GeneratedWorldLayout layout = config.zoneCount > 1
                ? GenerateMultizoneLayout(seed, config.zoneCount, config.zoneWidth, resLen, enemyLen, config.endBossSpawnChance)
                : GenerateLayout(seed, worldHalfWidth, resLen, enemyLen);

            _worldRoot = new GameObject("GeneratedWorld");

            ExpandGroundAndBounds(layout.StartX, layout.EndX);
            ApplyBiomeParallaxVisuals(config);
            VFXManager.Instance?.SetBiomeAmbience(config.ambienceKind);

            if (platformSprite != null)
            {
                for (int i = 0; i < layout.Platforms.Count; i++)
                {
                    GeneratedSpawnPoint p = layout.Platforms[i];
                    var plat = new GameObject($"Platform_{i}");
                    plat.layer = 8; // Ground
                    plat.transform.SetParent(_worldRoot.transform, false);
                    plat.transform.position = new Vector3(p.X, p.Y, 0f);
                    var sr = plat.AddComponent<SpriteRenderer>();
                    sr.sprite = platformSprite;
                    sr.drawMode = SpriteDrawMode.Tiled;
                    sr.size = new Vector2(5f, 0.75f);
                    sr.sortingOrder = 1;
                    var box = plat.AddComponent<BoxCollider2D>();
                    box.size = new Vector2(5f, 0.75f);
                    box.usedByEffector = true;
                    var effector = plat.AddComponent<PlatformEffector2D>();
                    effector.useOneWay = true;
                    effector.surfaceArc = 160f;
                }
            }

            for (int i = 0; i < layout.Resources.Count; i++)
            {
                GeneratedSpawnPoint r = layout.Resources[i];
                GameObject prefab = config.resourcePool[r.PoolIndex];
                if (prefab != null)
                {
                    Instantiate(prefab, new Vector3(r.X, r.Y, 0f), Quaternion.identity, _worldRoot.transform);
                }
            }

            if (!CoopRuntimeBridge.IsCoopClient)
            {
                for (int i = 0; i < layout.Enemies.Count; i++)
                {
                    GeneratedSpawnPoint e = layout.Enemies[i];
                    EnemyDataSO data = config.enemyPool[e.PoolIndex];
                    if (data != null && data.prefab != null)
                    {
                        Vector3 pos = new(e.X, e.Y, 0f);
                        GameObject spawned = (CoopRuntimeBridge.IsCoopHost && CoopRuntimeBridge.OnHostSpawnNetworkEnemy != null)
                            ? CoopRuntimeBridge.OnHostSpawnNetworkEnemy(data.prefab, pos, Quaternion.identity)
                            : Instantiate(data.prefab, pos, Quaternion.identity, _worldRoot.transform);
                        if (spawned != null && spawned.TryGetComponent(out CombatEntityBase entity))
                        {
                            entity.ApplyZoneDifficultyMultiplier(e.ZoneIndex);
                        }
                    }
                }

                if (layout.HasEndBoss && config.bossPrefab != null)
                {
                    Vector3 bossPos = new(layout.EndBossX, 0.1f, 0f);
                    GameObject bossGo = (CoopRuntimeBridge.IsCoopHost && CoopRuntimeBridge.OnHostSpawnNetworkEnemy != null)
                        ? CoopRuntimeBridge.OnHostSpawnNetworkEnemy(config.bossPrefab, bossPos, Quaternion.identity)
                        : Instantiate(config.bossPrefab, bossPos, Quaternion.identity, _worldRoot.transform);

                    if (bossGo != null && bossGo.TryGetComponent(out BossAI boss))
                    {
                        float portalX = layout.EndBossX + 2.5f;
                        boss.OnBossDefeated += () => SpawnEndZoneReturnPortal(portalX);
                    }
                }
                else
                {
                    SpawnEndZoneReturnPortal(layout.EndX - 6f);
                }
            }

            if (lootChestPrefab != null)
            {
                for (int i = 0; i < layout.ChestXs.Count; i++)
                {
                    Instantiate(lootChestPrefab, new Vector3(layout.ChestXs[i], 0f, 0f), Quaternion.identity, _worldRoot.transform);
                }
            }

            if (Camera.main != null)
            {
                Camera.main.backgroundColor = config.ambientColor;
            }

            ParallaxBackground2D[] parallaxLayers = FindObjectsByType<ParallaxBackground2D>(FindObjectsInactive.Include);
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

        private void ExpandGroundAndBounds(float startX, float endX)
        {
            GameObject groundGo = GameObject.Find("Ground");
            if (groundGo != null)
            {
                float currentMaxX = 32f;
                float targetMaxX = endX + 16f;
                float groundY = groundGo.transform.position.y;
                float groundHeight = 4f;
                Sprite groundSp = groundSprite;
                if (groundGo.TryGetComponent(out SpriteRenderer baseSr))
                {
                    if (baseSr.sprite != null) groundSp = baseSr.sprite;
                    if (baseSr.size.y > 0.5f) groundHeight = baseSr.size.y;
                }

                int segIndex = 0;
                while (currentMaxX < targetMaxX)
                {
                    float segWidth = Mathf.Min(48f, targetMaxX - currentMaxX);
                    float segCenterX = currentMaxX + segWidth * 0.5f;
                    var seg = new GameObject($"GroundExt_{segIndex++}");
                    seg.layer = groundGo.layer;
                    if (_worldRoot != null) seg.transform.SetParent(_worldRoot.transform, false);
                    seg.transform.position = new Vector3(segCenterX, groundY, 0f);
                    var sr = seg.AddComponent<SpriteRenderer>();
                    sr.sprite = groundSp;
                    sr.drawMode = SpriteDrawMode.Tiled;
                    sr.size = new Vector2(segWidth, groundHeight);
                    sr.sortingOrder = baseSr != null ? baseSr.sortingOrder : 0;
                    var col = seg.AddComponent<BoxCollider2D>();
                    col.size = new Vector2(segWidth, groundHeight);
                    currentMaxX += segWidth;
                }
            }

            GameObject leftWall = GameObject.Find("Wall_Left") ?? GameObject.Find("LeftWall");
            if (leftWall != null)
            {
                leftWall.transform.position = new Vector3(startX - 1.2f, leftWall.transform.position.y, 0f);
            }

            GameObject rightWall = GameObject.Find("Wall_Right") ?? GameObject.Find("RightWall");
            if (rightWall != null)
            {
                rightWall.transform.position = new Vector3(endX + 1.2f, rightWall.transform.position.y, 0f);
            }

            if (Camera.main != null && Camera.main.TryGetComponent(out CameraFollow2D camFollow))
            {
                camFollow.SetHorizontalBounds(startX + 8.5f, endX - 8.5f);
            }
        }

        private void SpawnEndZoneReturnPortal(float xPos)
        {
            Vector3 pos = new(xPos, 0f, 0f);
            var portalGo = new GameObject("EndZoneReturnPortal");
            if (_worldRoot != null) portalGo.transform.SetParent(_worldRoot.transform, false);
            portalGo.transform.position = pos;

            var sr = portalGo.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 5;
            if (returnPortalSprite != null)
            {
                sr.sprite = returnPortalSprite;
            }
            else
            {
                GameObject existingPortal = GameObject.Find("ReturnPortal");
                if (existingPortal != null && existingPortal.TryGetComponent(out SpriteRenderer exSr))
                {
                    sr.sprite = exSr.sprite;
                }
            }
            sr.color = new Color(0.55f, 1f, 0.92f, 1f);

            var col = portalGo.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(1.8f, 2.6f);
            col.offset = new Vector2(0f, 1.2f);

            var station = portalGo.AddComponent<InteractableStation>();
            station.Configure(StationKind.Portal, "Volver al Pueblo", "02_TownHub");

            VFXManager.Instance?.SpawnLevelUp(pos);
            EventBus.Publish(new FloatingWorldNoticeEvent(pos + new Vector3(0f, 2.2f, 0f), "¡Portal al Pueblo abierto!", new Color(0.45f, 1f, 0.88f, 1f)));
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
