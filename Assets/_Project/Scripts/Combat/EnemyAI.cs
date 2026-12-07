using System;
using PixelFrontier.Core;
using PixelFrontier.Player;
using PixelFrontier.World;
using UnityEngine;

namespace PixelFrontier.Combat
{
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class EnemyAI : MonoBehaviour, IDamageable
    {
        [Header("Stats")]
        [SerializeField] private int maxHP = 30;
        [SerializeField] private int defense = 1;
        [SerializeField] private int attackDamage = 12;
        [SerializeField] private float knockbackForce = 4.0f;
        [SerializeField] private float knockbackResist = 0.1f;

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

        [Header("Visuals & Drops")]
        [SerializeField] private string enemyId = "slime";
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Material whiteFlashMaterial;
        [SerializeField] private WorldHealthBar healthBar;
        [SerializeField] private GameObject pickupPrefab;
        [SerializeField] private int minDrops = 1;
        [SerializeField] private int maxDrops = 2;

        [Header("Status Effect & Pet Egg (Phase 4)")]
        [SerializeField] private bool inflictsStatus;
        [SerializeField] private StatusEffectType statusEffectToInflict;
        [SerializeField] [Range(0f, 1f)] private float statusApplyChance = 0.5f;
        [SerializeField] private GameObject eggPickupPrefab;
        [SerializeField] [Range(0f, 1f)] private float eggDropChance = 0.12f;

        private Rigidbody2D _rb;
        private Transform _playerTransform;
        private IDamageable _playerDamageable;
        private Vector3 _spawnPosition;
        private int _currentHP;
        private int _scaledMaxHP;
        private int _coopEntityKey;
        private int _patrolDirection = 1;
        private float _attackTimer;
        private float _hurtTimer;
        private float _flashTimer;
        private float _lungeActiveTimer;
        private float _lungeCooldownTimer;
        private float _lungeDirection = 1f;
        private float _resolveRetryTimer;
        private Color _originalColor = Color.white;
        private Material _originalMaterial;
        private EnemyVisualAnimator _visualAnimator;
        private bool _isCoopClientPuppet;
        private bool _isDeadProcessed;
        private float _burnTimer;
        private float _burnTickTimer;
        private float _freezeTimer;

        public bool IsBurning => _burnTimer > 0f;
        public bool IsFrozen => _freezeTimer > 0f;

        public Func<int, float, float, float, bool> DirectNetworkDamageHandler { get; set; }
        public Action<int, bool, bool> OnHostAuthoritativeHitApplied { get; set; }

        public bool IsAlive => _currentHP > 0 && !_isDeadProcessed;
        public int CurrentHP => _currentHP;
        public int EffectiveMaxHP => _scaledMaxHP > 0 ? _scaledMaxHP : maxHP;
        public int CoopEntityKey => _coopEntityKey;
        public bool FacingLeft => spriteRenderer != null && spriteRenderer.flipX;
        public int Defense => defense;
        public float KnockbackResist => knockbackResist;
        public DamageTargetType TargetType => DamageTargetType.Enemy;
        public Vector3 HitPopupPosition => transform.position + new Vector3(0f, 1.0f, 0f);

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            _rb.freezeRotation = true;

            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            }
            if (spriteRenderer != null)
            {
                _originalColor = spriteRenderer.color;
                _originalMaterial = spriteRenderer.sharedMaterial;
            }
            _visualAnimator = GetComponent<EnemyVisualAnimator>();

