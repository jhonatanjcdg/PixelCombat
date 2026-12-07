using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using UnityEngine;

namespace PixelFrontier.Player
{
    [RequireComponent(typeof(PlayerStats))]
    [RequireComponent(typeof(PlayerController))]
    public sealed class PlayerCombat : MonoBehaviour
    {
        [Header("Attack Settings")]
        [SerializeField] private float attackSpeed = 2.2f;
        [SerializeField] private float attackStaminaCost = 5f;
        [SerializeField] private float skillMultiplier = 1.0f;
        [SerializeField] private float knockbackForce = 4.5f;

        [Header("Hitbox")]
        [SerializeField] private float attackRangeOffsetX = 0.9f;
        [SerializeField] private float attackOffsetY = 0.65f;
        [SerializeField] private Vector2 attackBoxSize = new(1.5f, 1.35f);
        [SerializeField] private LayerMask targetLayers;

        [Header("Visuals")]
        [SerializeField] private SpriteRenderer slashVisual;
        [SerializeField] private float slashVisualDuration = 0.12f;

        private PlayerStats _stats;
        private PlayerController _controller;
        private StatusEffectHandler _statusHandler;
        private float _cooldownTimer;
        private float _slashTimer;

        private readonly Collider2D[] _hitBuffer = new Collider2D[16];
        private readonly HashSet<IDamageable> _damagedThisSwing = new();

        private float _equipmentAttackSpeed;
        private float _equipmentKnockback;

        public const string DefaultAutoAttackPrefKey = "PF_DefaultAutoAttack";

        public bool IsAutoAttackEnabled { get; private set; }
        public float LastAttackTimestamp { get; private set; } = -10f;
        public float EffectiveAttackSpeed
        {
            get
            {
                ItemDataSO handItem = GetActivePrimaryHandItem();
                float handSpd = (handItem != null && (handItem.category == ItemCategory.Weapon || handItem.category == ItemCategory.Tool) && handItem.attackSpeed > 0f)
                    ? handItem.attackSpeed
                    : 0f;
                float baseSpd = handSpd > 0f ? handSpd : (_equipmentAttackSpeed > 0f ? _equipmentAttackSpeed : attackSpeed);
                float mult = _statusHandler != null ? _statusHandler.AttackSpeedMultiplier : 1f;
                return baseSpd * mult;
            }
        }
        public float EffectiveKnockback
        {
            get
            {
                ItemDataSO handItem = GetActivePrimaryHandItem();
                if (handItem != null && (handItem.category == ItemCategory.Weapon || handItem.category == ItemCategory.Tool) && handItem.knockback > 0f)
                {
                    return handItem.knockback;
                }
                return _equipmentKnockback > 0f ? _equipmentKnockback : knockbackForce;
            }
        }

        private static ItemDataSO GetActivePrimaryHandItem()
        {
            return InventoryManager.Instance != null ? InventoryManager.Instance.GetActiveHotbarItem() : null;
        }
        public float AttackCooldown => 1.0f / Mathf.Max(0.1f, EffectiveAttackSpeed);

        public void SetEquipmentCombatModifiers(float weaponAttackSpeed, float weaponKnockback)
        {
            _equipmentAttackSpeed = weaponAttackSpeed;
            _equipmentKnockback = weaponKnockback;
        }

        private void Awake()
        {
            _stats = GetComponent<PlayerStats>();
            _controller = GetComponent<PlayerController>();
            _statusHandler = GetComponent<StatusEffectHandler>();

            if (slashVisual != null)
            {
                slashVisual.enabled = false;
            }
        }

        private void Start()
        {
            IsAutoAttackEnabled = PlayerPrefs.GetInt(DefaultAutoAttackPrefKey, 0) == 1;
            EventBus.Publish(new AutoAttackToggledEvent(IsAutoAttackEnabled));
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (_cooldownTimer > 0f)
            {
                _cooldownTimer -= dt;
            }

            if (_slashTimer > 0f)
            {
                _slashTimer -= dt;
                if (_slashTimer <= 0f && slashVisual != null)
                {
                    slashVisual.enabled = false;
                }
            }

            if (CoopRuntimeBridge.IsLocalInputPaused || _stats == null || !_stats.IsAlive || _cooldownTimer > 0f)
            {
                return;
            }

            if (_controller != null && _controller.IsAttackInputHeld)
            {
                TryPerformAttack();
            }
            else if (IsAutoAttackEnabled && HasLivingTargetInRange())
            {
                TryPerformAttack();
            }
        }

