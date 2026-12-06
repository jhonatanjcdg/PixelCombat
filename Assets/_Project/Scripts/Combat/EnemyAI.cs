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
        private int _patrolDirection = 1;
        private float _attackTimer;
        private float _hurtTimer;
        private float _flashTimer;
        private float _resolveRetryTimer;
        private Color _originalColor = Color.white;
        private Material _originalMaterial;
        private EnemyVisualAnimator _visualAnimator;

        public bool IsAlive => _currentHP > 0;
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
            _currentHP = maxHP;
            healthBar?.SetHealth(_currentHP, maxHP);
        }

        private void Start()
        {
            ResolvePlayerReference();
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

            if (_flashTimer > 0f)
            {
                _flashTimer -= dt;
                if (_flashTimer <= 0f && spriteRenderer != null)
                {
                    if (_originalMaterial != null) spriteRenderer.sharedMaterial = _originalMaterial;
                    spriteRenderer.color = _originalColor;
                }
            }
        }

        private void FixedUpdate()
        {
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

            bool playerValid = _playerTransform != null && _playerDamageable != null && _playerDamageable.IsAlive;
            if (playerValid)
            {
                float dx = _playerTransform.position.x - transform.position.x;
                float dy = Mathf.Abs(_playerTransform.position.y - transform.position.y);
                float absDx = Mathf.Abs(dx);

                if (absDx <= attackRange && dy <= 1.25f)
                {
                    _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
                    UpdateFacing(dx);
                    TryAttackPlayer(dx);
                    return;
                }

                if (absDx <= detectRange && dy <= 3.0f)
                {
                    float chaseDir = Mathf.Sign(dx);
                    _rb.linearVelocity = new Vector2(chaseDir * chaseSpeed, _rb.linearVelocity.y);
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

        public DamageResult TakeDamage(in DamageInfo damageInfo)
        {
            if (!IsAlive)
            {
                return new DamageResult(0, false, false);
            }

            DamageCalculator.CalculationResult calc = DamageCalculator.Calculate(
                damageInfo.RawAttackerAtk,
                defense,
                damageInfo.SkillMultiplier);

            _currentHP = Mathf.Max(0, _currentHP - calc.Damage);
            healthBar?.SetHealth(_currentHP, maxHP);

            EventBus.Publish(new DamageDealtEvent(HitPopupPosition, calc.Damage, calc.IsCritical, false));

            _hurtTimer = hurtStunDuration;
            _rb.linearVelocity = DamageCalculator.CalculateKnockback(
                damageInfo.HitDirection,
                damageInfo.KnockbackForce,
                knockbackResist);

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

            bool killed = _currentHP <= 0;
            if (killed)
            {
                Die();
            }

            return new DamageResult(calc.Damage, calc.IsCritical, killed);
        }

        private void TryAttackPlayer(float dx)
        {
            if (_attackTimer > 0f || _playerDamageable == null || !_playerDamageable.IsAlive)
            {
                return;
            }

            _attackTimer = attackCooldown;
            float hitDir = Mathf.Abs(dx) > 0.01f ? Mathf.Sign(dx) : _patrolDirection;
            var info = new DamageInfo(attackDamage, 1f, hitDir, knockbackForce, gameObject);
            _playerDamageable.TakeDamage(in info);

            if (inflictsStatus && _playerTransform != null && Random.value <= statusApplyChance)
            {
                if (_playerTransform.TryGetComponent(out StatusEffectHandler handler))
                {
                    handler.ApplyEffect(statusEffectToInflict);
                }
            }
        }

        private void Die()
        {
            PixelBurstSpawner.Instance?.SpawnEnemyDefeat(transform.position, enemyId);
            SpawnDrops();
            EventBus.Publish(new EnemyKilledEvent(enemyId, false));
            gameObject.SetActive(false);
        }

        private void SpawnDrops()
        {
            if (ObjectPool.Instance == null)
            {
                return;
            }

            if (pickupPrefab != null)
            {
                int dropCount = Random.Range(minDrops, maxDrops + 1);
                for (int i = 0; i < dropCount; i++)
                {
                    Vector3 spawnPos = transform.position + new Vector3(Random.Range(-0.25f, 0.25f), 0.5f, 0f);
                    GameObject drop = ObjectPool.Instance.Spawn(pickupPrefab, spawnPos, Quaternion.identity);
                    if (drop != null && drop.TryGetComponent(out PickupItem pickup))
                    {
                        pickup.Launch(new Vector2(Random.Range(-2.2f, 2.2f), Random.Range(3.2f, 4.8f)));
                    }
                }
            }

            if (eggPickupPrefab != null && Random.value <= eggDropChance)
            {
                Vector3 eggPos = transform.position + new Vector3(0f, 0.7f, 0f);
                GameObject eggDrop = ObjectPool.Instance.Spawn(eggPickupPrefab, eggPos, Quaternion.identity);
                if (eggDrop != null && eggDrop.TryGetComponent(out PickupItem eggPickup))
                {
                    eggPickup.Launch(new Vector2(Random.Range(-1.5f, 1.5f), 4.6f));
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
