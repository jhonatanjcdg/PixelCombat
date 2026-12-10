using PixelFrontier.Combat;
using PixelFrontier.Core;
using UnityEngine;

namespace PixelFrontier.World
{
    public sealed class SurvivalWaveManager : MonoBehaviour
    {
        [SerializeField] private DayNightCycle dayNightCycle;
        [SerializeField] private float nightSpawnInterval = 3.4f;
        [SerializeField] private int maxActiveNightEnemies = 14;
        [SerializeField] private float spawnEdgeOffsetX = 20f;
        [SerializeField] private float fieldHalfWidth = 24f;
        [SerializeField] private int tokensPerNight = 5;
        [SerializeField] private GameObject[] nightEnemyPrefabs;
        [SerializeField] private GameObject[] dayResourcePrefabs;

        [Header("Phase 4: Night Boss every 6 days")]
        [SerializeField] private int nightBossIntervalDays = 6;
        [SerializeField] private GameObject nightBossPrefab;

        private float _spawnTimer;
        private bool _bossSpawnedThisNight;

        private void OnEnable()
        {
            if (dayNightCycle != null)
            {
                dayNightCycle.OnNightSurvived += HandleNightSurvived;
                dayNightCycle.OnPhaseChanged += HandlePhaseChanged;
            }
        }

        private void OnDisable()
        {
            if (dayNightCycle != null)
            {
                dayNightCycle.OnNightSurvived -= HandleNightSurvived;
                dayNightCycle.OnPhaseChanged -= HandlePhaseChanged;
            }
        }

        private void Start()
        {
            SpawnDayResources();
        }

        private void Update()
        {
            if (CoopRuntimeBridge.IsCoopClient) return;
            if (dayNightCycle == null || !dayNightCycle.IsNight) return;

            _spawnTimer -= Time.deltaTime;
            if (_spawnTimer <= 0f)
            {
                int dayNum = Mathf.Max(1, dayNightCycle.DayNumber);
                _spawnTimer = ComputeNightSpawnInterval(dayNum);
                SpawnNightWave(dayNum);
            }
        }

        public void HandleNightSurvived(int survivedDay)
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                GameManager.Instance.CurrentSaveData.survivalTokens += tokensPerNight;
                if (survivedDay > GameManager.Instance.CurrentSaveData.highestSurvivalDay)
                {
                    GameManager.Instance.CurrentSaveData.highestSurvivalDay = survivedDay;
                }
                GameManager.Instance.SaveGame();
            }

