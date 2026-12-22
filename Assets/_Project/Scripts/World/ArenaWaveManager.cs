using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using UnityEngine;

namespace PixelFrontier.World
{
    public sealed class ArenaWaveManager : MonoBehaviour
    {
        [SerializeField] private float arenaDurationSeconds = 180f;
        [SerializeField] private float waveSpawnInterval = 4.2f;
        [SerializeField] private int maxActiveWaveEnemies = 12;
        [SerializeField] private float spawnOffsetX = 9.5f;
        [SerializeField] private float arenaHalfWidth = 12.5f;
        [SerializeField] private GameObject[] waveEnemyPrefabs;
        [SerializeField] private GameObject bossPrefab;
        [SerializeField] private GameObject returnPortal;
        [SerializeField] private WorldCatalogSO worldCatalog;
        [SerializeField] private SpriteRenderer[] arenaWallRenderers;

        private float _remainingTime;
        private float _spawnTimer;
        private bool _bossSpawned;
        private bool _victory;
        private int _lastPublishedSecond = -1;
        private bool _lastPublishedBoss;
        private bool _lastPublishedVictory;

        public float RemainingTime => _remainingTime;
        public bool BossSpawned => _bossSpawned;
        public bool Victory => _victory;

        private void OnEnable()
        {
            EventBus.Subscribe<CoopArenaStateSyncedEvent>(HandleCoopArenaSynced);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<CoopArenaStateSyncedEvent>(HandleCoopArenaSynced);
        }

        private void Start()
        {
            if (worldCatalog != null && worldCatalog.worlds != null)
            {
                CoopCombatRegistry.RegisterWorlds(worldCatalog.worlds);
            }

            WorldConfigSO cfg = WorldSelectionState.SelectedWorld;
            if ((cfg == null || cfg.mode != GameModeType.Arena) &&
                CoopRuntimeBridge.IsCoopSessionActive &&
                !string.IsNullOrEmpty(CoopRuntimeBridge.ActiveWorldId))
            {
                cfg = worldCatalog != null
                    ? worldCatalog.FindById(CoopRuntimeBridge.ActiveWorldId)
                    : CoopCombatRegistry.ResolveWorldById(CoopRuntimeBridge.ActiveWorldId);
            }

            if (cfg != null && cfg.mode == GameModeType.Arena)
            {
                ApplyArenaBiomeConfig(cfg);
            }

            if (Camera.main != null && Camera.main.TryGetComponent(out CameraFollow2D camFollow))
            {
                camFollow.SetHorizontalBounds(-arenaHalfWidth + 6f, arenaHalfWidth - 6f);
            }

            _remainingTime = arenaDurationSeconds;
            _spawnTimer = 1.5f;
            if (returnPortal != null) returnPortal.SetActive(false);

            PublishTimer();
        }

