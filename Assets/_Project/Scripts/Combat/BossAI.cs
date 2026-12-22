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
        [SerializeField] private float encounterTriggerRadius = 14f;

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
        private bool _encounterStarted;
        private float _bossZoneEntranceX = float.NegativeInfinity;
        private float _bossZoneMinX = float.NegativeInfinity;
        private float _bossZoneMaxX = float.PositiveInfinity;

        internal bool IsWindingUp => _isTelegraphing;
        internal bool IsChargingSpell => _pendingPattern is BossAttackPattern.ProjectileVolley or BossAttackPattern.MinionSummon;
        internal bool IsSeismicAirborne => _isSeismicAirborne;

        public int CurrentPhase { get; private set; } = 1;
        public bool IsEncounterStarted => _encounterStarted;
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

        private Collider2D _bodyCollider;

        protected override void ApplyEnemyData(EnemyDataSO data)
        {
            moveSpeed = data.moveSpeed;
            goldReward = DungeonBalance?.goldDrop ?? data.goldDrop;
            if (!string.IsNullOrEmpty(data.displayName)) bossName = data.displayName;
            innateElement = ResolveBossElement(EnemyId);
        }

        private void Awake()
        {
            InitializeCombatBase();
            _bodyCollider = GetComponent<Collider2D>();
        }

        private void OnEnable()
        {
            _isDeadProcessed = false;
            _isTelegraphing = false;
            _isSeismicAirborne = false;
            CurrentPhase = 1;
            _coopEntityKey = CoopCombatRegistry.RegisterBoss(this);
            EntityRegistry.RegisterBoss(this);
            EventBus.Subscribe<CoopDifficultyScaleChangedEvent>(HandleCoopDifficultyChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<CoopDifficultyScaleChangedEvent>(HandleCoopDifficultyChanged);
            EntityRegistry.UnregisterBoss(this);
            CoopCombatRegistry.UnregisterBoss(_coopEntityKey);
            _coopEntityKey = 0;
        }

        private void Start()
        {
            Player.PlayerStats ps = EntityRegistry.GetPlayerStats();
            if (ps != null)
            {
                _playerTransform = ps.transform;
                _playerDamageable = ps;
            }
            else
            {
                Transform p = EntityRegistry.GetPlayerTransform();
                if (p != null)
                {
                    _playerTransform = p;
                    _playerDamageable = p.GetComponent<IDamageable>();
                }
            }

            // Only show boss bar immediately in Arena mode; Exploration waits until the player enters the Boss Zone.
            bool isArena = WorldSelectionState.SelectedWorld != null &&
                           WorldSelectionState.SelectedWorld.mode == GameModeType.Arena;
            if (isArena)
            {
                BeginEncounter();
            }
        }

        public void ConfigureBossZone(float entranceX, float minX, float maxX)
        {
            _bossZoneEntranceX = entranceX;
            _bossZoneMinX = Mathf.Min(minX, maxX);
            _bossZoneMaxX = Mathf.Max(minX, maxX);
        }

        public void BeginEncounter()
        {
            if (_encounterStarted || !IsAlive) return;
            _encounterStarted = true;
            EventBus.Publish(new BossHealthChangedEvent(true, bossName, _currentHP, EffectiveMaxHP));
            if (Application.isPlaying)
            {
                EventBus.Publish(new FloatingWorldNoticeEvent(HitPopupPosition, $"¡{bossName}!", furyAuraColor));
            }
        }

        protected override void OnHealthChanged()
        {
            if (!_encounterStarted && _currentHP < EffectiveMaxHP && IsAlive)
            {
                BeginEncounter();
            }
            if (_encounterStarted)
            {
                EventBus.Publish(new BossHealthChangedEvent(_currentHP > 0, bossName, _currentHP, EffectiveMaxHP));
            }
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

        private float FeetY => _bodyCollider != null ? _bodyCollider.bounds.min.y : _rb.position.y;

        private static float GroundAt(float x, float feetY)
        {
            RaycastHit2D hit = Physics2D.Raycast(new Vector2(x, feetY + 0.3f), Vector2.down, 32f, 1 << 8);
            return hit.collider != null ? hit.point.y : float.NegativeInfinity;
        }

        private void SetHorizontalSpeed(float speed)
        {
            float step = Time.fixedDeltaTime;
            float next = Mathf.Clamp(_rb.position.x + speed * step, _bossZoneMinX, _bossZoneMaxX);
            _rb.linearVelocity = new Vector2((next - _rb.position.x) / step, _rb.linearVelocity.y);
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

            Vector2 position = _rb.position;
            float boundedX = Mathf.Clamp(position.x, _bossZoneMinX, _bossZoneMaxX);
            if (boundedX != position.x) _rb.position = new Vector2(boundedX, position.y);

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

            if (!_encounterStarted)
            {
                float distToPlayer = Vector2.Distance(transform.position, activeTarget.position);
                bool enteredZone = _bossZoneEntranceX > float.NegativeInfinity && activeTarget.position.x >= _bossZoneEntranceX;
                if (distToPlayer <= encounterTriggerRadius || enteredZone)
                {
                    BeginEncounter();
                }
                else
                {
                    _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
                    return;
                }
            }

            if (_isSeismicAirborne)
            {
                _seismicAirTimer += Time.fixedDeltaTime;
                SetHorizontalSpeed(_rb.linearVelocity.x);
                if (_seismicAirTimer > 0.22f && _rb.linearVelocity.y <= 0.15f &&
                    FeetY - GroundAt(_rb.position.x, FeetY) <= 0.12f)
                {
                    TriggerSeismicLandingShockwave();
                }
                return;
            }

            if (_dashActiveTimer > 0f)
            {
                float enragedDash = IsEnraged ? dashLungeSpeed * 1.18f : dashLungeSpeed;
                SetHorizontalSpeed(_dashDir * enragedDash);
                if (!_dashHitApplied && Mathf.Abs(activeTarget.position.x - transform.position.x) <= attackRange + 0.55f)
                {
                    _dashHitApplied = true;
                    var info = new DamageInfo(EffectiveAttackDamage, IsEnraged ? 1.45f : 1.3f, _dashDir, knockbackForce * 1.15f, gameObject, element: ResolveBossElement(EnemyId));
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
                int activeEnemies = EntityRegistry.CountAliveEnemies();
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
                SetHorizontalSpeed(Mathf.Sign(dx) * effSpeed);
            }
        }

        protected override void OnPlayHitFeedback()
        {
            PlayWhiteHitFlash(!_isTelegraphing);
            PixelBurstSpawner.Instance?.SpawnEnemyHit(HitPopupPosition, EnemyId, 7);
        }

        private SpriteRenderer _telegraphIndicator;
        private static Sprite _telegraphLineSprite;

        public bool IsTelegraphIndicatorActive => _telegraphIndicator != null && _telegraphIndicator.gameObject.activeSelf;

        public void TriggerTelegraphForTests(BossAttackPattern pattern, float dx)
        {
            StartTelegraph(pattern, dx);
        }

        public static ElementType ResolveBossElement(string bossId)
        {
            if (string.IsNullOrWhiteSpace(bossId)) return ElementType.Physical;
            return bossId.Trim().ToLowerInvariant() switch
            {
                "boss_inferno_lord" => ElementType.Fire,
                "boss_glacial_golem" => ElementType.Ice,
                "boss_skeleton_lord" => ElementType.Dark,
                "boss_toxic_mushroom_king" => ElementType.Poison,
                _ => ElementType.Physical
            };
        }

        private void SetTelegraphIndicator(bool active, float dir, BossAttackPattern pattern)
        {
            if (!active)
            {
                if (_telegraphIndicator != null) _telegraphIndicator.gameObject.SetActive(false);
                return;
            }

            if (_telegraphIndicator == null)
            {
                var go = new GameObject("BossTelegraphIndicator");
                go.transform.SetParent(transform, false);
                _telegraphIndicator = go.AddComponent<SpriteRenderer>();
                _telegraphIndicator.sortingOrder = 15;
                if (_telegraphLineSprite == null)
                {
                    var tex = new Texture2D(1, 1);
                    tex.SetPixel(0, 0, Color.white);
                    tex.Apply();
                    _telegraphLineSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);
                }
                _telegraphIndicator.sprite = _telegraphLineSprite;
            }

            float length = pattern == BossAttackPattern.ProjectileVolley ? rangedAttackRange : Mathf.Max(2.2f, attackRange + 1.2f);
            float sign = Mathf.Abs(dir) > 0.01f ? Mathf.Sign(dir) : 1f;
            _telegraphIndicator.transform.localPosition = new Vector3(sign * (length * 0.5f), 0.35f, 0f);
            _telegraphIndicator.transform.localScale = new Vector3(length, pattern == BossAttackPattern.SeismicJumpSlam ? 0.38f : 0.22f, 1f);
            ElementType elem = ResolveBossElement(EnemyId);
            _telegraphIndicator.color = elem switch
            {
                ElementType.Fire => new Color(1f, 0.36f, 0.14f, 0.55f),
                ElementType.Ice => new Color(0.35f, 0.85f, 1f, 0.55f),
                ElementType.Dark => new Color(0.68f, 0.32f, 0.95f, 0.55f),
                ElementType.Poison => new Color(0.45f, 0.92f, 0.28f, 0.55f),
                _ => new Color(1f, 0.25f, 0.25f, 0.55f)
            };
            _telegraphIndicator.gameObject.SetActive(true);
        }

        private void StartTelegraph(BossAttackPattern pattern, float dx)
        {
            _pendingPattern = pattern;
            _dashDir = Mathf.Abs(dx) > 0.01f ? Mathf.Sign(dx) : 1f;
            _isTelegraphing = true;
            _telegraphTimer = IsEnraged ? telegraphDuration * 0.80f : telegraphDuration;
            _cooldownTimer = IsEnraged ? attackCooldown * 0.72f : attackCooldown;
            _attackCycleCounter++;
            SetTelegraphIndicator(true, _dashDir, pattern);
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
            SetTelegraphIndicator(false, _dashDir, _pendingPattern);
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
                    _visualAnimator?.Strike(EnemyPose.Volley, 0.2f);
                    FireProjectileVolley(activeTarget.position, dir);
                    return;

                case BossAttackPattern.SeismicJumpSlam:
                    _isSeismicAirborne = true;
                    _seismicAirTimer = 0f;
                    _rb.linearVelocity = new Vector2(dir * moveSpeed * 1.65f, seismicJumpForce);
                    return;

                case BossAttackPattern.MinionSummon when minionPrefab != null:
                    _visualAnimator?.Strike(EnemyPose.Summon, 0.3f);
                    SummonArenaMinions();
                    return;

                default:
                    _dashDir = dir;
                    _dashActiveTimer = dashLungeDuration;
                    _visualAnimator?.Strike(EnemyPose.Impact, dashLungeDuration);
                    _dashHitApplied = false;
                    if (Mathf.Abs(dx) <= attackRange + 0.7f)
                    {
                        _dashHitApplied = true;
                        var info = new DamageInfo(EffectiveAttackDamage, IsEnraged ? 1.45f : 1.3f, dir, knockbackForce * 1.15f, gameObject, element: ResolveBossElement(EnemyId));
                        activeDamageable.TakeDamage(in info);
                    }
                    return;
            }
        }

        private void TriggerSeismicLandingShockwave()
        {
            _isSeismicAirborne = false;
            _rb.linearVelocity = Vector2.zero;
            _visualAnimator?.Strike(EnemyPose.Impact, 0.2f);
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
                    var info = new DamageInfo(EffectiveAttackDamage, IsEnraged ? 1.55f : 1.35f, dir, knockbackForce * 1.25f, gameObject, element: ResolveBossElement(EnemyId));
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
                float x = Mathf.Clamp(transform.position.x + offset, _bossZoneMinX, _bossZoneMaxX);
                float ground = GroundAt(x, FeetY);
                if (float.IsNegativeInfinity(ground)) continue;
                Vector3 pos = new(x, ground + Physics2D.defaultContactOffset, transform.position.z);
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
                GameObject projGo = EnemyProjectile.SpawnPooled(projectilePrefab, origin, Quaternion.identity);
                if (projGo != null && projGo.TryGetComponent(out EnemyProjectile proj))
                {
                    proj.Initialize(vel, projDmg, knockbackForce * 0.65f, gameObject, 3.0f, ResolveBossElement(EnemyId));
                }
            }
        }

        protected override void OnEntityDie()
        {
            if (_isDeadProcessed) return;
            _isDeadProcessed = true;

            GameFeelManager.Instance?.TriggerHitStop(0.035f);
            GameFeelManager.Instance?.TriggerCameraShake(0.25f, 0.22f);
            string resolvedId = EnemyId;
            PixelBurstSpawner.Instance?.SpawnEnemyDefeat(transform.position, resolvedId, 14);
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
                                          string.Equals(resolvedId, "boss_inferno_lord", StringComparison.OrdinalIgnoreCase) ||
                                          string.Equals(resolvedId, "boss_inferno", StringComparison.OrdinalIgnoreCase) ||
                                          string.Equals(resolvedId, "boss_night_overlord", StringComparison.OrdinalIgnoreCase);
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

            var rewardPrefab = DungeonBalance?.bossDropOverride;
            if (rewardPrefab == null) rewardPrefab = rareDropPrefab;
            if (rewardPrefab != null && ObjectPool.Instance != null)
            {
                GameObject drop = ObjectPool.Instance.Spawn(rewardPrefab, transform.position + new Vector3(0f, 0.8f, 0f), Quaternion.identity);
                if (drop != null && drop.TryGetComponent(out PickupItem pickup))
                {
                    pickup.Launch(new Vector2(0f, 4.5f));
                }
            }

            WorldConfigSO activeWorld = WorldSelectionState.ForScene(gameObject.scene.name);
            EventBus.Publish(new EnemyKilledEvent(
                resolvedId,
                true,
                activeWorld != null ? activeWorld.worldId : null,
                activeWorld != null ? activeWorld.mode : (GameModeType?)null));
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
