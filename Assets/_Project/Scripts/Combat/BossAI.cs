using System;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.World;
using UnityEngine;

namespace PixelFrontier.Combat
{
    public enum BossAttackPattern
    {
        HeavyDashSlam = 0,
        SeismicJumpSlam = 1,
        ProjectileVolley = 2,
        MinionSummon = 3
    }

    public sealed class BossAI : CombatEntityBase
    {
        [SerializeField] private string bossName = "Rey Slime de Praderas";
        [SerializeField] private float moveSpeed = 2.6f;
        [SerializeField] private float attackRange = 2.0f;
        [SerializeField] private float telegraphDuration = 0.6f;
        [SerializeField] private float attackCooldown = 2.2f;

        [Header("Rewards")]
        [SerializeField] private int goldReward = 100;
        [SerializeField] private int gemReward = 5;
        [SerializeField] private GameObject rareDropPrefab;

        [Header("2-Phase Combat & Patterns (v0.8.0)")]
        [SerializeField] private GameObject projectilePrefab;
        [SerializeField] private GameObject minionPrefab;
        [SerializeField] private float rangedAttackRange = 9.0f;
        [SerializeField] private float dashLungeSpeed = 10.5f;
        [SerializeField] private float dashLungeDuration = 0.34f;
        [SerializeField] private float seismicJumpForce = 11.2f;
        [SerializeField] private float seismicShockwaveRadius = 3.4f;
        [SerializeField] private int volleyCount = 3;
        [SerializeField] private float projectileSpeed = 6.2f;
        [SerializeField] private float enrageHpThreshold = 0.5f;
        [SerializeField] private Color furyAuraColor = new(1f, 0.34f, 0.22f, 1f);

        private Transform _playerTransform;
        private IDamageable _playerDamageable;
        private float _cooldownTimer;
        private float _telegraphTimer;
        private bool _isTelegraphing;
        private BossAttackPattern _pendingPattern = BossAttackPattern.HeavyDashSlam;
        private float _dashActiveTimer;
        private float _dashDir = 1f;
        private bool _dashHitApplied;
        private bool _isSeismicAirborne;
        private float _seismicAirTimer;
        private int _attackCycleCounter;
        private float _furyPulseTimer;

        public int CurrentPhase { get; private set; } = 1;
        public bool IsPhaseTwo => CurrentPhase >= 2;
        public bool IsEnraged => IsPhaseTwo || (EffectiveMaxHP > 0 && ((float)_currentHP / EffectiveMaxHP) <= enrageHpThreshold);
        public override Vector3 HitPopupPosition => transform.position + new Vector3(0f, 2.2f, 0f);

        public event Action OnBossDefeated;
        public event Action<int> OnPhaseChanged;

        public void InitializeForTests(int testMaxHp, GameObject testProjectilePrefab = null, GameObject testMinionPrefab = null)
        {
            maxHP = Mathf.Max(10, testMaxHp);
            _scaledMaxHP = maxHP;
            _currentHP = maxHP;
            CurrentPhase = 1;
            _isDeadProcessed = false;
            projectilePrefab = testProjectilePrefab;
            minionPrefab = testMinionPrefab;
        }

        public BossAttackPattern SelectNextPattern(float absDx, bool phaseTwo, int cycleIndex, bool hasProjectile, bool hasMinion)
        {
            int mod = Mathf.Abs(cycleIndex) % 4;
            if (mod == 3 && hasMinion && (phaseTwo || cycleIndex >= 3))
            {
                return BossAttackPattern.MinionSummon;
            }
            if (mod == 2 && hasProjectile)
            {
                return BossAttackPattern.ProjectileVolley;
            }
            if (mod == 1)
            {
                return absDx > rangedAttackRange * 0.5f && hasProjectile
                    ? BossAttackPattern.ProjectileVolley
                    : BossAttackPattern.SeismicJumpSlam;
            }
            return BossAttackPattern.HeavyDashSlam;
        }

