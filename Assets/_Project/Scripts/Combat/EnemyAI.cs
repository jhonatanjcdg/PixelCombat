using System;
using PixelFrontier.Core;
using PixelFrontier.Player;
using PixelFrontier.World;
using UnityEngine;

namespace PixelFrontier.Combat
{
    public enum EnemyBehaviorArchetype
    {
        Balanced = 0,
        Rusher = 1,
        RangedKiter = 2,
        Tank = 3
    }

    public sealed class EnemyAI : CombatEntityBase
    {
        [Header("Movement & AI")]
        [SerializeField] private float patrolSpeed = 1.5f;
        [SerializeField] private float chaseSpeed = 2.5f;
        [SerializeField] private float patrolRange = 3.5f;
        [SerializeField] private float detectRange = 5.5f;
        [SerializeField] private float attackRange = 1.1f;
        [SerializeField] private float attackCooldown = 1.15f;
        [SerializeField] private float hurtStunDuration = 0.22f;

        [Header("Difficulty & Aggression (v0.6.3)")]
        [SerializeField] [Range(1, 6)] private int difficultyTier = 1;
        [SerializeField] private bool canLungeOnAggro;
        [SerializeField] private float lungeSpeedMultiplier = 1.65f;
        [SerializeField] private float lungeCooldown = 4.0f;

        [Header("Smart Jump, Telegraph & Ranged (v0.8.0)")]
        [SerializeField] private bool canSmartJump = true;
        [SerializeField] private float jumpForce = 8.2f;
        [SerializeField] private float smartJumpCooldown = 1.05f;
        [SerializeField] private float meleeTelegraphDuration = 0.22f;
        [SerializeField] private bool isRangedEnemy;
        [SerializeField] private GameObject projectilePrefab;
        [SerializeField] private float rangedAttackRange = 7.5f;
        [SerializeField] private float projectileSpeed = 6.2f;

        [Header("Drops")]
        [SerializeField] private GameObject pickupPrefab;
        [SerializeField] private int minDrops = 1;
        [SerializeField] private int maxDrops = 2;

        [Header("Status Effect & Pet Egg (Phase 4)")]
        [SerializeField] private bool inflictsStatus;
        [SerializeField] private StatusEffectType statusEffectToInflict;
        [SerializeField] [Range(0f, 1f)] private float statusApplyChance = 0.5f;
        [SerializeField] private GameObject eggPickupPrefab;
        [SerializeField] [Range(0f, 1f)] private float eggDropChance = 0.12f;

        [Header("Performance (Phase 2: Proximity Activation)")]
        [SerializeField] private float activeSimulationRadius = 28f;

        [Header("AI Archetype & Group Coordination (Phase 3)")]
        [SerializeField] private EnemyBehaviorArchetype behaviorArchetype = EnemyBehaviorArchetype.Balanced;
        [SerializeField] private bool alertNearbyAlliesOnHit = true;
        [SerializeField] private float allyAlertRadius = 6.0f;

        private Transform _playerTransform;
        private IDamageable _playerDamageable;
        private Transform _alertedTarget;
        private Vector3 _spawnPosition;
        private int _patrolDirection = 1;
        private float _attackTimer;
        private float _hurtTimer;
        private float _lungeActiveTimer;
        private float _lungeCooldownTimer;
        private float _lungeDirection = 1f;
        private float _smartJumpTimer;
        private float _telegraphTimer;
        private bool _isTelegraphing;
        private bool _pendingRangedShot;
        private float _resolveRetryTimer;
        private bool _globalArenaChase;
        private bool _isDormant;
        private float _dormantCheckTimer;

        public bool GlobalArenaChase => _globalArenaChase;
        internal bool IsWindingUp => _isTelegraphing;
        internal bool IsLunging => _lungeActiveTimer > 0f;
        public bool IsDormant => _isDormant;
        public float ActiveSimulationRadius => activeSimulationRadius;
        public override Vector3 HitPopupPosition => transform.position + new Vector3(0f, 1.0f, 0f);

