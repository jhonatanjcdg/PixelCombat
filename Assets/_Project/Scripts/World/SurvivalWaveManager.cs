using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using UnityEngine;

namespace PixelFrontier.World
{
    public enum SurvivalNightEventType
    {
        None = 0,
        BloodMoon = 1,
        DenseFog = 2,
        Thunderstorm = 3,
        SlimeInvasion = 4,
        EliteHorde = 5,
        SpecialResourcesNight = 6
    }

    public enum NightEnemyRole
    {
        Standard = 0,
        StructureBreaker = 1,
        Flying = 2,
        Ranged = 3,
        Elite = 4
    }

    public readonly struct NightWaveProfile
    {
        public int NightNumber { get; }
        public SurvivalNightEventType ActiveEvent { get; }
        public int EnemiesPerWave { get; }
        public float HpMultiplier { get; }
        public float AtkMultiplier { get; }
        public float RewardMultiplier { get; }
        public NightEnemyRole[] AllowedRoles { get; }

        public NightWaveProfile(
            int nightNumber,
            SurvivalNightEventType activeEvent,
            int enemiesPerWave,
            float hpMultiplier,
            float atkMultiplier,
            float rewardMultiplier,
            NightEnemyRole[] allowedRoles)
        {
            NightNumber = nightNumber;
            ActiveEvent = activeEvent;
            EnemiesPerWave = enemiesPerWave;
            HpMultiplier = hpMultiplier;
            AtkMultiplier = atkMultiplier;
            RewardMultiplier = rewardMultiplier;
            AllowedRoles = allowedRoles;
        }
    }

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
        private float _lightningTimer;
        private bool _bossSpawnedThisNight;
        private int _runSeed = 12345;
        private SurvivalNightEventType _activeNightEvent = SurvivalNightEventType.None;
        private readonly GameObject[] _dayResourceSlots = new GameObject[6];
        private readonly List<ResourceNode> _existingNodesScratch = new();

        public SurvivalNightEventType ActiveNightEvent => _activeNightEvent;
        public int RunSeed => _runSeed;

        public void SetRunSeed(int seed) => _runSeed = seed == 0 ? 12345 : seed;
        public void SetActiveNightEvent(SurvivalNightEventType evt) => _activeNightEvent = evt;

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

            if (_activeNightEvent == SurvivalNightEventType.Thunderstorm)
            {
                _lightningTimer -= Time.deltaTime;
                if (_lightningTimer <= 0f)
                {
                    _lightningTimer = 7.5f;
                    TriggerThunderstormStrike();
                }
            }