        private void Awake()
        {
            InitializeCombatBase();
        }

        private void OnEnable()
        {
            _isDeadProcessed = false;
            _isTelegraphing = false;
            _isSeismicAirborne = false;
            CurrentPhase = 1;
            _coopEntityKey = CoopCombatRegistry.RegisterBoss(this);
            EventBus.Subscribe<CoopDifficultyScaleChangedEvent>(HandleCoopDifficultyChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<CoopDifficultyScaleChangedEvent>(HandleCoopDifficultyChanged);
            CoopCombatRegistry.UnregisterBoss(_coopEntityKey);
            _coopEntityKey = 0;
        }

        private void Start()
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p != null)
            {
                _playerTransform = p.transform;
                _playerDamageable = p.GetComponent<IDamageable>();
            }
            EventBus.Publish(new BossHealthChangedEvent(true, bossName, _currentHP, EffectiveMaxHP));
        }

        protected override void OnHealthChanged()
        {
            EventBus.Publish(new BossHealthChangedEvent(_currentHP > 0, bossName, _currentHP, EffectiveMaxHP));
            EvaluatePhaseTransition();
        }

        private void EvaluatePhaseTransition()
        {
            if (CurrentPhase == 1 && IsAlive && EffectiveMaxHP > 0 && ((float)_currentHP / EffectiveMaxHP) <= enrageHpThreshold)
            {
                CurrentPhase = 2;
                OnPhaseChanged?.Invoke(2);
                if (Application.isPlaying)
                {
                    VFXManager.Instance?.SpawnBossFuryPulse(transform.position, furyAuraColor);
                    GameFeelManager.Instance?.TriggerCameraShake(0.28f, 0.24f);
                    EventBus.Publish(new FloatingWorldNoticeEvent(HitPopupPosition, "¡FASE 2: FURIA!", furyAuraColor));
                }
            }
        }

        protected override Color ResolveElementalTint()
        {
            if (_freezeTimer > 0f) return new Color(0.55f, 0.88f, 1f, 1f);
            if (_burnTimer > 0f) return new Color(1f, 0.64f, 0.42f, 1f);
            return IsEnraged ? Color.Lerp(_originalColor, furyAuraColor, 0.35f) : _originalColor;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_cooldownTimer > 0f) _cooldownTimer -= dt;
            if (_dashActiveTimer > 0f) _dashActiveTimer -= dt;

            if (_isTelegraphing)
            {
                _telegraphTimer -= dt;
                if (_telegraphTimer <= 0f)
                {
                    _isTelegraphing = false;
                    if (spriteRenderer != null) spriteRenderer.color = ResolveElementalTint();
                    ExecuteTelegraphedAttack();
                }
            }
            else if (_flashTimer <= 0f && spriteRenderer != null && IsEnraged && IsAlive)
            {
                float pulse = 0.5f + 0.5f * Mathf.Sin(Time.time * 7f);
                spriteRenderer.color = Color.Lerp(_originalColor, furyAuraColor, pulse * 0.45f);
            }

            if (IsPhaseTwo && IsAlive)
            {
                _furyPulseTimer -= dt;
                if (_furyPulseTimer <= 0f)
                {
                    _furyPulseTimer = 0.95f;
                    VFXManager.Instance?.SpawnBossFuryPulse(transform.position, furyAuraColor);
                }
            }

