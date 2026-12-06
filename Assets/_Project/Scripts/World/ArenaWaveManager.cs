using PixelFrontier.Combat;
using PixelFrontier.Core;
using UnityEngine;

namespace PixelFrontier.World
{
    public sealed class ArenaWaveManager : MonoBehaviour
    {
        [SerializeField] private float arenaDurationSeconds = 180f;
        [SerializeField] private float waveSpawnInterval = 4.5f;
        [SerializeField] private float spawnOffsetX = 9.5f;
        [SerializeField] private GameObject[] waveEnemyPrefabs;
        [SerializeField] private GameObject bossPrefab;
        [SerializeField] private GameObject returnPortal;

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

        private void Start()
        {
            WorldConfigSO cfg = WorldSelectionState.SelectedWorld;
            if (cfg != null && cfg.mode == GameModeType.Arena && cfg.bossPrefab != null)
            {
                bossPrefab = cfg.bossPrefab;
            }

            _remainingTime = arenaDurationSeconds;
            _spawnTimer = 1.5f;
            if (returnPortal != null) returnPortal.SetActive(false);

            PublishTimer();
        }

        private void Update()
        {
            if (_victory) return;

            float dt = Time.deltaTime;
            if (!_bossSpawned)
            {
                TickTimer(dt);

                _spawnTimer -= dt;
                if (_spawnTimer <= 0f && !_bossSpawned)
                {
                    _spawnTimer = waveSpawnInterval;
                    SpawnWaveEnemy();
                }
            }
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

        private void SpawnWaveEnemy()
        {
            if (waveEnemyPrefabs == null || waveEnemyPrefabs.Length == 0) return;
            GameObject prefab = waveEnemyPrefabs[Random.Range(0, waveEnemyPrefabs.Length)];
            if (prefab == null) return;

            float side = Random.value < 0.5f ? -1f : 1f;
            Instantiate(prefab, new Vector3(side * spawnOffsetX, 0.05f, 0f), Quaternion.identity);
        }

        private void SpawnBoss()
        {
            _bossSpawned = true;
            PublishTimer();

            if (bossPrefab != null)
            {
                GameObject bossGo = Instantiate(bossPrefab, new Vector3(spawnOffsetX * 0.7f, 0.1f, 0f), Quaternion.identity);
                if (bossGo.TryGetComponent(out BossAI boss))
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
            EventBus.Publish(new ArenaTimerChangedEvent(_remainingTime, _bossSpawned, _victory));
        }
    }
}