            _spawnPosition = transform.position;
            _scaledMaxHP = CoopDifficultyScaler.ScaleMaxHPForCurrentSession(maxHP);
            _currentHP = _scaledMaxHP;
            healthBar?.SetHealth(_currentHP, _scaledMaxHP);
        }

        private void OnEnable()
        {
            _isDeadProcessed = false;
            _coopEntityKey = CoopCombatRegistry.RegisterEnemy(this);
            EventBus.Subscribe<CoopDifficultyScaleChangedEvent>(HandleCoopDifficultyChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<CoopDifficultyScaleChangedEvent>(HandleCoopDifficultyChanged);
            CoopCombatRegistry.UnregisterEnemy(_coopEntityKey);
            _coopEntityKey = 0;
        }

        private void HandleCoopDifficultyChanged(CoopDifficultyScaleChangedEvent evt)
        {
            ApplyCoopDifficultyScale(evt.ActivePlayerCount);
        }

        public void ApplyCoopDifficultyScale(int playerCount)
        {
            int newMax = CoopDifficultyScaler.ScaleMaxHP(maxHP, playerCount);
            if (_scaledMaxHP <= 0)
            {
                _scaledMaxHP = newMax;
                _currentHP = newMax;
            }
            else if (newMax != _scaledMaxHP)
            {
                float ratio = Mathf.Clamp01((float)_currentHP / _scaledMaxHP);
                _scaledMaxHP = newMax;
                if (IsAlive)
                {
                    _currentHP = Mathf.Max(1, Mathf.RoundToInt(_scaledMaxHP * ratio));
                }
            }
            healthBar?.SetHealth(_currentHP, _scaledMaxHP);
        }

        private void Start()
        {
            ResolvePlayerReference();
        }

        private float EffectiveChaseSpeed => chaseSpeed * (1f + Mathf.Max(0, difficultyTier - 1) * 0.08f) * (_freezeTimer > 0f ? 0.45f : 1f);
        private float EffectiveAttackCooldown => Mathf.Max(0.45f, attackCooldown * (1f - Mathf.Max(0, difficultyTier - 1) * 0.06f));
        private float EffectiveDetectRange => detectRange + Mathf.Max(0, difficultyTier - 1) * 0.65f;

        public void ApplyElementalStatus(bool burn, bool freeze, float duration = 4f)
        {
            if (!IsAlive) return;
            if (burn)
            {
                _burnTimer = Mathf.Max(_burnTimer, duration);
                if (_burnTickTimer <= 0f) _burnTickTimer = 0.85f;
            }
            if (freeze)
            {
                _freezeTimer = Mathf.Max(_freezeTimer, duration);
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (_attackTimer > 0f)
            {
                _attackTimer -= dt;
            }

            if (_hurtTimer > 0f)
            {
                _hurtTimer -= dt;
            }

            if (_lungeActiveTimer > 0f)
            {
                _lungeActiveTimer -= dt;
            }

            if (_lungeCooldownTimer > 0f)
            {
                _lungeCooldownTimer -= dt;
            }

            if (_flashTimer > 0f)
            {
                _flashTimer -= dt;
                if (_flashTimer <= 0f && spriteRenderer != null)
                {
                    if (_originalMaterial != null) spriteRenderer.sharedMaterial = _originalMaterial;
                    spriteRenderer.color = ResolveElementalTint();
                }
            }
            else if (spriteRenderer != null && (_burnTimer > 0f || _freezeTimer > 0f))
            {
                spriteRenderer.color = ResolveElementalTint();
            }

            if (_freezeTimer > 0f)
            {
                _freezeTimer -= dt;
                if (_freezeTimer <= 0f && _flashTimer <= 0f && spriteRenderer != null)
                {
                    spriteRenderer.color = ResolveElementalTint();
                }
            }

            if (_burnTimer > 0f && IsAlive)
            {
                _burnTimer -= dt;
                _burnTickTimer -= dt;
                if (_burnTickTimer <= 0f)
                {
                    _burnTickTimer = 1.0f;
                    int burnDmg = Mathf.Max(4, Mathf.RoundToInt(EffectiveMaxHP * 0.06f));
                    _currentHP = Mathf.Max(0, _currentHP - burnDmg);
                    healthBar?.SetHealth(_currentHP, EffectiveMaxHP);
                    EventBus.Publish(new DamageDealtEvent(HitPopupPosition, burnDmg, false, false));
                    PixelBurstVfx.Spawn(HitPopupPosition, new Color(1f, 0.48f, 0.12f, 1f), new Color(1f, 0.88f, 0.25f, 1f), 5, 2.4f, -1.2f, 0.28f, 0.42f);
                    if (_currentHP <= 0) Die();
                }
                if (_burnTimer <= 0f && _flashTimer <= 0f && spriteRenderer != null)
                {
                    spriteRenderer.color = ResolveElementalTint();
                }
            }
        }

        private Color ResolveElementalTint()
        {
            if (_freezeTimer > 0f) return new Color(0.55f, 0.88f, 1f, 1f);
            if (_burnTimer > 0f) return new Color(1f, 0.64f, 0.42f, 1f);
            return _originalColor;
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

            if (_hurtTimer > 0f)
            {
                return;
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

            if (playerValid)
            {
                float dx = activeTargetTransform.position.x - transform.position.x;
                float dy = Mathf.Abs(activeTargetTransform.position.y - transform.position.y);
                float absDx = Mathf.Abs(dx);

                if (absDx <= attackRange && dy <= 1.25f)
                {
                    _lungeActiveTimer = 0f;
                    _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
                    UpdateFacing(dx);
                    TryAttackTarget(dx, activeTargetTransform, activeTargetDamageable);
                    return;
                }

                if (_lungeActiveTimer > 0f)
                {
                    _rb.linearVelocity = new Vector2(_lungeDirection * EffectiveChaseSpeed * lungeSpeedMultiplier, _rb.linearVelocity.y);
                    UpdateFacing(_lungeDirection);
                    return;
                }

                if (absDx <= EffectiveDetectRange && dy <= 3.2f)
                {
                    float chaseDir = Mathf.Sign(dx);
                    if (canLungeOnAggro && _lungeCooldownTimer <= 0f && absDx > attackRange * 1.45f && absDx <= EffectiveDetectRange * 0.72f)
                    {
                        _lungeDirection = chaseDir;
                        _lungeActiveTimer = 0.28f;
                        _lungeCooldownTimer = Mathf.Max(1.8f, lungeCooldown - (difficultyTier - 1) * 0.25f);
                        _rb.linearVelocity = new Vector2(chaseDir * EffectiveChaseSpeed * lungeSpeedMultiplier, Mathf.Max(_rb.linearVelocity.y, 2.2f));
                        UpdateFacing(chaseDir);
                        return;
                    }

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

        public void SetCoopClientPuppetMode(bool isClientPuppet)
        {
            _isCoopClientPuppet = isClientPuppet;
            if (_rb != null)
            {
                _rb.bodyType = isClientPuppet ? RigidbodyType2D.Kinematic : RigidbodyType2D.Dynamic;
                _rb.linearVelocity = Vector2.zero;
            }
        }

        public void ApplyNetworkVisualState(bool flipX, int currentHp, int scaledMaxHp)
        {
            if (spriteRenderer != null)
            {
                spriteRenderer.flipX = flipX;
            }
            if (scaledMaxHp > 0) _scaledMaxHP = scaledMaxHp;
            _currentHP = Mathf.Clamp(currentHp, 0, EffectiveMaxHP);
            healthBar?.SetHealth(_currentHP, EffectiveMaxHP);

            if (_currentHP <= 0 && !_isDeadProcessed)
            {
                HideDeadVisualsOnly();
            }
        }

        public DamageResult TakeDamage(in DamageInfo damageInfo)
        {
            if (!IsAlive)
            {
                return new DamageResult(0, false, false);
            }

            // Co-op client delegates authoritative enemy damage directly to this enemy's NetworkObject
            if (_isCoopClientPuppet || CoopRuntimeBridge.IsCoopClient)
            {
                if (DirectNetworkDamageHandler != null)
                {
                    DirectNetworkDamageHandler(
                        damageInfo.RawAttackerAtk,
                        damageInfo.SkillMultiplier,
                        damageInfo.HitDirection,
                        damageInfo.KnockbackForce);
                    return new DamageResult(1, false, false);
                }

                if (_coopEntityKey != 0 && CoopRuntimeBridge.OnClientRequestEnemyDamage != null)
                {
                    CoopRuntimeBridge.OnClientRequestEnemyDamage(
                        _coopEntityKey,
                        damageInfo.RawAttackerAtk,
                        damageInfo.SkillMultiplier,
                        damageInfo.HitDirection,
                        damageInfo.KnockbackForce);
                    return new DamageResult(1, false, false);
                }
            }

            DamageCalculator.CalculationResult calc = DamageCalculator.Calculate(
                damageInfo.RawAttackerAtk,
                defense,
                damageInfo.SkillMultiplier);

            int maxHealth = EffectiveMaxHP;
            _currentHP = Mathf.Max(0, _currentHP - calc.Damage);
            healthBar?.SetHealth(_currentHP, maxHealth);

            EventBus.Publish(new DamageDealtEvent(HitPopupPosition, calc.Damage, calc.IsCritical, false));

            _hurtTimer = hurtStunDuration;
            _rb.linearVelocity = DamageCalculator.CalculateKnockback(
                damageInfo.HitDirection,
                damageInfo.KnockbackForce,
                knockbackResist);

            PlayHitFeedback();

            bool killed = _currentHP <= 0;
            if (OnHostAuthoritativeHitApplied != null)
            {
                OnHostAuthoritativeHitApplied.Invoke(calc.Damage, calc.IsCritical, killed);
            }
            else if (CoopRuntimeBridge.IsCoopSessionActive && CoopRuntimeBridge.IsHost && _coopEntityKey != 0)
            {
                CoopRuntimeBridge.OnHostBroadcastEnemyDamage?.Invoke(
                    _coopEntityKey, _currentHP, maxHealth, calc.Damage, calc.IsCritical, killed);
            }

            if (killed)
            {
                Die();
            }

            return new DamageResult(calc.Damage, calc.IsCritical, killed);
        }

        public void ApplyNetworkDamageSnapshot(int newHp, int scaledMaxHp, int damageAmount, bool isCritical, bool killed)
        {
            if (scaledMaxHp > 0) _scaledMaxHP = scaledMaxHp;
            _currentHP = Mathf.Clamp(newHp, 0, EffectiveMaxHP);
            healthBar?.SetHealth(_currentHP, EffectiveMaxHP);

            if (damageAmount > 0)
            {
                EventBus.Publish(new DamageDealtEvent(HitPopupPosition, damageAmount, isCritical, false));
                PlayHitFeedback();
            }

            if (killed || _currentHP <= 0)
            {
                Die();
            }
        }

        private void PlayHitFeedback()
        {
            if (spriteRenderer != null)
            {
                if (whiteFlashMaterial != null)
                {
                    spriteRenderer.sharedMaterial = whiteFlashMaterial;
                }
                spriteRenderer.color = whiteFlashMaterial != null ? Color.white : new Color(1f, 0.55f, 0.55f, 1f);
                _flashTimer = 0.085f;
            }
            _visualAnimator?.TriggerHitPunch();
            PixelBurstSpawner.Instance?.SpawnEnemyHit(HitPopupPosition, enemyId);
        }

        private void TryAttackTarget(float dx, Transform targetTransform, IDamageable targetDamageable)
        {
            if (_attackTimer > 0f || targetDamageable == null || !targetDamageable.IsAlive)
            {
                return;
            }

            _attackTimer = EffectiveAttackCooldown;
            float hitDir = Mathf.Abs(dx) > 0.01f ? Mathf.Sign(dx) : _patrolDirection;
            var info = new DamageInfo(attackDamage, 1f, hitDir, knockbackForce, gameObject);
            targetDamageable.TakeDamage(in info);

            if (inflictsStatus && targetTransform != null && UnityEngine.Random.value <= statusApplyChance)
            {
                if (targetTransform.TryGetComponent(out StatusEffectHandler handler))
                {
                    handler.ApplyEffect(statusEffectToInflict);
                }
            }
        }

        private void Die()
        {
            if (_isDeadProcessed) return;
            _isDeadProcessed = true;

            PixelBurstSpawner.Instance?.SpawnEnemyDefeat(transform.position, enemyId);
            SpawnDrops();
            EventBus.Publish(new EnemyKilledEvent(enemyId, false));

            if (OnHostAuthoritativeHitApplied != null)
            {
                // Keep NetworkObject active briefly so NetworkEnemySync finishes RPC delivery before Despawn.
                HideDeadVisualsOnly();
            }
            else
            {
                gameObject.SetActive(false);
            }
        }

        private void HideDeadVisualsOnly()
        {
            if (_rb != null) _rb.linearVelocity = Vector2.zero;
            if (spriteRenderer != null) spriteRenderer.enabled = false;
            if (healthBar != null) healthBar.gameObject.SetActive(false);
            Collider2D[] cols = GetComponentsInChildren<Collider2D>();
            for (int i = 0; i < cols.Length; i++) cols[i].enabled = false;
        }

        private void SpawnDrops()
        {
            if (ObjectPool.Instance == null)
            {
                return;
            }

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
            GameObject playerGo = GameObject.FindWithTag("Player");
            if (playerGo != null)
            {
                _playerTransform = playerGo.transform;
                _playerDamageable = playerGo.GetComponent<IDamageable>();
            }
        }

        private void UpdateFacing(float dir)
        {
            if (spriteRenderer != null && Mathf.Abs(dir) > 0.01f)
            {
                spriteRenderer.flipX = dir < 0f;
            }
        }
    }
}