            TickCombatBaseTimers(dt, 0.03f, 6, suppressTintOverride: _isTelegraphing || IsEnraged);
        }

        private void FixedUpdate()
        {
            if (_isCoopClientPuppet || CoopRuntimeBridge.IsCoopClient)
            {
                if (_rb != null && _rb.bodyType == RigidbodyType2D.Dynamic)
                {
                    _rb.linearVelocity = Vector2.zero;
                }
                return;
            }

            if (!IsAlive || _isTelegraphing)
            {
                _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
                return;
            }

            if (!CoopCombatRegistry.FindClosestAlivePlayer(
                transform.position,
                _playerTransform,
                _playerDamageable,
                out Transform activeTarget,
                out IDamageable activeDamageable))
            {
                _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
                return;
            }

            if (_isSeismicAirborne)
            {
                _seismicAirTimer += Time.fixedDeltaTime;
                if (_seismicAirTimer > 0.22f && Mathf.Abs(_rb.linearVelocity.y) <= 0.15f && transform.position.y <= 0.45f)
                {
                    TriggerSeismicLandingShockwave();
                }
                else if (_seismicAirTimer > 1.8f)
                {
                    TriggerSeismicLandingShockwave();
                }
                return;
            }

            if (_dashActiveTimer > 0f)
            {
                float enragedDash = IsEnraged ? dashLungeSpeed * 1.18f : dashLungeSpeed;
                _rb.linearVelocity = new Vector2(_dashDir * enragedDash, _rb.linearVelocity.y);
                if (!_dashHitApplied && Mathf.Abs(activeTarget.position.x - transform.position.x) <= attackRange + 0.55f)
                {
                    _dashHitApplied = true;
                    var info = new DamageInfo(EffectiveAttackDamage, IsEnraged ? 1.45f : 1.3f, _dashDir, knockbackForce * 1.15f, gameObject);
                    activeDamageable.TakeDamage(in info);
                }
                return;
            }

            float dx = activeTarget.position.x - transform.position.x;
            float absDx = Mathf.Abs(dx);
            UpdateFacing(dx);

            float effSpeed = (IsEnraged ? moveSpeed * 1.28f : moveSpeed) * (_freezeTimer > 0f ? 0.55f : 1f);

            if (_cooldownTimer <= 0f && absDx <= rangedAttackRange + 1.5f)
            {
                _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
                int activeEnemies = FindObjectsByType<EnemyAI>().Length;
                bool canSummon = minionPrefab != null && activeEnemies < 4;
                BossAttackPattern next = SelectNextPattern(absDx, IsPhaseTwo, _attackCycleCounter, projectilePrefab != null, canSummon);
                StartTelegraph(next, dx);
                return;
            }

            if (absDx <= attackRange * 0.9f)
            {
                _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
            }
            else
            {
                _rb.linearVelocity = new Vector2(Mathf.Sign(dx) * effSpeed, _rb.linearVelocity.y);
            }
        }

        protected override void OnPlayHitFeedback()
        {
            PlayWhiteHitFlash(!_isTelegraphing);
            PixelBurstSpawner.Instance?.SpawnEnemyHit(HitPopupPosition, enemyId, 7);
        }

        private void StartTelegraph(BossAttackPattern pattern, float dx)
        {
            _pendingPattern = pattern;
            _dashDir = Mathf.Abs(dx) > 0.01f ? Mathf.Sign(dx) : 1f;
            _isTelegraphing = true;
            _telegraphTimer = IsEnraged ? telegraphDuration * 0.80f : telegraphDuration;
            _cooldownTimer = IsEnraged ? attackCooldown * 0.72f : attackCooldown;
            _attackCycleCounter++;
            if (spriteRenderer != null)
            {
                spriteRenderer.color = pattern switch
                {
                    BossAttackPattern.ProjectileVolley => new Color(0.75f, 0.48f, 1f, 1f),
                    BossAttackPattern.SeismicJumpSlam => new Color(1f, 0.82f, 0.22f, 1f),
                    BossAttackPattern.MinionSummon => new Color(0.36f, 0.96f, 0.52f, 1f),
                    _ => new Color(1f, 0.34f, 0.28f, 1f)
                };
            }
        }

        private void ExecuteTelegraphedAttack()
        {
            GameFeelManager.Instance?.TriggerCameraShake(0.22f, 0.18f);
            if (!IsAlive) return;
            if (!CoopCombatRegistry.FindClosestAlivePlayer(
                transform.position,
                _playerTransform,
                _playerDamageable,
                out Transform activeTarget,
                out IDamageable activeDamageable))
            {
                return;
            }

            float dx = activeTarget.position.x - transform.position.x;
            float dir = Mathf.Abs(dx) > 0.01f ? Mathf.Sign(dx) : _dashDir;

            switch (_pendingPattern)
            {
                case BossAttackPattern.ProjectileVolley when projectilePrefab != null:
                    FireProjectileVolley(activeTarget.position, dir);
                    return;

                case BossAttackPattern.SeismicJumpSlam:
                    _isSeismicAirborne = true;
                    _seismicAirTimer = 0f;
                    _rb.linearVelocity = new Vector2(dir * moveSpeed * 1.65f, seismicJumpForce);
                    return;

                case BossAttackPattern.MinionSummon when minionPrefab != null:
                    SummonArenaMinions();
                    return;

                default:
                    _dashDir = dir;
                    _dashActiveTimer = dashLungeDuration;
                    _dashHitApplied = false;
                    if (Mathf.Abs(dx) <= attackRange + 0.7f)
                    {
                        _dashHitApplied = true;
                        var info = new DamageInfo(EffectiveAttackDamage, IsEnraged ? 1.45f : 1.3f, dir, knockbackForce * 1.15f, gameObject);
                        activeDamageable.TakeDamage(in info);
                    }
                    return;
            }
        }

        private void TriggerSeismicLandingShockwave()
        {
            _isSeismicAirborne = false;
            _rb.linearVelocity = Vector2.zero;
            VFXManager.Instance?.SpawnSeismicShockwave(transform.position, furyAuraColor);
            GameFeelManager.Instance?.TriggerCameraShake(0.30f, 0.22f);

            if (CoopCombatRegistry.FindClosestAlivePlayer(
                transform.position,
                _playerTransform,
                _playerDamageable,
                out Transform target,
                out IDamageable damageable) && damageable != null && damageable.IsAlive)
            {
                float dist = Vector2.Distance(transform.position, target.position);
                if (dist <= seismicShockwaveRadius)
                {
                    float dir = Mathf.Abs(target.position.x - transform.position.x) > 0.01f
                        ? Mathf.Sign(target.position.x - transform.position.x)
                        : 1f;
                    var info = new DamageInfo(EffectiveAttackDamage, IsEnraged ? 1.55f : 1.35f, dir, knockbackForce * 1.25f, gameObject);
                    damageable.TakeDamage(in info);
                }
            }
        }

        private void SummonArenaMinions()
        {
            if (CoopRuntimeBridge.IsCoopClient || minionPrefab == null) return;
            int count = IsPhaseTwo ? 2 : 1;
            for (int i = 0; i < count; i++)
            {
                float offset = (i == 0 ? -1.8f : 1.8f);
                Vector3 pos = new(transform.position.x + offset, 0.1f, 0f);
                GameObject spawned = (CoopRuntimeBridge.IsCoopHost && CoopRuntimeBridge.OnHostSpawnNetworkEnemy != null)
                    ? CoopRuntimeBridge.OnHostSpawnNetworkEnemy(minionPrefab, pos, Quaternion.identity)
                    : Instantiate(minionPrefab, pos, Quaternion.identity);
                if (spawned != null && spawned.TryGetComponent(out EnemyAI enemy))
                {
                    enemy.SetGlobalArenaChase(true);
                }
            }
            VFXManager.Instance?.SpawnBossFuryPulse(transform.position, new Color(0.42f, 0.96f, 0.56f, 1f));
        }

        private void FireProjectileVolley(Vector3 targetPos, float fallbackDir)
        {
            int count = Mathf.Max(1, volleyCount + (IsPhaseTwo ? 2 : 0));
            Vector3 origin = transform.position + new Vector3(fallbackDir * 0.65f, 1.0f, 0f);
            Vector2 toTarget = (Vector2)(targetPos + new Vector3(0f, 0.45f, 0f) - origin);
            if (toTarget.sqrMagnitude < 0.01f) toTarget = new Vector2(fallbackDir, 0f);
            float baseAngle = Mathf.Atan2(toTarget.y, toTarget.x) * Mathf.Rad2Deg;
            float spreadStep = IsPhaseTwo ? 12f : 14f;
            float startAngle = baseAngle - spreadStep * (count - 1) * 0.5f;
            float spd = IsPhaseTwo ? projectileSpeed * 1.20f : projectileSpeed;
            int projDmg = Mathf.Max(8, Mathf.RoundToInt(EffectiveAttackDamage * 0.85f));

            for (int i = 0; i < count; i++)
            {
                float rad = (startAngle + i * spreadStep) * Mathf.Deg2Rad;
                Vector2 vel = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * spd;
                GameObject projGo = Instantiate(projectilePrefab, origin, Quaternion.identity);
                if (projGo != null && projGo.TryGetComponent(out EnemyProjectile proj))
                {
                    proj.Initialize(vel, projDmg, knockbackForce * 0.65f, gameObject, 3.0f);
                }
            }
        }

        protected override void OnEntityDie()
        {
            if (_isDeadProcessed) return;
            _isDeadProcessed = true;

            GameFeelManager.Instance?.TriggerHitStop(0.035f);
            GameFeelManager.Instance?.TriggerCameraShake(0.25f, 0.22f);
            PixelBurstSpawner.Instance?.SpawnEnemyDefeat(transform.position, enemyId, 14);
            WorldSelectionState.SessionGoldEarned += goldReward;
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                GameManager.Instance.CurrentSaveData.gold += goldReward;
                GameManager.Instance.CurrentSaveData.gems += gemReward;
                string activeWorldId = WorldSelectionState.SelectedWorld != null
                    ? WorldSelectionState.SelectedWorld.worldId
                    : CoopRuntimeBridge.ActiveWorldId;
                bool isHardestBiomeBoss = string.Equals(activeWorldId, "world_inferno_exp", StringComparison.OrdinalIgnoreCase) ||
                                          string.Equals(activeWorldId, "world_inferno_arena", StringComparison.OrdinalIgnoreCase) ||
                                          string.Equals(enemyId, "boss_inferno_lord", StringComparison.OrdinalIgnoreCase) ||
                                          string.Equals(enemyId, "boss_inferno", StringComparison.OrdinalIgnoreCase) ||
                                          string.Equals(enemyId, "boss_night_overlord", StringComparison.OrdinalIgnoreCase);
                if (isHardestBiomeBoss)
                {
                    if (EquipmentManager.Instance != null)
                    {
                        EquipmentManager.Instance.UnlockSecondaryWeaponForAccount(GameManager.Instance.CurrentSaveData);
                    }
                    else
                    {
                        GameManager.Instance.CurrentSaveData.secondaryWeaponUnlocked = true;
                    }
                }
                GameManager.Instance.SaveGame();
            }

            if (rareDropPrefab != null && ObjectPool.Instance != null)
            {
                GameObject drop = ObjectPool.Instance.Spawn(rareDropPrefab, transform.position + new Vector3(0f, 0.8f, 0f), Quaternion.identity);
                if (drop != null && drop.TryGetComponent(out PickupItem pickup))
                {
                    pickup.Launch(new Vector2(0f, 4.5f));
                }
            }

            EventBus.Publish(new EnemyKilledEvent(enemyId, true));
            EventBus.Publish(new BossHealthChangedEvent(false, bossName, 0, EffectiveMaxHP));
            OnBossDefeated?.Invoke();

            if (OnHostAuthoritativeHitApplied != null)
            {
                HideDeadVisualsOnly();
            }
            else
            {
                gameObject.SetActive(false);
            }
        }
    }
}