        private float EffectiveChaseSpeed => chaseSpeed * (1f + Mathf.Max(0, difficultyTier - 1) * 0.08f) * (_freezeTimer > 0f ? 0.45f : 1f);
        private float EffectiveAttackCooldown => Mathf.Max(0.45f, attackCooldown * (1f - Mathf.Max(0, difficultyTier - 1) * 0.06f));
        private float EffectiveDetectRange => _globalArenaChase ? float.PositiveInfinity : detectRange + Mathf.Max(0, difficultyTier - 1) * 0.65f;

        protected override void ApplyEnemyData(EnemyDataSO data)
        {
            chaseSpeed = data.moveSpeed;
            minDrops = data.minDrops;
            maxDrops = data.maxDrops;
            inflictsStatus = data.inflictsStatus;
            statusEffectToInflict = data.statusEffect;
            statusApplyChance = DungeonBalance?.statusApplyChance ?? data.statusApplyChance;
            eggPickupPrefab = data.eggPickupPrefab;
            eggDropChance = data.eggDropChance;
        }

        public void SetGlobalArenaChase(bool enabled)
        {
            _globalArenaChase = enabled;
        }

        public void ConfigureRanged(bool ranged, GameObject projPrefab, float range = 7.5f, float speed = 6.2f)
        {
            isRangedEnemy = ranged;
            projectilePrefab = projPrefab;
            rangedAttackRange = range;
            projectileSpeed = speed;
        }

        public bool CanDetectTargetAtDistance(float absDx, float absDy)
        {
            if (_globalArenaChase) return true;
            return absDx <= EffectiveDetectRange && absDy <= 3.2f;
        }

        public bool EvaluateProximityDormancy(float distanceToNearestPlayer)
        {
            if (_globalArenaChase || !IsAlive)
            {
                _isDormant = false;
                return false;
            }
            _isDormant = distanceToNearestPlayer > activeSimulationRadius;
            return _isDormant;
        }

        private void Awake()
        {
            InitializeCombatBase();
            _spawnPosition = transform.position;
        }