        private void ApplyArenaBiomeConfig(WorldConfigSO cfg)
        {
            if (cfg.bossPrefab != null)
            {
                bossPrefab = cfg.bossPrefab;
            }

            if (cfg.enemyPool != null && cfg.enemyPool.Length > 0)
            {
                var list = new List<GameObject>(cfg.enemyPool.Length);
                for (int i = 0; i < cfg.enemyPool.Length; i++)
                {
                    if (cfg.enemyPool[i] != null && cfg.enemyPool[i].prefab != null)
                    {
                        list.Add(cfg.enemyPool[i].prefab);
                    }
                }
                if (list.Count > 0)
                {
                    waveEnemyPrefabs = list.ToArray();
                }
            }

            if (Camera.main != null)
            {
                Camera.main.backgroundColor = cfg.ambientColor;
            }

            if (arenaWallRenderers != null)
            {
                for (int i = 0; i < arenaWallRenderers.Length; i++)
                {
                    if (arenaWallRenderers[i] != null)
                    {
                        arenaWallRenderers[i].color = cfg.arenaWallTint;
                    }
                }
            }

            ParallaxBackground2D[] parallaxLayers = FindObjectsByType<ParallaxBackground2D>(FindObjectsInactive.Include);
            for (int i = 0; i < parallaxLayers.Length; i++)
            {
                if (parallaxLayers[i] != null && parallaxLayers[i].TryGetComponent(out SpriteRenderer sr))
                {
                    if (parallaxLayers[i].name.Contains("Sky") && cfg.skyBackgroundSprite != null)
                    {
                        sr.sprite = cfg.skyBackgroundSprite;
                        sr.color = Color.white;
                    }
                    else if (parallaxLayers[i].name.Contains("Mountains") && cfg.farParallaxSprite != null)
                    {
                        sr.sprite = cfg.farParallaxSprite;
                        sr.color = Color.white;
                    }
                    else if (parallaxLayers[i].name.Contains("Trees") && cfg.midParallaxSprite != null)
                    {
                        sr.sprite = cfg.midParallaxSprite;
                        sr.color = Color.white;
                    }
                }
            }

            BiomeAtmosphereController atmosphere = FindAnyObjectByType<BiomeAtmosphereController>();
            if (atmosphere == null)
            {
                atmosphere = GetComponent<BiomeAtmosphereController>() ?? gameObject.AddComponent<BiomeAtmosphereController>();
            }
            atmosphere.ApplyBiome(cfg.biomeIdentity);

            if (cfg.ambienceKind != BiomeAmbienceKind.None)
            {
                VFXManager.Instance?.SetBiomeAmbience(cfg.ambienceKind);
            }

            if (Application.isPlaying && AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayMusic(
                    AudioManager.ResolveTrackForBiome(cfg.biomeIdentity, isBossEncounter: true, isNight: false));
            }
        }

        private void Update()
        {
            if (_victory) return;

            if (CoopRuntimeBridge.IsCoopClient) return;

            float dt = Time.deltaTime;
            if (!_bossSpawned)
            {
                TickTimer(dt);

                _spawnTimer -= dt;
                if (_spawnTimer <= 0f && !_bossSpawned)
                {
                    _spawnTimer = ComputeCurrentSpawnInterval();
                    SpawnWaveBatch();
                }
            }
        }

        private void HandleCoopArenaSynced(CoopArenaStateSyncedEvent evt)
        {
            if (!CoopRuntimeBridge.IsCoopClient) return;
            _remainingTime = evt.RemainingSeconds;
            _bossSpawned = evt.BossSpawned;
            _victory = evt.Victory;
            if (returnPortal != null) returnPortal.SetActive(_victory);
            PublishTimer();
        }

        public void InitializeForTests(float duration, GameObject testBossPrefab, GameObject portal)
        {
            arenaDurationSeconds = duration;
            _remainingTime = duration;
            bossPrefab = testBossPrefab;
            returnPortal = portal;
            _bossSpawned = false;
            _victory = false;
            if (returnPortal != null) returnPortal.SetActive(false);
        }

        public void TickTimer(float deltaTime)
        {
            if (_bossSpawned || _victory || deltaTime <= 0f) return;

            _remainingTime = Mathf.Max(0f, _remainingTime - deltaTime);
            PublishTimer();

            if (_remainingTime <= 0f)
            {
                SpawnBoss();
            }
        }

        [ContextMenu("Debug: Skip Timer to 3s")]
        public void DebugSkipTimerToThreeSeconds()
        {
            if (!_bossSpawned)
            {
                _remainingTime = 3f;
                PublishTimer();
            }
        }

        public float ComputeCurrentSpawnInterval()
        {
            float elapsed = Mathf.Max(0f, arenaDurationSeconds - _remainingTime);
            int minuteTier = Mathf.FloorToInt(elapsed / 60f);
            return Mathf.Max(2.5f, waveSpawnInterval - minuteTier * 0.65f);
        }

        public int ComputeCurrentWaveSpawnCount()
        {
            float elapsed = Mathf.Max(0f, arenaDurationSeconds - _remainingTime);
            if (elapsed >= 120f) return 3;
            if (elapsed >= 60f) return 2;
            return 1;
        }