            int tokens = GameManager.Instance?.CurrentSaveData?.survivalTokens ?? tokensPerNight;
            EventBus.Publish(new SurvivalNightCompletedEvent(survivedDay));
            EventBus.Publish(new DayNightChangedEvent(
                dayNightCycle != null ? dayNightCycle.DayNumber : survivedDay + 1,
                false,
                dayNightCycle != null ? dayNightCycle.PhaseRemainingSeconds : 120f,
                tokens));
        }

        public bool ShouldSpawnNightBoss(int dayNumber)
        {
            return dayNumber > 0 && nightBossIntervalDays > 0 && (dayNumber % nightBossIntervalDays) == 0;
        }

        public void InitializeForTests(DayNightCycle cycle, GameObject bossPrefab, int intervalDays = 6)
        {
            dayNightCycle = cycle;
            nightBossPrefab = bossPrefab;
            nightBossIntervalDays = intervalDays;
            _bossSpawnedThisNight = false;
        }

        public GameObject TrySpawnNightBossForDay(int dayNumber)
        {
            if (CoopRuntimeBridge.IsCoopClient) return null;
            if (_bossSpawnedThisNight || !ShouldSpawnNightBoss(dayNumber) || nightBossPrefab == null)
            {
                return null;
            }

            _bossSpawnedThisNight = true;
            float playerX = GameObject.FindWithTag("Player")?.transform.position.x ?? 0f;
            float offset = spawnEdgeOffsetX * 0.75f * (playerX > 0f ? -1f : 1f);
            Vector3 pos = new(Mathf.Clamp(playerX + offset, -fieldHalfWidth + 3f, fieldHalfWidth - 3f), 0.1f, 0f);
            if (CoopRuntimeBridge.IsCoopHost && CoopRuntimeBridge.OnHostSpawnNetworkEnemy != null)
            {
                return CoopRuntimeBridge.OnHostSpawnNetworkEnemy(nightBossPrefab, pos, Quaternion.identity);
            }
            return Instantiate(nightBossPrefab, pos, Quaternion.identity);
        }

        [ContextMenu("Debug: Spawn Night Boss Now")]
        public void DebugSpawnNightBossNow()
        {
            if (nightBossPrefab != null)
            {
                Instantiate(nightBossPrefab, new Vector3(8.5f, 0.1f, 0f), Quaternion.identity);
            }
        }

        private void HandlePhaseChanged(bool isNight)
        {
            if (!isNight)
            {
                _bossSpawnedThisNight = false;
                SpawnDayResources();
            }
            else
            {
                _spawnTimer = 1.0f;
                if (dayNightCycle != null)
                {
                    TrySpawnNightBossForDay(dayNightCycle.DayNumber);
                }
            }
        }

        public float ComputeNightSpawnInterval(int dayNumber)
        {
            return Mathf.Max(1.8f, nightSpawnInterval - Mathf.Max(0, dayNumber - 1) * 0.22f);
        }

        public int ComputeEnemiesPerNightWave(int dayNumber)
        {
            return Mathf.Clamp(2 + Mathf.Max(0, dayNumber - 1) / 2, 2, 6);
        }

        private void SpawnNightWave(int dayNumber)
        {
            if (CoopRuntimeBridge.IsCoopClient) return;
            if (nightEnemyPrefabs == null || nightEnemyPrefabs.Length == 0) return;

            int activeNow = FindObjectsByType<EnemyAI>().Length;
            int budget = Mathf.Max(0, maxActiveNightEnemies - activeNow);
            int spawnCount = Mathf.Min(budget, ComputeEnemiesPerNightWave(dayNumber));
            if (spawnCount <= 0) return;

            float playerX = GameObject.FindWithTag("Player")?.transform.position.x ?? 0f;
            for (int i = 0; i < spawnCount; i++)
            {
                GameObject prefab = nightEnemyPrefabs[Random.Range(0, nightEnemyPrefabs.Length)];
                if (prefab == null) continue;

                float side = (i % 2 == 0) ? -1f : 1f;
                float jitter = Random.Range(-1.2f, 1.2f);
                float spawnX = playerX + side * spawnEdgeOffsetX + jitter;
                if (Mathf.Abs(spawnX) > fieldHalfWidth - 2f)
                    spawnX = playerX - side * spawnEdgeOffsetX + jitter;
                Vector3 pos = new(Mathf.Clamp(spawnX, -fieldHalfWidth + 2f, fieldHalfWidth - 2f), 0.05f, 0f);
                if (CoopRuntimeBridge.IsCoopHost && CoopRuntimeBridge.OnHostSpawnNetworkEnemy != null)
                {
                    CoopRuntimeBridge.OnHostSpawnNetworkEnemy(prefab, pos, Quaternion.identity);
                }
                else
                {
                    Instantiate(prefab, pos, Quaternion.identity);
                }
            }
        }

        private void SpawnDayResources()
        {
            if (dayResourcePrefabs == null || dayResourcePrefabs.Length == 0) return;

            float[] positions =
            {
                -fieldHalfWidth * 0.80f, -fieldHalfWidth * 0.45f, -10f,
                10f, fieldHalfWidth * 0.45f, fieldHalfWidth * 0.80f
            };
            for (int i = 0; i < positions.Length; i++)
            {
                GameObject prefab = dayResourcePrefabs[i % dayResourcePrefabs.Length];
                if (prefab != null)
                {
                    Instantiate(prefab, new Vector3(positions[i], 0f, 0f), Quaternion.identity);
                }
            }
        }
    }
}