        public void ToggleAutoAttack()
        {
            SetAutoAttack(!IsAutoAttackEnabled);
        }

        public void SetAutoAttack(bool enabled)
        {
            if (IsAutoAttackEnabled == enabled) return;

            IsAutoAttackEnabled = enabled;
            EventBus.Publish(new AutoAttackToggledEvent(IsAutoAttackEnabled));
        }

        public bool TryPerformAttack()
        {
            if (CoopRuntimeBridge.IsLocalInputPaused || _stats == null || !_stats.IsAlive || _cooldownTimer > 0f)
            {
                return false;
            }

            if (!_stats.TrySpendStamina(attackStaminaCost))
            {
                return false;
            }

            _cooldownTimer = AttackCooldown;
            LastAttackTimestamp = Time.time;
            int facing = _controller != null ? _controller.FacingDirection : 1;

            ShowSlashVisual(facing);
            ExecuteHitbox(facing);
            return true;
        }

        private bool HasLivingTargetInRange()
        {
            int facing = _controller != null ? _controller.FacingDirection : 1;
            int hitCount = QueryHitbox(facing);
            for (int i = 0; i < hitCount; i++)
            {
                Collider2D col = _hitBuffer[i];
                if (col == null) continue;
                IDamageable damageable = col.GetComponentInParent<IDamageable>();
                if (damageable != null && damageable.IsAlive && damageable.TargetType != DamageTargetType.Player)
                {
                    return true;
                }
            }
            return false;
        }

        private void ExecuteHitbox(int facing)
        {
            int hitCount = QueryHitbox(facing);
            _damagedThisSwing.Clear();

            for (int i = 0; i < hitCount; i++)
            {
                Collider2D col = _hitBuffer[i];
                if (col == null) continue;

                IDamageable target = col.GetComponentInParent<IDamageable>();
                if (target == null || !target.IsAlive || target.TargetType == DamageTargetType.Player)
                {
                    continue;
                }

                if (!_damagedThisSwing.Add(target))
                {
                    continue;
                }

                ItemDataSO handItem = GetActivePrimaryHandItem();
                int primaryWeaponAtk = (handItem != null && (handItem.category == ItemCategory.Weapon || handItem.category == ItemCategory.Tool))
                    ? Mathf.Max(0, handItem.bonusATK)
                    : 0;
                ToolType activeToolType = ToolType.None;
                int activeToolTier = 0;
                if (InventoryManager.Instance != null)
                {
                    InventoryManager.Instance.GetActiveToolInfo(out activeToolType, out activeToolTier);
                }

                var damageInfo = new DamageInfo(
                    _stats.Attack + primaryWeaponAtk,
                    skillMultiplier,
                    facing,
                    EffectiveKnockback,
                    gameObject,
                    activeToolType,
                    activeToolTier);

                target.TakeDamage(in damageInfo);
            }
        }

        private int QueryHitbox(int facing)
        {
            Vector2 origin = (Vector2)transform.position + new Vector2(facing * attackRangeOffsetX, attackOffsetY);
            ContactFilter2D filter = default;
            filter.useLayerMask = true;
            filter.layerMask = targetLayers;
            filter.useTriggers = true;

            return Physics2D.OverlapBox(origin, attackBoxSize, 0f, filter, _hitBuffer);
        }

        private void ShowSlashVisual(int facing)
        {
            if (slashVisual == null) return;

            Transform slashTransform = slashVisual.transform;
            slashTransform.localPosition = new Vector3(facing * attackRangeOffsetX, attackOffsetY, 0f);
            slashVisual.flipX = facing < 0;
            slashVisual.enabled = true;
            _slashTimer = slashVisualDuration;
        }
    }
}