        private void SpawnWaveBatch()
        {
            if (CoopRuntimeBridge.IsCoopClient) return;
            if (waveEnemyPrefabs == null || waveEnemyPrefabs.Length == 0) return;

            int activeNow = EntityRegistry.CountAliveEnemies();
            int budget = Mathf.Max(0, maxActiveWaveEnemies - activeNow);
            int spawnCount = Mathf.Min(budget, ComputeCurrentWaveSpawnCount());
            if (spawnCount <= 0) return;

            float clampedOffset = Mathf.Min(spawnOffsetX, arenaHalfWidth - 2.2f);
            Transform player = EntityRegistry.GetPlayerTransform();
            float playerX = player != null ? player.position.x : 0f;
            for (int i = 0; i < spawnCount; i++)
            {
                GameObject prefab = waveEnemyPrefabs[Random.Range(0, waveEnemyPrefabs.Length)];
                if (prefab == null) continue;

                float side = (i % 2 == 0) ? (Random.value < 0.5f ? -1f : 1f) : -1f;
                float jitter = Random.Range(-0.8f, 0.8f);
                float spawnX = Mathf.Clamp(playerX + side * clampedOffset + jitter, -arenaHalfWidth + 1.8f, arenaHalfWidth - 1.8f);
                Vector3 pos = new(spawnX, 0.05f, 0f);
                GameObject spawned = (CoopRuntimeBridge.IsCoopHost && CoopRuntimeBridge.OnHostSpawnNetworkEnemy != null)
                    ? CoopRuntimeBridge.OnHostSpawnNetworkEnemy(prefab, pos, Quaternion.identity)
                    : Instantiate(prefab, pos, Quaternion.identity);

                if (spawned != null && spawned.TryGetComponent(out EnemyAI enemy))
                {
                    enemy.SetGlobalArenaChase(true);
                }
            }
        }

        private void SpawnBoss()
        {
            if (CoopRuntimeBridge.IsCoopClient) return;
            _bossSpawned = true;
            PublishTimer();

            if (bossPrefab != null)
            {
                Transform player = EntityRegistry.GetPlayerTransform();
                float playerX = player != null ? player.position.x : 0f;
                float offset = Mathf.Min(spawnOffsetX * 0.7f, arenaHalfWidth - 3f);
                float clampedX = playerX > 0f ? playerX - offset : playerX + offset;
                clampedX = Mathf.Clamp(clampedX, -arenaHalfWidth + 3f, arenaHalfWidth - 3f);
                Vector3 pos = new(clampedX, 0.1f, 0f);
                GameObject bossGo = (CoopRuntimeBridge.IsCoopHost && CoopRuntimeBridge.OnHostSpawnNetworkEnemy != null)
                    ? CoopRuntimeBridge.OnHostSpawnNetworkEnemy(bossPrefab, pos, Quaternion.identity)
                    : Instantiate(bossPrefab, pos, Quaternion.identity);
                if (bossGo != null && bossGo.TryGetComponent(out BossAI boss))
                {
                    boss.OnBossDefeated += HandleBossDefeated;
                }
            }
        }

        public void HandleBossDefeated()
        {
            _victory = true;
            if (returnPortal != null) returnPortal.SetActive(true);
            PublishTimer();
        }

        private void PublishTimer()
        {
            int sec = Mathf.CeilToInt(_remainingTime);
            if (sec == _lastPublishedSecond && _bossSpawned == _lastPublishedBoss && _victory == _lastPublishedVictory)
            {
                return;
            }
            _lastPublishedSecond = sec;
            _lastPublishedBoss = _bossSpawned;
            _lastPublishedVictory = _victory;
            WorldConfigSO activeWorld = WorldSelectionState.SelectedWorld;
            EventBus.Publish(new ArenaTimerChangedEvent(
                _remainingTime,
                _bossSpawned,
                _victory,
                activeWorld != null ? activeWorld.worldId : null,
                activeWorld != null ? activeWorld.mode : GameModeType.Arena));

            if (CoopRuntimeBridge.IsCoopHost)
            {
                CoopRuntimeBridge.OnHostPublishArenaState?.Invoke(_remainingTime, _bossSpawned, _victory);
            }
        }
    }
}