            _spawnTimer -= Time.deltaTime;
            if (_spawnTimer <= 0f)
            {
                int dayNum = Mathf.Max(1, dayNightCycle.DayNumber);
                _spawnTimer = ComputeNightSpawnInterval(dayNum);
                SpawnNightWave(dayNum);
            }
        }

        public static SurvivalNightEventType RollNightEvent(int nightNumber, int seed)
        {
            if (nightNumber <= 1) return SurvivalNightEventType.None;
            int hash = Mathf.Abs((nightNumber * 7919) ^ (seed * 3571));
            int slot = (hash % 6) + 1;
            return (SurvivalNightEventType)slot;
        }

        public static (string title, string description) GetNightEventInfo(SurvivalNightEventType evt)
        {
            return evt switch
            {
                SurvivalNightEventType.BloodMoon => ("Luna Roja", "Enemigos más agresivos y veloces (+35% ATK, x1.5 recompensas)."),
                SurvivalNightEventType.DenseFog => ("Niebla Densa", "Visibilidad reducida; enemigos sigilosos atacan desde ambos lados."),
                SurvivalNightEventType.Thunderstorm => ("Tormenta Eléctrica", "Relámpagos periódicos golpean el campo de batalla."),
                SurvivalNightEventType.SlimeInvasion => ("Invasión de Slimes", "Oleadas masivas de slimes desde ambos flancos."),
                SurvivalNightEventType.EliteHorde => ("Horda Élite", "Enemigos élite y destructores de defensas con mayor vida."),
                SurvivalNightEventType.SpecialResourcesNight => ("Noche de Recursos Especiales", "Menos enemigos y aparición de recursos valiosos."),
                _ => ("Noche Tranquila", "Oleadas estándar de supervivencia.")
            };
        }

        public NightWaveProfile ComputeNightWaveProfile(int nightNumber, SurvivalNightEventType activeEvent)
        {
            int n = Mathf.Max(1, nightNumber);
            int baseCount = ComputeEnemiesPerNightWave(n);
            float hpMult = 1f + (n - 1) * 0.10f;
            float atkMult = 1f + (n - 1) * 0.08f;
            float rewardMult = 1f;

            var roles = new List<NightEnemyRole> { NightEnemyRole.Standard };
            if (n >= 2) roles.Add(NightEnemyRole.StructureBreaker);
            if (n >= 3) roles.Add(NightEnemyRole.Ranged);
            if (n >= 4) roles.Add(NightEnemyRole.Flying);
            if (n >= 5) roles.Add(NightEnemyRole.Elite);

            switch (activeEvent)
            {
                case SurvivalNightEventType.BloodMoon:
                    atkMult *= 1.35f;
                    rewardMult = 1.5f;
                    baseCount = Mathf.Min(8, baseCount + 1);
                    break;
                case SurvivalNightEventType.SlimeInvasion:
                    baseCount = Mathf.Min(10, baseCount + 3);
                    hpMult *= 0.85f;
                    break;
                case SurvivalNightEventType.EliteHorde:
                    hpMult *= 1.40f;
                    rewardMult = 1.6f;
                    if (!roles.Contains(NightEnemyRole.Elite)) roles.Add(NightEnemyRole.Elite);
                    if (!roles.Contains(NightEnemyRole.StructureBreaker)) roles.Add(NightEnemyRole.StructureBreaker);
                    break;
                case SurvivalNightEventType.SpecialResourcesNight:
                    baseCount = Mathf.Max(2, baseCount - 1);
                    rewardMult = 1.75f;
                    break;
            }

            return new NightWaveProfile(n, activeEvent, baseCount, hpMult, atkMult, rewardMult, roles.ToArray());
        }

        public void HandleNightSurvived(int survivedDay)
        {
            if (CoopRuntimeBridge.IsCoopClient) return;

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

        public void InitializeForTests(DayNightCycle cycle, GameObject bossPrefab, int intervalDays = 6, GameObject[] resourcePrefabs = null)
        {
            dayNightCycle = cycle;
            nightBossPrefab = bossPrefab;
            nightBossIntervalDays = intervalDays;
            if (resourcePrefabs != null) dayResourcePrefabs = resourcePrefabs;
            _bossSpawnedThisNight = false;
            System.Array.Clear(_dayResourceSlots, 0, _dayResourceSlots.Length);
        }

        public GameObject TrySpawnNightBossForDay(int dayNumber)
        {
            if (CoopRuntimeBridge.IsCoopClient) return null;
            if (_bossSpawnedThisNight || !ShouldSpawnNightBoss(dayNumber) || nightBossPrefab == null)
            {
                return null;
            }

            _bossSpawnedThisNight = true;
            Transform player = EntityRegistry.GetPlayerTransform();
            float playerX = player != null ? player.position.x : 0f;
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
                _activeNightEvent = SurvivalNightEventType.None;
                dayNightCycle?.SetEventLightingTint(null, null);
                SpawnDayResources();
            }
            else
            {
                _spawnTimer = 1.0f;
                _lightningTimer = 6.0f;
                if (dayNightCycle != null)
                {
                    _activeNightEvent = RollNightEvent(dayNightCycle.DayNumber, _runSeed);
                    ApplyEventAtmosphere(_activeNightEvent);
                    var (title, desc) = GetNightEventInfo(_activeNightEvent);
                    EventBus.Publish(new SurvivalNightEventStartedEvent(dayNightCycle.DayNumber, (int)_activeNightEvent, title, desc));
                    if (CoopRuntimeBridge.IsCoopHost)
                    {
                        CoopRuntimeBridge.OnHostPublishSurvivalEvent?.Invoke(dayNightCycle.DayNumber, (int)_activeNightEvent);
                    }
                    if (_activeNightEvent == SurvivalNightEventType.SpecialResourcesNight)
                    {
                        SpawnDayResources();
                    }
                    TrySpawnNightBossForDay(dayNightCycle.DayNumber);
                }
            }
        }

        private void ApplyEventAtmosphere(SurvivalNightEventType evt)
        {
            if (dayNightCycle == null) return;
            switch (evt)
            {
                case SurvivalNightEventType.BloodMoon:
                    dayNightCycle.SetEventLightingTint(new Color(0.55f, 0.16f, 0.18f, 1f), 0.58f);
                    break;
                case SurvivalNightEventType.DenseFog:
                    dayNightCycle.SetEventLightingTint(new Color(0.36f, 0.42f, 0.48f, 1f), 0.44f);
                    break;
                case SurvivalNightEventType.Thunderstorm:
                    dayNightCycle.SetEventLightingTint(new Color(0.20f, 0.24f, 0.38f, 1f), 0.46f);
                    break;
                default:
                    dayNightCycle.SetEventLightingTint(null, null);
                    break;
            }
        }

        private void TriggerThunderstormStrike()
        {
            var enemies = EntityRegistry.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                if (enemies[i] != null && enemies[i].IsAlive)
                {
                    var info = new DamageInfo(18, 1f, 0f, 0f, gameObject);
                    enemies[i].TakeDamage(in info);
                    break;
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

            int activeNow = EntityRegistry.CountAliveEnemies();
            int budget = Mathf.Max(0, maxActiveNightEnemies - activeNow);
            int spawnCount = Mathf.Min(budget, ComputeEnemiesPerNightWave(dayNumber));
            if (spawnCount <= 0) return;

            Transform player = EntityRegistry.GetPlayerTransform();
            float playerX = player != null ? player.position.x : 0f;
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

        public int SpawnDayResources()
        {
            if (dayResourcePrefabs == null || dayResourcePrefabs.Length == 0) return 0;

            float[] positions =
            {
                -fieldHalfWidth * 0.80f, -fieldHalfWidth * 0.45f, -10f,
                10f, fieldHalfWidth * 0.45f, fieldHalfWidth * 0.80f
            };

            _existingNodesScratch.Clear();
            var activeNodes = EntityRegistry.ResourceNodes;
            for (int n = 0; n < activeNodes.Count; n++)
            {
                if (activeNodes[n] != null && activeNodes[n].IsAlive)
                {
                    _existingNodesScratch.Add(activeNodes[n]);
                }
            }

            int spawnedCount = 0;
            for (int i = 0; i < positions.Length; i++)
            {
                GameObject existing = _dayResourceSlots[i];
                if (existing != null && existing.activeInHierarchy &&
                    (!existing.TryGetComponent(out ResourceNode existingNode) || existingNode.IsAlive))
                {
                    continue;
                }

                float posX = positions[i];
                bool occupiedBySceneNode = false;
                for (int n = 0; n < _existingNodesScratch.Count; n++)
                {
                    if (Mathf.Abs(_existingNodesScratch[n].transform.position.x - posX) < 1.2f)
                    {
                        _dayResourceSlots[i] = _existingNodesScratch[n].gameObject;
                        occupiedBySceneNode = true;
                        break;
                    }
                }
                if (occupiedBySceneNode) continue;

                GameObject prefab = dayResourcePrefabs[i % dayResourcePrefabs.Length];
                if (prefab != null)
                {
                    GameObject spawned = Instantiate(prefab, new Vector3(posX, 0f, 0f), Quaternion.identity);
                    if (!Application.isPlaying && spawned != null && spawned.TryGetComponent(out ResourceNode rn))
                    {
                        EntityRegistry.RegisterResourceNode(rn);
                    }
                    _dayResourceSlots[i] = spawned;
                    spawnedCount++;
                }
            }
            return spawnedCount;
        }
    }
}
