using System;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.World;
using UnityEngine;

namespace PixelFrontier.Combat
{
    [RequireComponent(typeof(Rigidbody2D))]
    public sealed class BossAI : MonoBehaviour, IDamageable
    {
        [SerializeField] private string enemyId = "boss_slime_king";
        [SerializeField] private string bossName = "Rey Slime de Praderas";
        [SerializeField] private int maxHP = 220;
        [SerializeField] private int defense = 4;
        [SerializeField] private int attackDamage = 18;
        [SerializeField] private float moveSpeed = 2.6f;
        [SerializeField] private float attackRange = 2.0f;
        [SerializeField] private float telegraphDuration = 0.6f;
        [SerializeField] private float attackCooldown = 2.2f;
        [SerializeField] private float knockbackForce = 6.0f;
        [SerializeField] private float knockbackResist = 0.65f;

        [Header("Rewards")]
        [SerializeField] private int goldReward = 100;
        [SerializeField] private int gemReward = 5;
        [SerializeField] private GameObject rareDropPrefab;

        [Header("Visuals")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Material whiteFlashMaterial;
        [SerializeField] private WorldHealthBar healthBar;

        private Rigidbody2D _rb;
        private Transform _playerTransform;
        private IDamageable _playerDamageable;
        private int _currentHP;
        private float _cooldownTimer;
        private float _telegraphTimer;
        private bool _isTelegraphing;
        private float _flashTimer;
        private Color _baseColor = Color.white;
        private Material _originalMaterial;
        private EnemyVisualAnimator _visualAnimator;

        public event Action OnBossDefeated;

        public bool IsAlive => _currentHP > 0;
        public int Defense => defense;
        public float KnockbackResist => knockbackResist;
        public DamageTargetType TargetType => DamageTargetType.Enemy;
        public Vector3 HitPopupPosition => transform.position + new Vector3(0f, 2.2f, 0f);

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            _rb.freezeRotation = true;
            if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            if (spriteRenderer != null)
            {
                _baseColor = spriteRenderer.color;
                _originalMaterial = spriteRenderer.sharedMaterial;
            }
            _visualAnimator = GetComponent<EnemyVisualAnimator>();

            _currentHP = maxHP;
            healthBar?.SetHealth(_currentHP, maxHP);
        }

        private void Start()
        {
            GameObject p = GameObject.FindWithTag("Player");
            if (p != null)
            {
                _playerTransform = p.transform;
                _playerDamageable = p.GetComponent<IDamageable>();
            }
            EventBus.Publish(new BossHealthChangedEvent(true, bossName, _currentHP, maxHP));
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_cooldownTimer > 0f) _cooldownTimer -= dt;

            if (_flashTimer > 0f)
            {
                _flashTimer -= dt;
                if (_flashTimer <= 0f && spriteRenderer != null)
                {
                    if (_originalMaterial != null) spriteRenderer.sharedMaterial = _originalMaterial;
                    if (!_isTelegraphing) spriteRenderer.color = _baseColor;
                }
            }

            if (_isTelegraphing)
            {
                _telegraphTimer -= dt;
                if (_telegraphTimer <= 0f)
                {
                    _isTelegraphing = false;
                    if (spriteRenderer != null) spriteRenderer.color = _baseColor;
                    ExecuteTelegraphedAttack();
                }
            }
        }

        private void FixedUpdate()
        {
            if (!IsAlive || _isTelegraphing)
            {
                _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
                return;
            }

            if (_playerTransform == null || _playerDamageable == null || !_playerDamageable.IsAlive)
            {
                _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
                return;
            }

            float dx = _playerTransform.position.x - transform.position.x;
            float absDx = Mathf.Abs(dx);
            if (spriteRenderer != null && absDx > 0.05f) spriteRenderer.flipX = dx < 0f;

            if (absDx <= attackRange)
            {
                _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
                if (_cooldownTimer <= 0f)
                {
                    StartTelegraph();
                }
            }
            else
            {
                _rb.linearVelocity = new Vector2(Mathf.Sign(dx) * moveSpeed, _rb.linearVelocity.y);
            }
        }

        public DamageResult TakeDamage(in DamageInfo damageInfo)
        {
            if (!IsAlive) return new DamageResult(0, false, false);

            DamageCalculator.CalculationResult calc = DamageCalculator.Calculate(
                damageInfo.RawAttackerAtk, defense, damageInfo.SkillMultiplier);

            _currentHP = Mathf.Max(0, _currentHP - calc.Damage);
            healthBar?.SetHealth(_currentHP, maxHP);
            EventBus.Publish(new DamageDealtEvent(HitPopupPosition, calc.Damage, calc.IsCritical, false));
            EventBus.Publish(new BossHealthChangedEvent(_currentHP > 0, bossName, _currentHP, maxHP));

            if (spriteRenderer != null)
            {
                if (whiteFlashMaterial != null) spriteRenderer.sharedMaterial = whiteFlashMaterial;
                if (!_isTelegraphing) spriteRenderer.color = whiteFlashMaterial != null ? Color.white : new Color(1f, 0.55f, 0.55f, 1f);
                _flashTimer = 0.085f;
            }
            _visualAnimator?.TriggerHitPunch();
            PixelBurstSpawner.Instance?.SpawnEnemyHit(HitPopupPosition, enemyId, 7);

            bool killed = _currentHP <= 0;
            if (killed)
            {
                Die();
            }

            return new DamageResult(calc.Damage, calc.IsCritical, killed);
        }

        private void StartTelegraph()
        {
            _isTelegraphing = true;
            _telegraphTimer = telegraphDuration;
            _cooldownTimer = attackCooldown;
            if (spriteRenderer != null)
            {
                spriteRenderer.color = new Color(1f, 0.85f, 0.25f, 1f);
            }
        }

        private void ExecuteTelegraphedAttack()
        {
            GameFeelManager.Instance?.TriggerCameraShake(0.22f, 0.18f);
            if (!IsAlive || _playerTransform == null || _playerDamageable == null || !_playerDamageable.IsAlive) return;

            float dx = _playerTransform.position.x - transform.position.x;
            if (Mathf.Abs(dx) <= attackRange + 0.6f)
            {
                float dir = Mathf.Abs(dx) > 0.01f ? Mathf.Sign(dx) : 1f;
                var info = new DamageInfo(attackDamage, 1.25f, dir, knockbackForce, gameObject);
                _playerDamageable.TakeDamage(in info);
            }
        }

        private void Die()
        {
            GameFeelManager.Instance?.TriggerHitStop(0.035f);
            GameFeelManager.Instance?.TriggerCameraShake(0.25f, 0.22f);
            PixelBurstSpawner.Instance?.SpawnEnemyDefeat(transform.position, enemyId, 14);
            WorldSelectionState.SessionGoldEarned += goldReward;
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                GameManager.Instance.CurrentSaveData.gold += goldReward;
                GameManager.Instance.CurrentSaveData.gems += gemReward;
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
            EventBus.Publish(new BossHealthChangedEvent(false, bossName, 0, maxHP));
            OnBossDefeated?.Invoke();
            gameObject.SetActive(false);
        }
    }
}