        private void OnEnable()
        {
            _isDeadProcessed = false;
            _isTelegraphing = false;
            _coopEntityKey = CoopCombatRegistry.RegisterEnemy(this);
            EntityRegistry.RegisterEnemy(this);
            EventBus.Subscribe<CoopDifficultyScaleChangedEvent>(HandleCoopDifficultyChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<CoopDifficultyScaleChangedEvent>(HandleCoopDifficultyChanged);
            EntityRegistry.UnregisterEnemy(this);
            CoopCombatRegistry.UnregisterEnemy(_coopEntityKey);
            _coopEntityKey = 0;
        }

        private void Start()
        {
            ResolvePlayerReference();
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (_attackTimer > 0f) _attackTimer -= dt;
            if (_hurtTimer > 0f) _hurtTimer -= dt;
            if (_lungeActiveTimer > 0f) _lungeActiveTimer -= dt;
            if (_lungeCooldownTimer > 0f) _lungeCooldownTimer -= dt;
            if (_smartJumpTimer > 0f) _smartJumpTimer -= dt;

            if (_isTelegraphing)
            {
                _telegraphTimer -= dt;
                if (_telegraphTimer <= 0f)
                {
                    _isTelegraphing = false;
                    if (spriteRenderer != null) spriteRenderer.color = ResolveElementalTint();
                    _visualAnimator?.Strike();
                    ExecuteTelegraphedStrike();
                }
            }

            TickCombatBaseTimers(dt, 0.06f, 4, suppressTintOverride: _isTelegraphing);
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

            if (!IsAlive)
            {
                _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
                return;
            }

            if (_hurtTimer > 0f || _isTelegraphing)
            {
                if (_isTelegraphing) _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
                return;
            }

            if (_isDormant && !_globalArenaChase)
            {
                _dormantCheckTimer -= Time.fixedDeltaTime;
                if (_dormantCheckTimer > 0f)
                {
                    _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
                    return;
                }
                _dormantCheckTimer = 0.35f;
            }

            if (_playerTransform == null)
            {
                _resolveRetryTimer -= Time.fixedDeltaTime;
                if (_resolveRetryTimer <= 0f)
                {
                    _resolveRetryTimer = 0.5f;
                    ResolvePlayerReference();
                }
            }

            bool playerValid = CoopCombatRegistry.FindClosestAlivePlayer(
                transform.position,
                _playerTransform,
                _playerDamageable,
                out Transform activeTargetTransform,
                out IDamageable activeTargetDamageable);

            if (playerValid && !_globalArenaChase)
            {
                float dist = Vector2.Distance(transform.position, activeTargetTransform.position);
                if (EvaluateProximityDormancy(dist))
                {
                    _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
                    return;
                }
            }

            if (playerValid)
            {
                float dx = activeTargetTransform.position.x - transform.position.x;
                float dySigned = activeTargetTransform.position.y - transform.position.y;
                float dy = Mathf.Abs(dySigned);
                float absDx = Mathf.Abs(dx);

                // Melee attack range check
                if (absDx <= attackRange && dy <= 1.35f)
                {
                    _lungeActiveTimer = 0f;
                    _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
                    UpdateFacing(dx);
                    TryStartTelegraphAttack(isRanged: false);
                    return;
                }

                // Ranged attack check (only when ranged is configured and target is within ranged line)
                if (isRangedEnemy && projectilePrefab != null && absDx <= rangedAttackRange && absDx > attackRange * 1.15f && dy <= 3.5f && _attackTimer <= 0f)
                {
                    _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
                    UpdateFacing(dx);
                    TryStartTelegraphAttack(isRanged: true);
                    return;
                }

                if ((behaviorArchetype == EnemyBehaviorArchetype.RangedKiter || isRangedEnemy) && absDx < 2.2f && _attackTimer > 0f)
                {
                    float retreatDir = Mathf.Abs(dx) > 0.01f ? -Mathf.Sign(dx) : -_patrolDirection;
                    _rb.linearVelocity = new Vector2(retreatDir * EffectiveChaseSpeed * 0.85f, _rb.linearVelocity.y);
                    UpdateFacing(dx);
                    return;
                }

                if (_lungeActiveTimer > 0f)
                {
                    _rb.linearVelocity = new Vector2(_lungeDirection * EffectiveChaseSpeed * lungeSpeedMultiplier, _rb.linearVelocity.y);
                    UpdateFacing(_lungeDirection);
                    return;
                }

                if (CanDetectTargetAtDistance(absDx, dy) || (_alertedTarget != null && _alertedTarget == activeTargetTransform && absDx <= detectRange * 2.0f))
                {
                    float chaseDir = absDx > 0.05f ? Mathf.Sign(dx) : _patrolDirection;
                    if (canLungeOnAggro && _lungeCooldownTimer <= 0f && absDx > attackRange * 1.45f && absDx <= 5.5f)
                    {
                        _lungeDirection = chaseDir;
                        _lungeActiveTimer = 0.28f;
                        _lungeCooldownTimer = Mathf.Max(1.8f, lungeCooldown - (difficultyTier - 1) * 0.25f);
                        _rb.linearVelocity = new Vector2(chaseDir * EffectiveChaseSpeed * lungeSpeedMultiplier, Mathf.Max(_rb.linearVelocity.y, 2.2f));
                        UpdateFacing(chaseDir);
                        return;
                    }

                    TrySmartJump(chaseDir, dySigned, absDx);
                    _rb.linearVelocity = new Vector2(chaseDir * EffectiveChaseSpeed, _rb.linearVelocity.y);
                    UpdateFacing(chaseDir);
                    return;
                }
            }

            // Patrol between spawnX +- patrolRange
            float offsetFromSpawn = transform.position.x - _spawnPosition.x;
            if (offsetFromSpawn >= patrolRange)
            {
                _patrolDirection = -1;
            }
            else if (offsetFromSpawn <= -patrolRange)
            {
                _patrolDirection = 1;
            }

            _rb.linearVelocity = new Vector2(_patrolDirection * patrolSpeed, _rb.linearVelocity.y);
            UpdateFacing(_patrolDirection);
        }

        private void TrySmartJump(float chaseDir, float dySigned, float absDx)
        {
            if (!canSmartJump || _smartJumpTimer > 0f) return;
            if (Mathf.Abs(_rb.linearVelocity.y) > 0.25f) return;

            bool playerHigherOnPlatform = dySigned > 0.85f && absDx < 6.5f;
            bool blockedByWall = false;
            if (!playerHigherOnPlatform)
            {
                RaycastHit2D hit = Physics2D.Raycast(
                    (Vector2)transform.position + new Vector2(0f, 0.35f),
                    new Vector2(chaseDir, 0f),
                    0.85f,
                    1 << 8);
                blockedByWall = hit.collider != null;
            }

            if (playerHigherOnPlatform || blockedByWall)
            {
                _smartJumpTimer = smartJumpCooldown;
                _rb.linearVelocity = new Vector2(_rb.linearVelocity.x, jumpForce);
            }
        }

        private void TryStartTelegraphAttack(bool isRanged)
        {
            if (_attackTimer > 0f || _isTelegraphing) return;

            _isTelegraphing = true;
            _pendingRangedShot = isRanged;
            _telegraphTimer = Mathf.Max(0.10f, meleeTelegraphDuration);
            _attackTimer = EffectiveAttackCooldown;

            if (spriteRenderer != null)
            {
                spriteRenderer.color = isRanged
                    ? new Color(0.82f, 0.48f, 1.0f, 1f)
                    : new Color(1.0f, 0.72f, 0.32f, 1f);
            }
        }

        private void ExecuteTelegraphedStrike()
        {
            if (!IsAlive || _isCoopClientPuppet || CoopRuntimeBridge.IsCoopClient) return;

            if (!CoopCombatRegistry.FindClosestAlivePlayer(
                transform.position,
                _playerTransform,
                _playerDamageable,
                out Transform targetTransform,
                out IDamageable targetDamageable) || targetDamageable == null || !targetDamageable.IsAlive)
            {
                return;
            }

            float dx = targetTransform.position.x - transform.position.x;
            float dy = Mathf.Abs(targetTransform.position.y - transform.position.y);

            if (_pendingRangedShot && projectilePrefab != null)
            {
                if (Mathf.Abs(dx) <= rangedAttackRange + 1.5f)
                {
                    Vector3 origin = transform.position + new Vector3(Mathf.Sign(dx) * 0.45f, 0.65f, 0f);
                    Vector2 toTarget = ((Vector2)targetTransform.position + new Vector2(0f, 0.45f)) - (Vector2)origin;
                    if (toTarget.sqrMagnitude < 0.01f) toTarget = new Vector2(Mathf.Sign(dx), 0f);
                    Vector2 vel = toTarget.normalized * projectileSpeed;
                    GameObject projGo = EnemyProjectile.SpawnPooled(projectilePrefab, origin, Quaternion.identity);
                    if (projGo != null && projGo.TryGetComponent(out EnemyProjectile proj))
                    {
                        proj.Initialize(vel, EffectiveAttackDamage, knockbackForce * 0.65f, gameObject, 3.0f);
                    }
                }
                return;
            }

            if (Mathf.Abs(dx) <= attackRange + 0.55f && dy <= 1.55f)
            {
                float hitDir = Mathf.Abs(dx) > 0.01f ? Mathf.Sign(dx) : _patrolDirection;
                var info = new DamageInfo(EffectiveAttackDamage, 1f, hitDir, knockbackForce, gameObject);
                var hit = targetDamageable.TakeDamage(in info);
                if (inflictsStatus && targetTransform != null &&
                    (DungeonBalance == null || (hit.FinalDamage > 0 && !hit.TargetKilled)) &&
                    UnityEngine.Random.value <= statusApplyChance)
                {
                    if (targetTransform.TryGetComponent(out StatusEffectHandler handler))
                    {
                        handler.ApplyEffect(statusEffectToInflict);
                    }
                }
            }
        }

        public EnemyBehaviorArchetype BehaviorArchetype => behaviorArchetype;
        public bool HasAlertedTarget => _alertedTarget != null;

        public void AlertFromAlly(Transform target)
        {
            if (!IsAlive || target == null) return;
            IDamageable candidate = target.GetComponentInParent<IDamageable>();
            if (candidate == null || !candidate.IsAlive || candidate.TargetType != DamageTargetType.Player) return;
            _alertedTarget = target;
            _playerTransform = target;
            _playerDamageable = candidate;
        }

        private void AlertNearbyAllies(Transform target)
        {
            if (!alertNearbyAlliesOnHit || target == null) return;
            var all = EntityRegistry.Enemies;
            float sqrRadius = allyAlertRadius * allyAlertRadius;
            for (int i = 0; i < all.Count; i++)
            {
                EnemyAI ally = all[i];
                if (ally == null || ally == this || !ally.IsAlive) continue;
                if ((ally.transform.position - transform.position).sqrMagnitude <= sqrRadius)
                {
                    ally.AlertFromAlly(target);
                }
            }
        }

        protected override void OnAfterAuthoritativeDamage(in DamageInfo damageInfo)
        {
            _isTelegraphing = false;
            _hurtTimer = hurtStunDuration;
            if (_rb == null) _rb = GetComponent<Rigidbody2D>();
            if (_rb != null)
            {
                _rb.linearVelocity = DamageCalculator.CalculateKnockback(
                    damageInfo.HitDirection,
                    damageInfo.KnockbackForce,
                    knockbackResist);
            }
            if (damageInfo.Attacker != null)
            {
                AlertFromAlly(damageInfo.Attacker.transform);
                AlertNearbyAllies(damageInfo.Attacker.transform);
            }
        }

        protected override void OnPlayHitFeedback()
        {
            PlayWhiteHitFlash(!_isTelegraphing);
            PixelBurstSpawner.Instance?.SpawnEnemyHit(HitPopupPosition, EnemyId);
        }

        protected override void OnEntityDie()
        {
            if (_isDeadProcessed) return;
            _isDeadProcessed = true;

            PixelBurstSpawner.Instance?.SpawnEnemyDefeat(transform.position, EnemyId);
            SpawnDrops();
            WorldConfigSO activeWorld = WorldSelectionState.ForScene(gameObject.scene.name);
            int coins = activeWorld?.GetExplorationBalance(enemyData)?.goldDrop ?? 0;
            if (coins > 0 && GameManager.Instance?.CurrentSaveData is PlayerSaveData save)
            {
                WorldSelectionState.SessionGoldEarned += coins;
                save.gold += coins;
                EventBus.Publish(new EconomyChangedEvent(save.gold, save.survivalTokens, save.gems));
            }
            EventBus.Publish(new EnemyKilledEvent(
                EnemyId,
                false,
                activeWorld != null ? activeWorld.worldId : null,
                activeWorld != null ? activeWorld.mode : (GameModeType?)null));

            if (OnHostAuthoritativeHitApplied != null)
            {
                HideDeadVisualsOnly();
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        private void SpawnDrops()
        {
            if (ObjectPool.Instance == null) return;

            if (pickupPrefab != null)
            {
                int dropCount = UnityEngine.Random.Range(minDrops, maxDrops + 1);
                for (int i = 0; i < dropCount; i++)
                {
                    Vector3 spawnPos = transform.position + new Vector3(UnityEngine.Random.Range(-0.25f, 0.25f), 0.5f, 0f);
                    GameObject drop = ObjectPool.Instance.Spawn(pickupPrefab, spawnPos, Quaternion.identity);
                    if (drop != null && drop.TryGetComponent(out PickupItem pickup))
                    {
                        pickup.Launch(new Vector2(UnityEngine.Random.Range(-2.2f, 2.2f), UnityEngine.Random.Range(3.2f, 4.8f)));
                    }
                }
            }

            if (eggPickupPrefab != null && UnityEngine.Random.value <= eggDropChance)
            {
                Vector3 eggPos = transform.position + new Vector3(0f, 0.7f, 0f);
                GameObject eggDrop = ObjectPool.Instance.Spawn(eggPickupPrefab, eggPos, Quaternion.identity);
                if (eggDrop != null && eggDrop.TryGetComponent(out PickupItem eggPickup))
                {
                    eggPickup.Launch(new Vector2(UnityEngine.Random.Range(-1.5f, 1.5f), 4.6f));
                }
            }
        }

        private void ResolvePlayerReference()
        {
            PlayerStats ps = EntityRegistry.GetPlayerStats();
            if (ps != null)
            {
                _playerTransform = ps.transform;
                _playerDamageable = ps;
                return;
            }

            Transform playerT = EntityRegistry.GetPlayerTransform();
            if (playerT != null)
            {
                _playerTransform = playerT;
                _playerDamageable = playerT.GetComponent<IDamageable>();
            }
        }
    }
}
