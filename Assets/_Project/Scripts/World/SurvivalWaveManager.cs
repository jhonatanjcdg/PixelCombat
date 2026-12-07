using PixelFrontier.Combat;
using PixelFrontier.Core;
using UnityEngine;

namespace PixelFrontier.World
{
    public sealed class SurvivalWaveManager : MonoBehaviour
    {
        [SerializeField] private DayNightCycle dayNightCycle;
        [SerializeField] private float nightSpawnInterval = 3.5f;
        [SerializeField] private float spawnEdgeOffsetX = 20f;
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
                _spawnTimer = nightSpawnInterval;
                SpawnNightPair();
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
            Vector3 pos = new(spawnEdgeOffsetX * 0.75f, 0.1f, 0f);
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

        private void SpawnNightPair()
        {
            if (CoopRuntimeBridge.IsCoopClient) return;
            if (nightEnemyPrefabs == null || nightEnemyPrefabs.Length == 0) return;
            GameObject prefab = nightEnemyPrefabs[Random.Range(0, nightEnemyPrefabs.Length)];
            if (prefab == null) return;

            Vector3 leftPos = new(-spawnEdgeOffsetX, 0.05f, 0f);
            Vector3 rightPos = new(spawnEdgeOffsetX, 0.05f, 0f);
            if (CoopRuntimeBridge.IsCoopHost && CoopRuntimeBridge.OnHostSpawnNetworkEnemy != null)
            {
                CoopRuntimeBridge.OnHostSpawnNetworkEnemy(prefab, leftPos, Quaternion.identity);
                CoopRuntimeBridge.OnHostSpawnNetworkEnemy(prefab, rightPos, Quaternion.identity);
            }
            else
            {
                Instantiate(prefab, leftPos, Quaternion.identity);
                Instantiate(prefab, rightPos, Quaternion.identity);
            }
        }

        private void SpawnDayResources()
        {
            if (dayResourcePrefabs == null || dayResourcePrefabs.Length == 0) return;

            float[] positions = { -14f, -10f, 10f, 14f };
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
