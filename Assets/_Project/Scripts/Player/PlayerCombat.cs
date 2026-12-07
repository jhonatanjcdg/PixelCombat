using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using UnityEngine;

namespace PixelFrontier.Player
{
    public enum HotbarActionKind
    {
        None = 0,
        Weapon = 1,
        Tool = 2,
        Consumable = 3,
        Trap = 4
    }

    [RequireComponent(typeof(PlayerStats))]
    [RequireComponent(typeof(PlayerController))]
    public sealed class PlayerCombat : MonoBehaviour
    {
        [Header("Attack Settings (v0.7.1: No Stamina, 100% Hotbar-driven)")]
        [SerializeField] private float attackSpeed = 2.2f;
        [SerializeField] private float skillMultiplier = 1.0f;
        [SerializeField] private float knockbackForce = 4.5f;

        [Header("Hitbox")]
        [SerializeField] private float attackRangeOffsetX = 0.95f;
        [SerializeField] private float attackOffsetY = 0.65f;
        [SerializeField] private Vector2 attackBoxSize = new(1.65f, 1.40f);
        [SerializeField] private LayerMask targetLayers;

        [Header("Visuals & Hand Equipment")]
        [SerializeField] private SpriteRenderer slashVisual;
        [SerializeField] private float slashVisualDuration = 0.14f;
        [SerializeField] private SpriteRenderer heldItemRenderer;

        private PlayerStats _stats;
        private PlayerController _controller;
        private StatusEffectHandler _statusHandler;
        private InventoryManager _overrideInventory;
        private float _cooldownTimer;
        private float _slashTimer;
        private float _swingAnimTimer;
        private float _swingAnimDuration = 0.18f;
        private float _emptyFeedbackCooldown;

        private readonly Collider2D[] _hitBuffer = new Collider2D[16];
        private readonly HashSet<IDamageable> _damagedThisSwing = new();

        private float _equipmentAttackSpeed;
        private float _equipmentKnockback;

        public const string DefaultAutoAttackPrefKey = "PF_DefaultAutoAttack";

        public bool IsAutoAttackEnabled { get; private set; }
        public float LastAttackTimestamp { get; private set; } = -10f;
        public HotbarActionKind LastActionKind { get; private set; } = HotbarActionKind.None;

        private InventoryManager ResolveInventory() => _overrideInventory != null ? _overrideInventory : InventoryManager.Instance;

        public void InitializeForTests(InventoryManager inventoryOverride, LayerMask layers = default)
        {
            _overrideInventory = inventoryOverride;
            if (layers.value != 0) targetLayers = layers;
            if (_stats == null) _stats = GetComponent<PlayerStats>();
            if (_controller == null) _controller = GetComponent<PlayerController>();
            if (_statusHandler == null) _statusHandler = GetComponent<StatusEffectHandler>();
        }

        public ItemDataSO GetActivePrimaryHandItem()
        {
            InventoryManager inv = ResolveInventory();
            return inv != null ? inv.GetActiveHotbarItem() : null;
        }

        public HotbarActionKind ClassifyHotbarItem(ItemDataSO item)
        {
            if (item == null) return HotbarActionKind.None;
            return item.category switch
            {
                ItemCategory.Weapon => HotbarActionKind.Weapon,
                ItemCategory.Tool => HotbarActionKind.Tool,
                ItemCategory.Consumable => HotbarActionKind.Consumable,
                ItemCategory.Trap => HotbarActionKind.Trap,
                _ => HotbarActionKind.None
            };
        }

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
            EnsureHeldItemRenderer();
        }

        private void Start()
        {
            IsAutoAttackEnabled = PlayerPrefs.GetInt(DefaultAutoAttackPrefKey, 0) == 1;
            EventBus.Publish(new AutoAttackToggledEvent(IsAutoAttackEnabled));
            RefreshHeldItemVisual();
        }

