using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using UnityEngine;
using UnityEngine.SceneManagement;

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
        public const float HealingStaffCoopRadius = 6.5f;

        [Header("Attack Settings (v0.7.2: No Stamina, 100% Hotbar-driven)")]
        [SerializeField] private float attackSpeed = 2.2f;
        [SerializeField] private float skillMultiplier = 1.0f;
        [SerializeField] private float knockbackForce = 4.5f;

        [Header("Hitbox")]
        [SerializeField] private float attackRangeOffsetX = 0.95f;
        [SerializeField] private float attackOffsetY = 0.65f;
        [SerializeField] private Vector2 attackBoxSize = new(1.65f, 1.40f);
        [SerializeField] private LayerMask targetLayers;

        [Header("Visuals, Multi-Frame Slash & Hand Equipment (v0.7.2)")]
        [SerializeField] private SpriteRenderer slashVisual;
        [SerializeField] private Sprite[] slashFrames;
        [SerializeField] private float slashVisualDuration = 0.18f;
        [SerializeField] private SpriteRenderer heldItemRenderer;

        [Header("Projectile & Healing Aura Sprites (v0.7.2)")]
        [SerializeField] private Sprite arrowProjectileSprite;
        [SerializeField] private Sprite arcaneOrbSprite;
        [SerializeField] private Sprite fireballSprite;
        [SerializeField] private Sprite frostShardSprite;
        [SerializeField] private Sprite healingWaveSprite;

        private enum SwingAnimStyle
        {
            None = 0,
            SwordArc = 1,
            ToolChop = 2,
            BowRecoil = 3,
            StaffCast = 4
        }

        private PlayerStats _stats;
        private PlayerController _controller;
        private Rigidbody2D _body;
        private StatusEffectHandler _statusHandler;
        private InventoryManager _overrideInventory;
        private float _cooldownTimer;
        private float _slashTimer;
        private float _swingAnimTimer;
        private float _swingAnimDuration = 0.20f;
        private SwingAnimStyle _swingStyle = SwingAnimStyle.None;
        private float _emptyFeedbackCooldown;

        private readonly Collider2D[] _hitBuffer = new Collider2D[16];
        private readonly HashSet<IDamageable> _damagedThisSwing = new();

        private float _equipmentAttackSpeed;
        private float _equipmentKnockback;
        private int _comboStep;
        private float _comboResetTimer;
        private float _attackHoldDuration;
        private bool _wasAttackHeld;
        private bool _isBlocking;

        public const string DefaultAutoAttackPrefKey = "PF_DefaultAutoAttack";
        public const float ChargedAttackHoldThreshold = 0.55f;

        public bool IsAutoAttackEnabled { get; private set; }
        public float LastAttackTimestamp { get; private set; } = -10f;
        public HotbarActionKind LastActionKind { get; private set; } = HotbarActionKind.None;
        public WeaponAttackType LastWeaponAttackType { get; private set; } = WeaponAttackType.Melee;
        public PlayerProjectile LastFiredProjectile { get; private set; }
        public int LastHealedAmount { get; private set; }
        public int CurrentComboStep => _comboStep;
        public bool IsBlocking => _isBlocking;
        public PlayerSkillExecutor SkillExecutor { get; private set; }

        private InventoryManager ResolveInventory() => _overrideInventory != null ? _overrideInventory : InventoryManager.Instance;

        public void InitializeForTests(InventoryManager inventoryOverride, LayerMask layers = default)
        {
            _overrideInventory = inventoryOverride;
            if (layers.value != 0) targetLayers = layers;
            if (_stats == null) _stats = GetComponent<PlayerStats>();
            if (_controller == null) _controller = GetComponent<PlayerController>();
            if (_statusHandler == null) _statusHandler = GetComponent<StatusEffectHandler>();
            _body = GetComponent<Rigidbody2D>();
            SkillExecutor = GetComponent<PlayerSkillExecutor>() ?? gameObject.AddComponent<PlayerSkillExecutor>();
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
            _body = GetComponent<Rigidbody2D>();
            SkillExecutor = GetComponent<PlayerSkillExecutor>() ?? gameObject.AddComponent<PlayerSkillExecutor>();

            RegisterProjectileVisuals();

            if (slashVisual != null)
            {
                slashVisual.enabled = false;
            }
            EnsureHeldItemRenderer();
        }

        private void RegisterProjectileVisuals()
        {
            if (arrowProjectileSprite != null) PlayerProjectile.RegisterSprite(ProjectileVisualType.Arrow, arrowProjectileSprite);
            if (arcaneOrbSprite != null) PlayerProjectile.RegisterSprite(ProjectileVisualType.ArcaneOrb, arcaneOrbSprite);
            if (fireballSprite != null) PlayerProjectile.RegisterSprite(ProjectileVisualType.Fireball, fireballSprite);
            if (frostShardSprite != null) PlayerProjectile.RegisterSprite(ProjectileVisualType.FrostShard, frostShardSprite);
            if (healingWaveSprite != null) HealingWaveVfx.RegisterRingSprite(healingWaveSprite);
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
            CoopRuntimeBridge.OnApplyNetworkPlayerProjectile += HandleNetworkPlayerProjectile;
            CoopRuntimeBridge.OnApplyNetworkHealingWave += HandleNetworkHealingWave;
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<InventoryChangedEvent>(HandleInventoryChanged);
            CoopRuntimeBridge.OnApplyNetworkPlayerProjectile -= HandleNetworkPlayerProjectile;
            CoopRuntimeBridge.OnApplyNetworkHealingWave -= HandleNetworkHealingWave;
        }

        private void HandleInventoryChanged(InventoryChangedEvent evt)
        {
            RefreshHeldItemVisual();
        }

        private void HandleNetworkPlayerProjectile(
            Vector3 origin, Vector2 direction, int projType, float speed, int damage, float knockback, bool inflictsBurn, bool inflictsFreeze, string sceneName)
        {
            if (!string.Equals(sceneName, SceneManager.GetActiveScene().name, System.StringComparison.Ordinal)) return;
            PlayerProjectile.SpawnPooled(
                origin,
                direction,
                speed,
                damage,
                knockback,
                (ProjectileVisualType)projType,
                targetLayers,
                null,
                inflictsBurn,
                inflictsFreeze,
                visualOnly: true);
        }

        private void HandleNetworkHealingWave(Vector3 origin, int healAmount, float radius, string casterName, string sceneName)
        {
            if (!string.Equals(sceneName, SceneManager.GetActiveScene().name, System.StringComparison.Ordinal)) return;
            HealingWaveVfx.Spawn(origin, radius * 0.72f);

            if (_stats == null || !_stats.IsAlive || healAmount <= 0) return;
            float distSqr = ((Vector2)transform.position - (Vector2)origin).sqrMagnitude;
            if (distSqr <= radius * radius)
            {
                int hpBefore = _stats.CurrentHP;
                _stats.Heal(healAmount);
                int healed = _stats.CurrentHP - hpBefore;
                if (healed > 0)
                {
                    AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.85f);
                    EventBus.Publish(new FloatingWorldNoticeEvent(
                        transform.position + new Vector3(0f, 1.65f, 0f),
                        $"+{healed} HP ({casterName})",
                        new Color(0.42f, 1f, 0.60f, 1f)));
                }
            }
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
            go.transform.localPosition = new Vector3(0.36f, 0.62f, 0f);
            go.transform.localScale = new Vector3(0.92f, 0.92f, 1f);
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

            float baseX = facing * 0.36f;
            float baseY = 0.62f;
            float zRot = facing >= 0 ? 10f : -10f;
            Vector3 scale = new(0.92f, 0.92f, 1f);

            if (_swingAnimTimer > 0f && _swingAnimDuration > 0f)
            {
                float progress = 1f - Mathf.Clamp01(_swingAnimTimer / _swingAnimDuration);

                switch (_swingStyle)
                {
                    case SwingAnimStyle.SwordArc:
                    {
                        // Fluid SNES sword arc: -65° (cocked back/high) sweeping smoothly through to +115° follow-through!
                        float eased = progress < 0.2f
                            ? Mathf.Lerp(0f, 0.1f, progress / 0.2f)
                            : Mathf.Lerp(0.1f, 1f, Mathf.Sin(((progress - 0.2f) / 0.8f) * Mathf.PI * 0.5f));
                        float angle = Mathf.Lerp(65f, -115f, eased);
                        zRot = facing >= 0 ? angle : -angle;
                        float rad = (90f - Mathf.Lerp(-65f, 115f, eased)) * Mathf.Deg2Rad;
                        baseX = facing * (0.28f + Mathf.Cos(rad) * 0.38f);
                        baseY = 0.64f + Mathf.Sin(rad) * 0.32f;
                        break;
                    }
                    case SwingAnimStyle.ToolChop:
                    {
                        // Heavy overhead mining/chopping impact strike
                        float eased = Mathf.Pow(progress, 0.65f);
                        float angle = Mathf.Lerp(82f, -72f, eased);
                        zRot = facing >= 0 ? angle : -angle;
                        baseX = facing * (0.34f + Mathf.Sin(eased * Mathf.PI) * 0.30f);
                        baseY = 0.72f + Mathf.Cos(eased * Mathf.PI) * 0.24f;
                        break;
                    }
                    case SwingAnimStyle.BowRecoil:
                    {
                        // Draw stretch & snap recoil on release
                        float kick = Mathf.Sin(progress * Mathf.PI);
                        baseX = facing * (0.44f - kick * 0.16f);
                        baseY = 0.68f + kick * 0.04f;
                        zRot = facing >= 0 ? (kick * 14f) : (-kick * 14f);
                        scale = new Vector3(0.92f + kick * 0.14f, 0.92f - kick * 0.08f, 1f);
                        break;
                    }
                    case SwingAnimStyle.StaffCast:
                    {
                        // Lift staff high with luminous tip surge
                        float lift = Mathf.Sin(progress * Mathf.PI);
                        baseX = facing * (0.44f + lift * 0.14f);
                        baseY = 0.70f + lift * 0.24f;
                        zRot = facing >= 0 ? Mathf.Lerp(8f, -26f, lift) : Mathf.Lerp(-8f, 26f, lift);
                        scale = Vector3.one * (0.92f + lift * 0.12f);
                        break;
                    }
                }
            }
            else
            {
                // Subtle idle hand breathing bob
                float bob = Mathf.Sin(Time.time * 3.4f) * 0.025f;
                baseY += bob;
            }

            heldItemRenderer.transform.localPosition = new Vector3(baseX, baseY, 0f);
            heldItemRenderer.transform.localRotation = Quaternion.Euler(0f, 0f, zRot);
            heldItemRenderer.transform.localScale = scale;
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (_cooldownTimer > 0f) _cooldownTimer -= dt;
            if (_emptyFeedbackCooldown > 0f) _emptyFeedbackCooldown -= dt;
            if (_comboResetTimer > 0f)
            {
                _comboResetTimer -= dt;
                if (_comboResetTimer <= 0f) _comboStep = 0;
            }

            if (_slashTimer > 0f)
            {
                _slashTimer -= dt;
                if (_slashTimer <= 0f)
                {
                    if (slashVisual != null) slashVisual.enabled = false;
                }
                else if (slashVisual != null && slashFrames != null && slashFrames.Length > 0)
                {
                    float norm = 1f - Mathf.Clamp01(_slashTimer / Mathf.Max(0.01f, slashVisualDuration));
                    int frameIdx = Mathf.Clamp(Mathf.FloorToInt(norm * slashFrames.Length), 0, slashFrames.Length - 1);
                    if (slashFrames[frameIdx] != null) slashVisual.sprite = slashFrames[frameIdx];
                }
            }

            if (_swingAnimTimer > 0f)
            {
                _swingAnimTimer -= dt;
            }

            RefreshHeldItemVisual();
            UpdateHeldItemTransform();

            if (CoopRuntimeBridge.IsLocalInputPaused || _stats == null || !_stats.IsAlive)
            {
                _wasAttackHeld = false;
                _attackHoldDuration = 0f;
                return;
            }

            bool held = _controller != null && _controller.IsAttackInputHeld;
            bool chargedRelease = !held && _wasAttackHeld && _attackHoldDuration >= ChargedAttackHoldThreshold;
            _wasAttackHeld = held;
            _attackHoldDuration = held ? _attackHoldDuration + dt : 0f;
            if (chargedRelease)
            {
                ExecuteChargedAttack();
                return;
            }

            if (_cooldownTimer > 0f) return;
            if (held)
            {
                TryPerformAttack();
            }
            else if (IsAutoAttackEnabled)
            {
                ItemDataSO handItem = GetActivePrimaryHandItem();
                HotbarActionKind kind = ClassifyHotbarItem(handItem);
                if (kind == HotbarActionKind.Weapon && handItem.weaponAttackType == WeaponAttackType.HealingStaff) return;
                if ((kind == HotbarActionKind.Weapon || kind == HotbarActionKind.Tool) && HasLivingTargetInRange(handItem))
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

            int facing = _controller != null ? _controller.FacingDirection : 1;

            // 4. Ranged Bow, Magic Staff & Healing Staff (v0.7.2)
            if (actionKind == HotbarActionKind.Weapon && handItem != null && handItem.weaponAttackType != WeaponAttackType.Melee)
            {
                if (handItem.weaponAttackType == WeaponAttackType.HealingStaff)
                {
                    return PerformHealingStaffCast(handItem, facing);
                }
                return PerformRangedOrMagicAttack(handItem, facing);
            }

            // 5. Melee Weapon or Tool (Pickaxe / Axe) -> Perform swing & hitbox!
            LastActionKind = actionKind;
            LastWeaponAttackType = WeaponAttackType.Melee;
            _cooldownTimer = AttackCooldown;
            LastAttackTimestamp = Time.time;
            _swingStyle = actionKind == HotbarActionKind.Tool ? SwingAnimStyle.ToolChop : SwingAnimStyle.SwordArc;
            _swingAnimDuration = Mathf.Clamp(AttackCooldown * 0.58f, 0.16f, 0.25f);
            _swingAnimTimer = _swingAnimDuration;

            ShowSlashVisual(facing, handItem, actionKind);
            ExecuteHitbox(facing, handItem, actionKind);
            return true;
        }

        private bool PerformRangedOrMagicAttack(ItemDataSO handItem, int facing, bool charged = false)
        {
            bool isMagic = handItem.weaponAttackType == WeaponAttackType.MagicStaff;
            int mpCost = Mathf.Max(0, handItem.manaCost);
            if (mpCost > 0 && !_stats.TrySpendMana(mpCost))
            {
                if (_emptyFeedbackCooldown <= 0f)
                {
                    _emptyFeedbackCooldown = 1.1f;
                    EventBus.Publish(new FloatingWorldNoticeEvent(
                        transform.position + new Vector3(0f, 1.6f, 0f),
                        $"MP insuficiente ({mpCost} MP)",
                        new Color(0.45f, 0.78f, 1f, 1f)));
                }
                return false;
            }

            LastActionKind = HotbarActionKind.Weapon;
            LastWeaponAttackType = handItem.weaponAttackType;
            _cooldownTimer = AttackCooldown;
            LastAttackTimestamp = Time.time;
            _swingStyle = isMagic ? SwingAnimStyle.StaffCast : SwingAnimStyle.BowRecoil;
            _swingAnimDuration = Mathf.Clamp(AttackCooldown * 0.52f, 0.15f, 0.24f);
            _swingAnimTimer = _swingAnimDuration;

            Vector3 spawnOrigin = transform.position + new Vector3(facing * 0.68f, 0.74f, 0f);
            Vector2 shootDir = new(facing, isMagic ? 0f : 0.06f);
            float speed = handItem.projectileSpeed > 0.5f ? handItem.projectileSpeed : (isMagic ? 11.5f : 15.5f);
            ProjectileVisualType pType = handItem.projectileType != ProjectileVisualType.None
                ? handItem.projectileType
                : (isMagic ? ProjectileVisualType.ArcaneOrb : ProjectileVisualType.Arrow);
            int rawAtk = ComputeHitDamageForTarget(handItem, HotbarActionKind.Weapon, DamageTargetType.Enemy);

            float knockback = EffectiveKnockback;
            if (charged)
            {
                rawAtk = Mathf.RoundToInt(rawAtk * 1.75f);
                knockback *= 1.5f;
                _cooldownTimer *= 1.1f;
            }

            LastFiredProjectile = PlayerProjectile.SpawnPooled(
                spawnOrigin,
                shootDir,
                speed,
                rawAtk,
                knockback,
                pType,
                targetLayers,
                gameObject,
                handItem.inflictsBurn,
                handItem.inflictsFreeze,
                visualOnly: false, element: ResolveItemElement(handItem));

            // Muzzle / Staff Tip luminous flash
            PlayerProjectile.GetBurstColors(pType, out Color c1, out Color c2);
            PixelBurstVfx.Spawn(spawnOrigin, c1, c2, isMagic ? 8 : 4, isMagic ? 3.2f : 2.2f, 1f, 0.24f, isMagic ? 0.46f : 0.34f);
            AudioManager.Instance?.PlaySFX(isMagic ? SfxId.ComboSuccess : SfxId.Hit, isMagic ? 0.85f : 0.72f);

            if (CoopRuntimeBridge.IsCoopSessionActive)
            {
                CoopRuntimeBridge.OnCoopBroadcastPlayerProjectile?.Invoke(
                    spawnOrigin,
                    shootDir,
                    (int)pType,
                    speed,
                    rawAtk,
                    knockback,
                    handItem.inflictsBurn,
                    handItem.inflictsFreeze,
                    SceneManager.GetActiveScene().name);
            }

            return true;
        }

        private bool PerformHealingStaffCast(ItemDataSO handItem, int facing)
        {
            int mpCost = Mathf.Max(0, handItem.manaCost);
            if (mpCost > 0 && !_stats.TrySpendMana(mpCost))
            {
                if (_emptyFeedbackCooldown <= 0f)
                {
                    _emptyFeedbackCooldown = 1.1f;
                    EventBus.Publish(new FloatingWorldNoticeEvent(
                        transform.position + new Vector3(0f, 1.6f, 0f),
                        $"MP insuficiente ({mpCost} MP)",
                        new Color(0.45f, 0.78f, 1f, 1f)));
                }
                return false;
            }

            LastActionKind = HotbarActionKind.Weapon;
            LastWeaponAttackType = WeaponAttackType.HealingStaff;
            _cooldownTimer = Mathf.Max(0.65f, AttackCooldown);
            LastAttackTimestamp = Time.time;
            _swingStyle = SwingAnimStyle.StaffCast;
            _swingAnimDuration = 0.26f;
            _swingAnimTimer = _swingAnimDuration;

            int healVal = Mathf.Max(15, handItem.healAmount);
            int hpBefore = _stats.CurrentHP;
            CastHealingWave(_stats, healVal, HealingStaffCoopRadius);
            LastHealedAmount = _stats.CurrentHP - hpBefore;

            AudioManager.Instance?.PlaySFX(SfxId.ComboSuccess, 0.92f);

            string notice = LastHealedAmount > 0 ? $"+{LastHealedAmount} HP (Aura Curativa)" : "Aura Curativa";
            EventBus.Publish(new FloatingWorldNoticeEvent(
                transform.position + new Vector3(0f, 1.65f, 0f),
                notice,
                new Color(0.42f, 1f, 0.58f, 1f)));

            return true;
        }

        internal static void CastHealingWave(PlayerStats stats, int amount, float radius)
        {
            stats.Heal(amount);
            Vector3 origin = stats.transform.position;
            HealingWaveVfx.Spawn(origin, radius * 0.72f);
            if (!CoopRuntimeBridge.IsCoopSessionActive) return;
            string name = GameManager.Instance?.CurrentSaveData?.heroName;
            CoopRuntimeBridge.OnCoopBroadcastHealingWave?.Invoke(origin, amount, radius,
                string.IsNullOrWhiteSpace(name) ? "Sanador" : name, SceneManager.GetActiveScene().name);
        }

        private bool HasLivingTargetInRange(ItemDataSO handItem)
        {
            int facing = _controller != null ? _controller.FacingDirection : 1;
            bool isRanged = handItem != null && handItem.category == ItemCategory.Weapon &&
                            (handItem.weaponAttackType == WeaponAttackType.RangedBow || handItem.weaponAttackType == WeaponAttackType.MagicStaff);
            if (isRanged)
            {
                Vector2 boxOrigin = (Vector2)transform.position + new Vector2(facing * 4.5f, attackOffsetY);
                ContactFilter2D filter = default;
                filter.useLayerMask = targetLayers.value != 0;
                filter.layerMask = targetLayers;
                filter.useTriggers = true;
                int count = Physics2D.OverlapBox(boxOrigin, new Vector2(9.0f, 2.2f), 0f, filter, _hitBuffer);
                for (int i = 0; i < count; i++)
                {
                    Collider2D col = _hitBuffer[i];
                    if (col == null) continue;
                    IDamageable d = col.GetComponentInParent<IDamageable>();
                    if (d != null && d.IsAlive && d.TargetType == DamageTargetType.Enemy) return true;
                }
                return false;
            }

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
                return Mathf.Max(1, _stats.Attack + Mathf.Max(0, handItem.bonusATK));
            }

            if (actionKind == HotbarActionKind.Tool)
            {
                if (targetType == DamageTargetType.ResourceNode)
                {
                    return Mathf.Max(4, _stats.Attack + Mathf.Max(0, handItem.bonusATK));
                }
                int toolRaw = Mathf.Max(2, Mathf.RoundToInt(Mathf.Max(4, handItem.bonusATK) * 0.5f));
                return toolRaw;
            }

            return 0;
        }

        public void SetBlocking(bool active)
        {
            ItemDataSO handItem = GetActivePrimaryHandItem();
            bool canBlock = handItem == null || handItem.category != ItemCategory.Weapon || handItem.weaponAttackType == WeaponAttackType.Melee;
            _isBlocking = active && canBlock && _stats != null && _stats.IsAlive;
            if (_stats != null)
            {
                _stats.SetBlocking(_isBlocking);
                if (_isBlocking) _stats.TriggerParryWindow(0.25f);
            }
        }

        public bool ExecuteChargedAttack()
        {
            if (CoopRuntimeBridge.IsLocalInputPaused || _stats == null || !_stats.IsAlive) return false;
            ItemDataSO handItem = GetActivePrimaryHandItem();
            HotbarActionKind actionKind = ClassifyHotbarItem(handItem);
            if (actionKind != HotbarActionKind.Weapon && actionKind != HotbarActionKind.Tool) return false;

            int facing = _controller != null ? _controller.FacingDirection : 1;
            if (actionKind == HotbarActionKind.Weapon && handItem.weaponAttackType != WeaponAttackType.Melee)
            {
                return handItem.weaponAttackType == WeaponAttackType.HealingStaff
                    ? PerformHealingStaffCast(handItem, facing)
                    : PerformRangedOrMagicAttack(handItem, facing, charged: true);
            }

            LastActionKind = actionKind;
            LastWeaponAttackType = WeaponAttackType.Melee;
            LastAttackTimestamp = Time.time;
            ShowSlashVisual(facing, handItem, actionKind);
            ExecuteHitbox(facing, handItem, actionKind, multiplierOverride: 1.75f, knockbackMultiplier: 1.5f);
            _cooldownTimer = AttackCooldown * 1.1f;
            if (Application.isPlaying)
            {
                GameFeelManager.Instance?.TriggerHitStop(0.03f);
                EventBus.Publish(new FloatingWorldNoticeEvent(transform.position + new Vector3(0f, 1.5f, 0f), "¡Golpe Cargado!", new Color(1f, 0.85f, 0.35f, 1f)));
            }
            return true;
        }

        public static ElementType ResolveItemElement(ItemDataSO item)
        {
            if (item == null) return ElementType.Physical;
            if (item.inflictsBurn || item.projectileType == ProjectileVisualType.Fireball) return ElementType.Fire;
            if (item.inflictsFreeze || item.projectileType == ProjectileVisualType.FrostShard) return ElementType.Ice;
            if (item.projectileType == ProjectileVisualType.ArcaneOrb) return ElementType.Lightning;
            return ElementType.Physical;
        }

        private void ExecuteHitbox(
            int facing,
            ItemDataSO handItem,
            HotbarActionKind actionKind,
            float multiplierOverride = -1f,
            float knockbackMultiplier = 1f)
        {
            int hitCount = QueryHitbox(facing);
            _damagedThisSwing.Clear();

            float comboMult = 1f;
            if (multiplierOverride > 0f)
            {
                comboMult = multiplierOverride;
            }
            else if (actionKind == HotbarActionKind.Weapon)
            {
                comboMult = _comboStep switch
                {
                    1 => 1.12f,
                    2 => 1.35f,
                    _ => 1.0f
                };
                if (_controller != null && !_controller.IsGrounded)
                {
                    comboMult *= (_body != null && _body.linearVelocity.y < -1.5f) ? 1.45f : 1.15f;
                }
                _comboStep = (_comboStep + 1) % 3;
                _comboResetTimer = 0.85f;
            }

            float finalKb = EffectiveKnockback * knockbackMultiplier * (_comboStep == 0 && actionKind == HotbarActionKind.Weapon ? 1.2f : 1f);
            ElementType elem = ResolveItemElement(handItem);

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
                    skillMultiplier * comboMult,
                    facing,
                    finalKb,
                    gameObject,
                    activeToolType,
                    activeToolTier,
                    elem);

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
                    PixelBurstVfx.Spawn(hitPos, new Color(1f, 0.92f, 0.42f, 1f), Color.white, 9, 4.8f, 11f, 0.30f, 0.48f);
                }
                else
                {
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
                ItemRarity.Legendary => new Color(1f, 0.74f, 0.20f, 0.95f),
                ItemRarity.Mythic => new Color(1f, 0.32f, 0.64f, 0.95f),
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
            float scale = actionKind == HotbarActionKind.Weapon ? 1.28f : 0.88f;
            slashTransform.localScale = new Vector3(scale, scale, 1f);
            slashVisual.color = actionKind == HotbarActionKind.Weapon
                ? ResolveWeaponSlashColor(handItem)
                : new Color(0.92f, 0.96f, 1f, 0.65f);
            slashVisual.flipX = facing < 0;
            if (slashFrames != null && slashFrames.Length > 0 && slashFrames[0] != null)
            {
                slashVisual.sprite = slashFrames[0];
            }
            slashVisual.enabled = true;
            _slashTimer = slashVisualDuration;
        }
    }
}
