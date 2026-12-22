using System;
using System.Collections;
using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.Player;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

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

    public enum TerrainFeatureKind
    {
        Platform = 0,
        Hill = 1,
        Bridge = 2,
        CaveCeiling = 3,
        UndergroundAlcove = 4,
        RuinPillar = 5,
        SecretRoom = 6,
        RestCampfire = 7,
        BouncyPad = 8,
        HazardZone = 9,
        SlipperyIce = 10,
        RuinSeal = 11,
        Torch, Sign, Backdrop
    }

    public readonly struct GeneratedTerrainFeature
    {
        public TerrainFeatureKind Kind { get; }
        public float X { get; }
        public float Y { get; }
        public float Width { get; }
        public float Height { get; }
        public int ZoneIndex { get; }
        public float Phase { get; }
        public bool IsMandatoryPath { get; }

        public GeneratedTerrainFeature(
            TerrainFeatureKind kind, float x, float y, float width, float height, int zoneIndex, bool isMandatoryPath = false, float phase = 0)
        {
            Kind = kind;
            X = x;
            Y = y;
            Width = width;
            Height = height;
            ZoneIndex = zoneIndex;
            IsMandatoryPath = isMandatoryPath;
            Phase = phase;
        }
    }

    public readonly struct GeneratedEnemySpawn
    {
        public float X { get; }
        public float Y { get; }
        public int PoolIndex { get; }
        public int ZoneIndex { get; }
        public EnemyRarityTier Tier { get; }
        public float HpMult { get; }
        public bool Ranged { get; }
        public float AtkMult { get; }

        public GeneratedEnemySpawn(
            float x, float y, int poolIndex, int zoneIndex, EnemyRarityTier tier, float hpMult = 1f, float atkMult = 1f, bool ranged = false)
        {
            X = x;
            Y = y;
            PoolIndex = poolIndex;
            ZoneIndex = zoneIndex;
            Tier = tier;
            HpMult = hpMult;
            AtkMult = atkMult;
            Ranged = ranged;
        }
    }

    public readonly struct GeneratedRandomEvent
    {
        public WorldRandomEventType EventType { get; }
        public float X { get; }
        public float Y { get; }
        public int ZoneIndex { get; }

        public GeneratedRandomEvent(WorldRandomEventType eventType, float x, float y, int zoneIndex)
        {
            EventType = eventType;
            X = x;
            Y = y;
            ZoneIndex = zoneIndex;
        }
    }

    public struct BossZoneInfo
    {
        public bool HasBoss;
        public float EntranceX;
        public float ArenaStartX;
        public float ArenaEndX;
        public float BossSpawnX;
        public float ReturnPortalX;
    }

    public sealed class GeneratedWorldLayout
    {
        public readonly List<GeneratedSpawnPoint> Platforms = new();
        public readonly List<GeneratedSpawnPoint> Resources = new();
        public readonly List<GeneratedSpawnPoint> Enemies = new();
        public readonly List<GeneratedSpawnPoint> Chests = new();
        public readonly List<float> ChestXs = new();
        public readonly List<GeneratedTerrainFeature> TerrainFeatures = new();
        public readonly List<GeneratedEnemySpawn> DetailedEnemies = new();
        public readonly List<GeneratedRandomEvent> RandomEvents = new();
        public AdventureGraph Graph;
        public BossZoneInfo BossZone;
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
        [Serializable]
        private sealed class DungeonTheme
        {
            public GameObject backdrop;
            public GameObject hazardTile;
            public ItemDataSO cacheItem;
            public Sprite cavernSurface, cavernWall, cliff;
            public Sprite sky, ridge, grove;
            public Sprite[] decks;
            public ItemDataSO veinReward, planReward, bossReward;
            public Sprite surface;
            public Sprite deep;
            public Sprite ledge;
            public Color glow;
        }

        [SerializeField] private DungeonTheme[] themes;
        [SerializeField] private GameObject sanctuaryPrefab;
        [SerializeField] private GameObject cachePrefab;
        [SerializeField] private GameObject rangedProjectile;
        [SerializeField] private Sprite torchSprite;
        [SerializeField] private Sprite masonrySprite;
        [SerializeField] private Sprite soilSprite;
        [SerializeField] private Sprite campEmbers;
        [SerializeField] private Sprite bridgeSprite;
        private int _terrainSeed;
        [SerializeField] private Sprite cryptTorch;
        [SerializeField] private Sprite signSprite;
        [SerializeField] private Sprite spentSprite;
        [SerializeField] private Sprite spikesDown;
        [SerializeField] private Sprite spikesWarning;
        [SerializeField] private Sprite trailChest;
        private float _bossEntrance;
        private int _furthestZone = 1;
        private bool _bossPresented;
        [SerializeField] private RectTransform dungeonTrack;
        [SerializeField] private AdventureKit adventure;
        private AdventureSession _session;
        [SerializeField] private GameObject originalGround;
        [SerializeField] private Transform entrancePortal;
        [SerializeField] private Transform leftBound;
        [SerializeField] private Transform rightBound;

        private DungeonTheme _theme;
        private BiomeIdentityType _biome;
        private GameObject _bossCache;
        private float _mapStart, _mapEnd;
        private float _pendingPortal;
        private bool _ready;

        private bool _generated;
        private GameObject _worldRoot;
        private bool _endZonePortalSpawned;

        public void InitializeForTests(GameObject chestPrefab = null, Sprite platSprite = null)
        {
            if (chestPrefab != null) lootChestPrefab = chestPrefab;
            if (platSprite != null) platformSprite = platSprite;
        }

        private void OnEnable()
        {
            CoopRuntimeBridge.OnApplyNetworkEndZonePortal = HandleNetworkEndZonePortal;
        }

        private void OnDisable()
        {
            if (CoopRuntimeBridge.OnApplyNetworkEndZonePortal == HandleNetworkEndZonePortal)
                CoopRuntimeBridge.OnApplyNetworkEndZonePortal = null;
        }

        private void HandleNetworkEndZonePortal(float portalX)
        {
            if (!CoopRuntimeBridge.IsCoopClient) return;
            if (_ready) SpawnEndZoneReturnPortal(portalX);
            else _pendingPortal = portalX;
        }

        private void Awake()
        {
            if (worldCatalog != null && worldCatalog.worlds != null)
                CoopCombatRegistry.RegisterWorlds(worldCatalog.worlds);
        }

        private IEnumerator Start()
        {
            // A slow client must never commit a layout built with the tutorial or local seed.
            while (CoopRuntimeBridge.IsCoopClient &&
                   (!CoopRuntimeBridge.HasSyncedWorldState ||
                    CoopRuntimeBridge.ActiveSceneName != gameObject.scene.name ||
                    string.IsNullOrEmpty(CoopRuntimeBridge.ActiveWorldId)))
                yield return null;

            GenerateActiveWorld();
        }

        private void GenerateActiveWorld()
        {
            if (_generated) return;
            _generated = true;

            WorldConfigSO config = ResolveActiveWorldConfig();
            int seed = CoopRuntimeBridge.IsCoopSessionActive && CoopRuntimeBridge.HasSyncedWorldState
                ? CoopRuntimeBridge.ActiveWorldSeed
                : (WorldSelectionState.ActiveExpeditionSeed != 0
                    ? WorldSelectionState.ActiveExpeditionSeed
                    : (config != null ? config.defaultSeed : 12345));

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
            int seed, int zoneCount, float zoneWidth, int resourcePoolLength,
            int enemyPoolLength, float endBossSpawnChance)
        {
            var result = new DungeonRooms(new System.Random(seed), resourcePoolLength, enemyPoolLength, null).Build();
            result.HasEndBoss = result.BossZone.HasBoss = endBossSpawnChance > 0;
            return result;
        }

        public static GeneratedWorldLayout GenerateMultizoneLayout(WorldConfigSO config, int seed)
        {
            return new DungeonRooms(new System.Random(seed), config?.resourcePool?.Length ?? 0,
                config?.enemyPool?.Length ?? 0, config).Build();
        }

        public void GenerateFromConfig(WorldConfigSO config, int seed)
        {
            if (config == null) return;
            WorldSelectionState.SelectedWorld = config;
            GeneratedWorldLayout layout = GenerateMultizoneLayout(config, seed);
            _terrainSeed = seed;
            _biome = config.biomeIdentity;
            _theme = themes != null && (uint)_biome < themes.Length ? themes[(int)_biome] : null;
            _worldRoot = new GameObject("GeneratedWorld");
            _mapStart = layout.StartX;
            _mapEnd = layout.EndX;
            _bossEntrance = layout.BossZone.EntranceX;
            _session = _worldRoot.AddComponent<AdventureSession>();
            _session.Setup(layout.Graph, adventure, seed, dungeonTrack, (pos, index) =>
            {
                if (config.enemyPool == null || config.enemyPool.Length == 0) return null;
                var data = config.enemyPool[index % config.enemyPool.Length];
                var instance = SpawnEnemy(data.prefab, pos.x, pos.y);
                if (instance == null || !instance.TryGetComponent(out EnemyAI fighter)) return null;
                fighter.BindEnemyData(data);
                fighter.ApplyZoneDifficultyMultiplier(2);
                fighter.ConfigureRanged(index >= 2, rangedProjectile);
                return fighter;
            });
            _session.SetBiomeRewards(_biome, _theme?.bossReward);
            var bedrock = BuildFloor(layout);

            BiomeAtmosphereController atmosphere = FindAnyObjectByType<BiomeAtmosphereController>();
            if (atmosphere == null)
            {
                var atmGo = new GameObject("BiomeAtmosphereController");
                atmGo.transform.SetParent(_worldRoot.transform, false);
                atmosphere = atmGo.AddComponent<BiomeAtmosphereController>();
            }
            atmosphere.ApplyBiome(config.biomeIdentity);

            if (config.ambienceKind != BiomeAmbienceKind.None)
            {
                VFXManager.Instance?.SetBiomeAmbience(config.ambienceKind);
            }

            if (Application.isPlaying && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayMusic(
                    AudioManager.ResolveTrackForBiome(config.biomeIdentity, isBossEncounter: false, isNight: false));
            }

            if (Application.isPlaying && !string.IsNullOrEmpty(config.worldId))
            {
                PixelFrontier.Quests.ExtendedQuestTracker.Instance?.RecordProgress(
                    PixelFrontier.Quests.QuestObjectiveType.ExploreBiome, config.worldId, 1);
            }

            SpawnTerrainFeatures(layout, config);
            foreach (var r in layout.Resources)
            {
                GameObject prefab = config.resourcePool[r.PoolIndex];
                if (prefab != null) _session.BindLoot(Prop(prefab, r.X, r.Y), new Vector2(r.X, r.Y));
            }

            // Registration order is also the Co-op chest ID. Register the sealed boss cache
            // before requesting deltas, since opened chests arrive before the portal RPC.
            foreach (var c in layout.Chests)
            {
                _session.BindLoot(SpawnChest(c.X, c.Y, c.PoolIndex == 1), new Vector2(c.X, c.Y));
            }
            if (_theme != null && _biome != BiomeIdentityType.Grasslands)
                PlaceForgeSupplies(layout, config);
            bool hasBoss = layout.HasEndBoss && config.bossPrefab != null;
            if (hasBoss)
            {
                _bossCache = SpawnChest(layout.EndX - 6, 0, true);
                SetCacheVisible(false);
            }
            _ready = true;
            if (_pendingPortal != 0) SpawnEndZoneReturnPortal(_pendingPortal);

            if (!CoopRuntimeBridge.IsCoopClient)
            {
                foreach (GeneratedEnemySpawn e in layout.DetailedEnemies)
                {
                    EnemyDataSO data = config.enemyPool[e.PoolIndex];
                    if (data == null || data.prefab == null) continue;
                    GameObject spawned = SpawnEnemy(data.prefab, e.X, e.Y);
                    if (spawned == null || !spawned.TryGetComponent(out CombatEntityBase entity)) continue;
                    entity.BindEnemyData(data);
                    entity.ApplyZoneDifficultyMultiplier(e.ZoneIndex);
                    if (entity is EnemyAI ai)
                        ai.ConfigureRanged(e.Ranged && rangedProjectile != null, rangedProjectile);
                    if (e.Tier == EnemyRarityTier.Elite)
                    {
                        entity.ApplyEliteModifiers(e.HpMult, e.AtkMult, new Color(1f,.85f,.45f), 1.15f);
                        _session.BindGuardian(entity);
                    }
                }

                if (hasBoss)
                {
                    var bossGo = SpawnEnemy(config.bossPrefab, layout.EndBossX, .1f);
                    if (bossGo != null && bossGo.TryGetComponent(out BossAI boss))
                    {
                        var area = layout.BossZone;
                        boss.ConfigureBossZone(area.EntranceX, area.ArenaStartX, area.ArenaEndX);
                        boss.OnBossDefeated += () =>
                        {
                            _session.Victory();
                            SpawnEndZoneReturnPortal(area.ReturnPortalX);
                            if (CoopRuntimeBridge.IsCoopHost)
                                CoopRuntimeBridge.OnHostPublishEndZonePortal?.Invoke(area.ReturnPortalX);
                        };
                    }
                }
            }

            if (Camera.main != null)
            {
                Camera.main.backgroundColor = new Color32(27, 25, 38, 255);
            }

            ParallaxBackground2D[] parallaxLayers = FindObjectsByType<ParallaxBackground2D>(FindObjectsInactive.Include);
            for (int i = 0; i < parallaxLayers.Length; i++)
            {
                if (parallaxLayers[i] != null && parallaxLayers[i].TryGetComponent(out SpriteRenderer sr))
                {
                    if (parallaxLayers[i].name.Contains("Sky"))
                    {
                        parallaxLayers[i].BindSubsoil(bedrock);
                        sr.sprite = _theme?.sky ?? config.skyBackgroundSprite;
                        sr.color = Color.white;
                    }
                    else if (parallaxLayers[i].name.Contains("Mountains"))
                    {
                        sr.sprite = _theme?.ridge ?? config.farParallaxSprite;
                        sr.color = Color.white;
                    }
                    else if (parallaxLayers[i].name.Contains("Trees"))
                    {
                        sr.sprite = _theme?.grove ?? config.midParallaxSprite;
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

        private GameObject SpawnEnemy(GameObject prefab, float x, float y)
        {
            return CoopRuntimeBridge.IsCoopHost && CoopRuntimeBridge.OnHostSpawnNetworkEnemy != null
                ? CoopRuntimeBridge.OnHostSpawnNetworkEnemy(prefab, new Vector3(x, y, 0), Quaternion.identity)
                : Prop(prefab, x, y);
        }

        private void SetCacheVisible(bool visible)
        {
            if (_bossCache == null) return;
            // Hide the locked chest from the proximity HUD without unregistering its network ID.
            if (_bossCache.TryGetComponent(out LootChest loot))
            {
                if (visible) EntityRegistry.RegisterChest(loot);
                else EntityRegistry.UnregisterChest(loot);
            }
            if (_bossCache.TryGetComponent(out SpriteRenderer sr)) sr.enabled = visible;
            if (_bossCache.TryGetComponent(out Collider2D trigger)) trigger.enabled = visible;
            if (visible) _session.BindLoot(_bossCache, _bossCache.transform.position);
        }

        private GameObject Prop(GameObject prefab, float x, float y)
        {
            return Instantiate(prefab, new Vector3(x, y, 0), Quaternion.identity, _worldRoot.transform);
        }

        private SpriteRenderer Art(string label, Sprite sprite, float x, float bottom, int order)
        {
            var go = new GameObject(label);
            go.transform.SetParent(_worldRoot.transform, false);
            go.transform.position = new Vector3(x, bottom, 0);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        private SpriteRenderer BuildFloor(GeneratedWorldLayout layout)
        {
            if (originalGround != null) originalGround.SetActive(false);
            if (entrancePortal != null) entrancePortal.position = new Vector3(-4.5f, 0, 0);
            if (leftBound != null) leftBound.position = new Vector3(layout.StartX - .5f, 6, 0);
            if (rightBound != null) rightBound.position = new Vector3(layout.EndX + .5f, 6, 0);
            if (Camera.main != null && Camera.main.TryGetComponent(out CameraFollow2D cam))
                cam.SetHorizontalBounds(layout.StartX + 8.5f, layout.EndX - 8.5f);

            // Continuous opaque backing also covers columns without a cave and the camera overscan.
            const float depth = 96f;
            var mantle = Art("Bedrock", _theme?.deep ?? soilSprite,
                (layout.StartX + layout.EndX) * .5f, -depth, -20);
            mantle.drawMode = SpriteDrawMode.Tiled;
            mantle.size = new Vector2(layout.EndX - layout.StartX + 128, depth);
            foreach (AdventureRoom r in layout.Graph.Rooms)
            {
                float left = r.X - AdventureGraph.Span / 2;
                float right = left + AdventureGraph.Span;
                float cursor = left;
                bool shaft = r.Leads(0, -1);
                if (r.Level == 1 && shaft)
                {
                    Slab(left, r.X - 16, r.Y);
                    Shaft(r.X - 12, r.Y, "Ruta Alta");
                    cursor = r.X - 8;
                }
                if (r.Kind == RoomKind.Crossing && _biome != BiomeIdentityType.SnowValley)
                {
                    Cliff(r.X - 5, r.Y, false);
                    Cliff(r.X + 5, r.Y, true);
                    Slab(cursor, r.X - 5, r.Y);
                    Slab(r.X - 5, r.X + 5, r.Y - 1);
                    cursor = r.X + 5;
                }
                if (r.Level == 0 && shaft)
                {
                    Slab(cursor, r.X + 8, r.Y);
                    Shaft(r.X + 12, r.Y, "Caverna");
                    cursor = r.X + 16;
                }
                Slab(cursor, right, r.Y);
                if (!r.Leads(1, 0)) Barrier(right, r.Y);
                if (r.Column <= 1 && !r.Leads(-1, 0)) Barrier(left, r.Y);
                if (r.Kind == RoomKind.Antechamber) Sign(r.X + 4, r.Y, "Jefe ->");
                if (r.Kind == RoomKind.Vault) Sign(r.X - 6, r.Y + 1.75f, "Bóveda");
                if (r.Kind == RoomKind.Merchant)
                {
                    Art("Campfire", campEmbers, r.X - 1.5f, r.Y, 3);
                    Glow(r.X - 1.5f, r.Y + .65f, new Color(1,.62f,.29f), 3);
                }
                if (r.Level == -1)
                {
                    var rock = Art("Cave", _theme?.cavernWall ?? soilSprite, r.X, r.Y, -17);
                    rock.drawMode = SpriteDrawMode.Tiled;
                    rock.size = new Vector2(AdventureGraph.Span, AdventureGraph.Rise);
                    Glow(r.X + 6, r.Y + 1.6f, new Color(1,.66f,.36f), 3.8f);
                    Art("CaveTorch", torchSprite, r.X + 6, r.Y, -3);
                }
            }
            return mantle;
        }

        private void PlaceForgeSupplies(GeneratedWorldLayout layout, WorldConfigSO config)
        {
            // Place the upper archive and lower seam opposite the ladder, outside the room encounter.
            foreach (int level in new[] { -1, 1 })
            {
                int first = 1 + (int)((uint)_terrainSeed % 5);
                var room = layout.Graph.At(first, level);
                for (int offset = 1; room.Kind == RoomKind.Mine && offset < 5; offset++)
                    room = layout.Graph.At(1 + (first - 1 + offset) % 5, level);
                float x = room.X + level * 13.5f;
                if (level > 0)
                {
                    var cache = SpawnChest(x, room.Y, true);
                    cache.GetComponent<LootChest>().ConfigureForgeReward(_theme.planReward);
                    _session.MarkChest(cache.GetComponent<LootChest>(), room.Id);
                }
                else
                {
                    var prefab = Array.Find(config.resourcePool, p => p != null &&
                        (p.name.EndsWith("Ore", StringComparison.Ordinal) || p.name.Contains("Obsidian") || p.name.Contains("Crystal")));
                    if (prefab == null) continue;
                    var node = Prop(prefab, x, room.Y).GetComponent<ResourceNode>();
                    node.ConfigureSeam(_theme.veinReward);
                    Glow(x, room.Y + .7f, new Color(1,.74f,.4f), 3);
                }
            }
        }

        private void Cliff(float edge, float height, bool leftFacing)
        {
            if (_theme?.cliff == null) return;
            // Keep the pixel lip on the solid bank. Colliders continue to follow the cut exactly.
            float half = _theme.cliff.bounds.extents.x;
            float bottom = height - _theme.cliff.bounds.size.y;
            Art("Cliff", _theme.cliff, edge + (leftFacing ? half : -half), bottom, 1).flipX = leftFacing;
        }

        private void Slab(float from, float to, float top)
        {
            float x = (from + to) * .5f;
            var surface = Art("Surface", (top <= -AdventureGraph.Rise ? _theme?.cavernSurface : _theme?.surface) ?? groundSprite, x, top - 1, 0);
            surface.drawMode = SpriteDrawMode.Tiled;
            surface.size = new Vector2(to - from, 1);
            bool bedrock = top <= -AdventureGraph.Rise || ((to <= AdventureGraph.Start + AdventureGraph.Span || from >= AdventureGraph.End - AdventureGraph.Span) && top <= 0);
            if (bedrock)
            {
                var earth = Art("Subsoil", _theme?.deep ?? soilSprite, x, top - 9, -1);
                earth.drawMode = SpriteDrawMode.Tiled;
                earth.size = new Vector2(to - from, 8);
            }
            surface.gameObject.layer = 8;
            var box = surface.gameObject.AddComponent<BoxCollider2D>();
            box.autoTiling = false;
            box.size = new Vector2(to - from, bedrock ? 64 : 1);
            box.offset = new Vector2(0, bedrock ? -31 : .5f);
        }

        private void Barrier(float x, float y)
        {
            var wall = Art("Partition", _theme?.deep ?? soilSprite, x, y, 0);
            wall.drawMode = SpriteDrawMode.Tiled;
            wall.size = new Vector2(1, AdventureGraph.Rise);
            wall.gameObject.layer = 8;
            var box = wall.gameObject.AddComponent<BoxCollider2D>();
            box.size = wall.size;
            box.offset = Vector2.up * (AdventureGraph.Rise * .5f);
        }

        // At 60 Hz, v=11.8 and g=29.43 give 2.27 m rise (second jump +1.91 m).
        // Alternating steps overlap horizontally. A clear two-metre lane on the right allows descent.
        private void Shaft(float x, float top, string label)
        {
            for (int i = 1; i <= 8; i++)
            {
                float stepX = x + (i % 2 == 0 ? 0 : -2);
                BuildDeck(new GeneratedTerrainFeature(TerrainFeatureKind.Platform, stepX,
                    top - AdventureGraph.Rise + i * 1.5f, 4, .5f, 0, true));
            }
            Sign(x - 1, top - AdventureGraph.Rise, label == "Caverna" ? "Subir" : label);
            Sign(x + 2, top, label == "Caverna" ? label : "Bajar");
        }

        private void Sign(float x, float y, string text)
        {
            Art("Direction", adventure.direction ?? signSprite, x, y, 1);
            var label = new GameObject("Route").AddComponent<TextMeshPro>();
            label.transform.SetParent(_worldRoot.transform, false);
            label.transform.position = new Vector3(x, y + .77f, 0);
            label.rectTransform.sizeDelta = new Vector2(1.72f, .51f);
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.fontSizeMin = 2;
            label.fontSizeMax = 3.5f;
            label.color = new Color(1,.93f,.7f);
            label.sortingOrder = 2;
            label.text = text;
        }

        private void BuildDeck(GeneratedTerrainFeature f)
        {
            bool bridge = f.Kind == TerrainFeatureKind.Bridge;
            var ledge = _theme?.ledge ?? platformSprite;
            if (_theme?.decks != null && _theme.decks.Length > 0)
            {
                uint hash = unchecked((uint)(_terrainSeed ^ Mathf.RoundToInt(f.X * 16) * 73856093 ^ Mathf.RoundToInt(f.Y * 16) * 19349663));
                ledge = _theme.decks[(hash ^ (hash >> 16)) % _theme.decks.Length];
            }
            var deck = Art(f.Kind.ToString(), bridge ? bridgeSprite : ledge,
                f.X, f.Y - .5f, 1);
            if (!bridge && !f.IsMandatoryPath && _biome == BiomeIdentityType.MushroomValley && _theme?.backdrop != null)
            {
                // The cap is 64 pixels wide. Its stem and gills are background, never a solid wall.
                Prop(_theme.backdrop, f.X, f.Y - 2);
                deck.enabled = false;
            }
            deck.gameObject.layer = 8;
            var box = deck.gameObject.AddComponent<BoxCollider2D>();
            box.size = new Vector2(f.Width, .25f);
            box.offset = new Vector2(0, .375f);
            box.usedByEffector = true;
            var effector = deck.gameObject.AddComponent<PlatformEffector2D>();
            effector.useOneWay = true;
            effector.useOneWayGrouping = true;
            effector.surfaceArc = 160f;
        }

        private Light2D Glow(float x, float y, Color color, float radius)
        {
            var go = new GameObject("Glow");
            go.transform.SetParent(_worldRoot.transform, false);
            go.transform.position = new Vector3(x, y, 0);
            var light = go.AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Point;
            light.color = color;
            light.pointLightInnerRadius = radius * .18f;
            light.pointLightOuterRadius = radius;
            light.intensity = 1.1f;
            return light;
        }

        private void BuildCrossing(GeneratedTerrainFeature f, float phase)
        {
            var strip = new GameObject(_biome + "_Hazard");
            strip.transform.SetParent(_worldRoot.transform, false);
            strip.transform.position = new Vector3(f.X, f.Y, 0);
            var tiles = new GameObject("Tiles").transform;
            tiles.SetParent(strip.transform, false);
            if (_theme?.hazardTile != null)
            {
                for (float x = 1 - f.Width * .5f; x < f.Width * .5f; x += 2)
                    Instantiate(_theme.hazardTile, tiles).transform.localPosition = new Vector3(x,
                        _biome == BiomeIdentityType.SnowValley ? -.375f : 0, 0);
            }
            var trigger = strip.AddComponent<BoxCollider2D>();
            trigger.size = new Vector2(f.Width, f.Height);
            trigger.offset = Vector2.up * (f.Height * .5f - .05f);
            strip.AddComponent<EnvironmentalHazard>().Configure(_biome, tiles, phase, spikesDown, spikesWarning);
            if (_biome == BiomeIdentityType.MushroomValley)
                Glow(f.X, f.Y + .4f, _theme?.glow ?? Color.white, 5);
        }

        private void SpawnTerrainFeatures(GeneratedWorldLayout layout, WorldConfigSO config)
        {
            Color glow = _theme?.glow ?? Color.white;
            foreach (var f in layout.TerrainFeatures)
            {
                float x = f.X, y = f.Y;
                switch (f.Kind)
                {
                    case TerrainFeatureKind.Platform:
                    case TerrainFeatureKind.Bridge:
                    case TerrainFeatureKind.SecretRoom:
                        BuildDeck(f);
                        break;
                    case TerrainFeatureKind.Backdrop:
                        // Every visible mushroom cap must also be a usable deck.
                        if (_biome != BiomeIdentityType.MushroomValley && _theme?.backdrop != null)
                            Prop(_theme.backdrop, x, y);
                        break;
                    case TerrainFeatureKind.HazardZone:
                    case TerrainFeatureKind.SlipperyIce:
                        BuildCrossing(f, f.Phase);
                        break;
                    case TerrainFeatureKind.RuinPillar:
                        Art("BossColumn", masonrySprite, x, y, -5);
                        break;
                    case TerrainFeatureKind.Torch:
                        Art("Torch", _biome == BiomeIdentityType.Darklands ? cryptTorch : torchSprite, x, y, 0);
                        Glow(x, y + 1.35f, glow, 3.75f);
                        break;
                    case TerrainFeatureKind.Sign:
                        Sign(x, y, config.displayName);
                        break;
                    case TerrainFeatureKind.RestCampfire:
                        if (sanctuaryPrefab == null) break;
                        var shrine = Prop(sanctuaryPrefab, x, y).AddComponent<ExpeditionSanctuary>();
                        shrine.Configure(spentSprite);
                        break;
                }
            }
        }

        private GameObject SpawnChest(float x, float y, bool premium)
        {
            var prefab = premium && cachePrefab != null ? cachePrefab : lootChestPrefab;
            if (prefab == null) return null;
            GameObject chest = Prop(prefab, x, y);
            chest.transform.localScale = Vector3.one;
            var sr = chest.GetComponent<SpriteRenderer>();
            if (sr != null)
            {
                if (!premium && trailChest != null) sr.sprite = trailChest;
                sr.sortingOrder = 4;
            }
            if (premium && _theme?.cacheItem != null && chest.TryGetComponent(out LootChest loot))
                loot.Configure(new[] { _theme.cacheItem });
            return chest;
        }

        private void LateUpdate()
        {
            if (!_ready) return;
            var player = EntityRegistry.GetPlayerTransform();
            if (player == null) return;
            float x = player.position.x;

            // Progress is independent of minimap visibility. Backtracking never repeats announcements.
            int zone = x >= _bossEntrance ? 4 : x >= (_mapStart + _mapEnd) * .5f ? 3 :
                x >= Mathf.Lerp(_mapStart, _mapEnd, .25f) ? 2 : 1;
            if (zone > _furthestZone)
            {
                _furthestZone = zone;
                string title = zone == 2 ? "Zona 2 · Paso de los guardianes" :
                    zone == 3 ? "Zona 3 · El último bastión" : "Zona 4 · Cámara del jefe";
                EventBus.Publish(new CoopToastMessageEvent(title));
            }

            if (_furthestZone < 4 || _endZonePortalSpawned || _bossPresented) return;
            // A client may cross the threshold before its network puppet is registered.
            var bosses = EntityRegistry.Bosses;
            for (int i = 0; i < bosses.Count; i++)
            {
                var boss = bosses[i];
                if (boss == null || !boss.IsAlive || boss.gameObject.scene != gameObject.scene) continue;
                _bossPresented = true;
                boss.BeginEncounter(); // publishes the localized name and current HP from the biome prefab
                AudioManager.Instance?.PlayMusic(MusicTrack.ArenaBoss);
                break;
            }
        }

        private void SpawnEndZoneReturnPortal(float xPos)
        {
            if (_endZonePortalSpawned) return;
            _endZonePortalSpawned = true;
            SetCacheVisible(true);

            Vector3 pos = new(xPos, 0f, 0f);
            var portalGo = new GameObject("EndZoneReturnPortal");
            if (_worldRoot != null) portalGo.transform.SetParent(_worldRoot.transform, false);
            portalGo.transform.position = pos;

            var sr = portalGo.AddComponent<SpriteRenderer>();
            sr.sortingOrder = 5;
            sr.sprite = returnPortalSprite;
            Glow(xPos, 1.4f, new Color(.2f, .95f, 1), 3.5f);

            var col = portalGo.AddComponent<BoxCollider2D>();
            col.isTrigger = true;
            col.size = new Vector2(1.8f, 2.6f);
            col.offset = new Vector2(0f, 1.2f);

            var station = portalGo.AddComponent<InteractableStation>();
            station.Configure(StationKind.Portal, "Volver al Pueblo", "02_TownHub");

            VFXManager.Instance?.SpawnLevelUp(pos);
            if (_bossCache != null)
                VFXManager.Instance?.SpawnChestOpen(_bossCache.transform.position + Vector3.up * .5f, Color.yellow);
            AudioManager.Instance?.PlaySFX(SfxId.ComboSuccess);
            AudioManager.Instance?.PlayMusic(AudioManager.ResolveTrackForBiome(_biome, false, false));
            EventBus.Publish(new BossHealthChangedEvent(false, string.Empty, 0, 1));
            EventBus.Publish(new FloatingWorldNoticeEvent(pos + new Vector3(0f, 2.2f, 0f), "¡Portal al Pueblo abierto!", new Color(0.45f, 1f, 0.88f, 1f)));
        }

    }

    // Scene lifetime gives each participating player one use during this expedition.
    public sealed class ExpeditionSanctuary : MonoBehaviour, IInteractable
    {
        private bool _used;
        private Sprite _spent;
        public void Configure(Sprite spent) => _spent = spent;
        public Transform Transform => transform;
        public string InteractPrompt => _used ? "Santuario ya usado" : "[E] Santuario (+40% HP/MP)";

        public void Interact(GameObject interactor)
        {
            if (_used || interactor == null || !interactor.TryGetComponent(out PlayerStats stats) ||
                !stats.IsAlive || stats.IsDowned || stats != EntityRegistry.GetPlayerStats()) return;
            if (stats.CurrentHP >= stats.MaxHP && stats.CurrentMP >= stats.MaxMP) return;

            _used = true;
            stats.Heal(Mathf.RoundToInt(stats.MaxHP * .4f));
            stats.RestoreMana(Mathf.RoundToInt(stats.MaxMP * .4f));
            if (TryGetComponent(out SpriteRenderer sr) && _spent != null) sr.sprite = _spent;
            var light = GetComponentInChildren<Light2D>();
            if (light != null) light.enabled = false;
            AudioManager.Instance?.PlaySFX(SfxId.LevelUp, .85f);
            VFXManager.Instance?.SpawnBurst(stats.transform.position + Vector3.up * .6f,
                new Color(.22f, 1f, .46f), new Color(.16f, .7f, 1f), 18, 3f, 3f, .72f);
        }
    }
}