        private void OnEnable()
        {
            EventBus.Subscribe<InventoryChangedEvent>(HandleInventoryChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<InventoryChangedEvent>(HandleInventoryChanged);
        }

        private void HandleInventoryChanged(InventoryChangedEvent evt)
        {
            RefreshHeldItemVisual();
        }

        private void EnsureHeldItemRenderer()
        {
            if (heldItemRenderer != null) return;
            Transform existing = transform.Find("HeldItemVisual");
            if (existing != null)
            {
                heldItemRenderer = existing.GetComponent<SpriteRenderer>();
                return;
            }

            var go = new GameObject("HeldItemVisual");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = new Vector3(0.42f, 0.56f, 0f);
            go.transform.localScale = new Vector3(0.85f, 0.85f, 1f);
            heldItemRenderer = go.AddComponent<SpriteRenderer>();
            heldItemRenderer.sortingOrder = 14;
            heldItemRenderer.enabled = false;
        }

        public void RefreshHeldItemVisual()
        {
            if (heldItemRenderer == null) EnsureHeldItemRenderer();
            if (heldItemRenderer == null) return;

            ItemDataSO handItem = GetActivePrimaryHandItem();
            HotbarActionKind kind = ClassifyHotbarItem(handItem);
            bool showInHand = (kind == HotbarActionKind.Weapon || kind == HotbarActionKind.Tool) && handItem != null && handItem.icon != null;

            heldItemRenderer.enabled = showInHand;
            if (showInHand)
            {
                heldItemRenderer.sprite = handItem.icon;
                UpdateHeldItemTransform();
            }
        }

        private void UpdateHeldItemTransform()
        {
            if (heldItemRenderer == null || !heldItemRenderer.enabled) return;

            int facing = _controller != null ? _controller.FacingDirection : 1;
            heldItemRenderer.flipX = facing < 0;

            float baseX = facing * 0.42f;
            float baseY = 0.58f;
            float zRot = 0f;

            if (_swingAnimTimer > 0f && _swingAnimDuration > 0f)
            {
                float progress = 1f - Mathf.Clamp01(_swingAnimTimer / _swingAnimDuration);
                float arc = Mathf.Lerp(52f, -88f, progress);
                zRot = facing >= 0 ? arc : -arc;
                baseX = facing * (0.48f + Mathf.Sin(progress * Mathf.PI) * 0.24f);
                baseY = 0.62f + Mathf.Sin(progress * Mathf.PI) * 0.14f;
            }
            else
            {
                zRot = facing >= 0 ? 12f : -12f;
            }

            heldItemRenderer.transform.localPosition = new Vector3(baseX, baseY, 0f);
            heldItemRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, zRot);
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (_cooldownTimer > 0f) _cooldownTimer -= dt;
            if (_emptyFeedbackCooldown > 0f) _emptyFeedbackCooldown -= dt;

            if (_slashTimer > 0f)
            {
                _slashTimer -= dt;
                if (_slashTimer <= 0f && slashVisual != null)
                {
                    slashVisual.enabled = false;
                }
            }

            if (_swingAnimTimer > 0f)
            {
                _swingAnimTimer -= dt;
            }

            RefreshHeldItemVisual();
            UpdateHeldItemTransform();

            if (CoopRuntimeBridge.IsLocalInputPaused || _stats == null || !_stats.IsAlive || _cooldownTimer > 0f)
            {
                return;
            }

            if (_controller != null && _controller.IsAttackInputHeld)
            {
                TryPerformAttack();
            }
            else if (IsAutoAttackEnabled)
            {
                HotbarActionKind kind = ClassifyHotbarItem(GetActivePrimaryHandItem());
                if ((kind == HotbarActionKind.Weapon || kind == HotbarActionKind.Tool) && HasLivingTargetInRange())
                {
                    TryPerformAttack();
                }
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

            ItemDataSO handItem = GetActivePrimaryHandItem();
            HotbarActionKind actionKind = ClassifyHotbarItem(handItem);
            InventoryManager inv = ResolveInventory();

            // 1. Empty slot or non-usable Material / Key / Scroll / Book / Egg / Card -> NO attack, NO damage!
            if (actionKind == HotbarActionKind.None)
            {
                LastActionKind = HotbarActionKind.None;
                if (_emptyFeedbackCooldown <= 0f)
                {
                    _emptyFeedbackCooldown = 1.45f;
                    string hint = handItem != null
                        ? $"Selecciona un arma o herramienta (no {handItem.displayName})"
                        : "Selecciona un arma, pico o hacha en la Hotbar";
                    EventBus.Publish(new FloatingWorldNoticeEvent(
                        transform.position + new Vector3(0f, 1.55f, 0f),
                        hint,
                        new Color(1f, 0.84f, 0.42f, 1f)));
                }
                return false;
            }

            // 2. Consumable (Potion / Food) -> Drink / eat immediately with healing particles & SFX!
            if (actionKind == HotbarActionKind.Consumable)
            {
                LastActionKind = HotbarActionKind.Consumable;
                if (inv != null && inv.UseHotbarSlot(inv.SelectedHotbarIndex, _stats, out string useMsg))
                {
                    _cooldownTimer = 0.45f;
                    LastAttackTimestamp = Time.time;
                    AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.9f);
                    Color burstA = handItem.healAmount > 0 ? new Color(0.32f, 0.96f, 0.52f, 1f) : new Color(0.34f, 0.72f, 1f, 1f);
                    Color burstB = new Color(0.95f, 1f, 0.72f, 1f);
                    PixelBurstVfx.Spawn(transform.position + new Vector3(0f, 0.85f, 0f), burstA, burstB, 10, 2.8f, -1.8f, 0.46f, 0.55f);
                    EventBus.Publish(new FloatingWorldNoticeEvent(transform.position + new Vector3(0f, 1.55f, 0f), useMsg, burstA));
                    return true;
                }

                if (_emptyFeedbackCooldown <= 0f)
                {
                    _emptyFeedbackCooldown = 1.2f;
                    EventBus.Publish(new FloatingWorldNoticeEvent(
                        transform.position + new Vector3(0f, 1.55f, 0f),
                        "Salud y Maná al máximo",
                        new Color(0.75f, 0.90f, 1f, 1f)));
                }
                return false;
            }

            // 3. Trap / Wall / Torch -> Place directly in the world!
            if (actionKind == HotbarActionKind.Trap)
            {
                LastActionKind = HotbarActionKind.Trap;
                if (inv != null && inv.UseHotbarSlot(inv.SelectedHotbarIndex, _stats, out string trapMsg))
                {
                    _cooldownTimer = 0.40f;
                    LastAttackTimestamp = Time.time;
                    AudioManager.Instance?.PlaySFX(SfxId.MineChop, 0.8f);
                    EventBus.Publish(new FloatingWorldNoticeEvent(transform.position + new Vector3(0f, 1.55f, 0f), trapMsg, new Color(0.96f, 0.84f, 0.44f, 1f)));
                    return true;
                }
                return false;
            }

            // 4. Weapon or Tool (Pickaxe / Axe) -> Perform swing & hitbox!
            LastActionKind = actionKind;
            _cooldownTimer = AttackCooldown;
            LastAttackTimestamp = Time.time;
            _swingAnimDuration = Mathf.Clamp(AttackCooldown * 0.55f, 0.14f, 0.24f);
            _swingAnimTimer = _swingAnimDuration;

            int facing = _controller != null ? _controller.FacingDirection : 1;
            ShowSlashVisual(facing, handItem, actionKind);
            ExecuteHitbox(facing, handItem, actionKind);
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

        public int ComputeHitDamageForTarget(ItemDataSO handItem, HotbarActionKind actionKind, DamageTargetType targetType)
        {
            if (handItem == null || actionKind == HotbarActionKind.None) return 0;

            if (actionKind == HotbarActionKind.Weapon)
            {
                // Exact active Hotbar weapon ATK + PlayerStats.Attack (which includes base + Secondary Weapon bonus + cards + rings + pet + Weakness debuff)
                return Mathf.Max(1, _stats.Attack + Mathf.Max(0, handItem.bonusATK));
            }

            if (actionKind == HotbarActionKind.Tool)
            {
                if (targetType == DamageTargetType.ResourceNode)
                {
                    return Mathf.Max(4, _stats.Attack + Mathf.Max(0, handItem.bonusATK));
                }
                // Minimal tool damage against enemies (PSG2 style: tools harvest nodes, weapons fight monsters!)
                int toolRaw = Mathf.Max(2, Mathf.RoundToInt(Mathf.Max(4, handItem.bonusATK) * 0.5f));
                return toolRaw;
            }

            return 0;
        }

        private void ExecuteHitbox(int facing, ItemDataSO handItem, HotbarActionKind actionKind)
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

                ToolType activeToolType = actionKind == HotbarActionKind.Tool ? handItem.toolType : ToolType.None;
                int activeToolTier = actionKind == HotbarActionKind.Tool ? handItem.toolTier : 0;
                int atkPower = ComputeHitDamageForTarget(handItem, actionKind, target.TargetType);

                var damageInfo = new DamageInfo(
                    atkPower,
                    skillMultiplier,
                    facing,
                    EffectiveKnockback,
                    gameObject,
                    activeToolType,
                    activeToolTier);

                DamageResult result = target.TakeDamage(in damageInfo);
                if (result.FinalDamage > 0)
                {
                    SpawnImpactVfx(target, handItem, actionKind, result.IsCritical);
                }
            }
        }

        private static void SpawnImpactVfx(IDamageable target, ItemDataSO handItem, HotbarActionKind actionKind, bool isCrit)
        {
            Vector3 hitPos = target.HitPopupPosition - new Vector3(0f, 0.55f, 0f);
            if (target.TargetType == DamageTargetType.ResourceNode)
            {
                if (handItem != null && handItem.toolType == ToolType.Pickaxe)
                {
                    // Metallic yellow-white pickaxe sparks
                    PixelBurstVfx.Spawn(hitPos, new Color(1f, 0.92f, 0.42f, 1f), Color.white, 9, 4.8f, 11f, 0.30f, 0.48f);
                }
                else
                {
                    // Warm wooden splinter chips
                    PixelBurstVfx.Spawn(hitPos, new Color(0.76f, 0.48f, 0.22f, 1f), new Color(0.54f, 0.32f, 0.14f, 1f), 9, 4.0f, 12f, 0.34f, 0.56f);
                }
                return;
            }

            Color c1 = ResolveWeaponSlashColor(handItem);
            Color c2 = isCrit ? new Color(1f, 0.96f, 0.45f, 1f) : Color.white;
            PixelBurstVfx.Spawn(hitPos, c1, c2, isCrit ? 12 : 7, isCrit ? 5.2f : 3.8f, 8f, 0.28f, isCrit ? 0.62f : 0.48f);
        }

        private static Color ResolveWeaponSlashColor(ItemDataSO item)
        {
            if (item == null) return Color.white;
            return item.rarity switch
            {
                ItemRarity.Common => new Color(0.96f, 0.90f, 0.72f, 0.95f),
                ItemRarity.Uncommon => new Color(1f, 0.74f, 0.38f, 0.95f),
                ItemRarity.Rare => new Color(0.55f, 0.88f, 1f, 0.95f),
                ItemRarity.Epic => new Color(1f, 0.84f, 0.28f, 0.95f),
                ItemRarity.Master => new Color(0.96f, 0.36f, 1f, 0.95f),
                _ => Color.white
            };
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

        private void ShowSlashVisual(int facing, ItemDataSO handItem, HotbarActionKind actionKind)
        {
            if (slashVisual == null) return;

            Transform slashTransform = slashVisual.transform;
            slashTransform.localPosition = new Vector3(facing * attackRangeOffsetX, attackOffsetY, 0f);
            float scale = actionKind == HotbarActionKind.Weapon ? 1.18f : 0.82f;
            slashTransform.localScale = new Vector3(scale, scale, 1f);
            slashVisual.color = actionKind == HotbarActionKind.Weapon
                ? ResolveWeaponSlashColor(handItem)
                : new Color(0.92f, 0.96f, 1f, 0.65f);
            slashVisual.flipX = facing < 0;
            slashVisual.enabled = true;
            _slashTimer = slashVisualDuration;
        }
    }
}
