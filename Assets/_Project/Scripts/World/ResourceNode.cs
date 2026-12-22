using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using UnityEngine;

namespace PixelFrontier.World
{
    public sealed class ResourceNode : MonoBehaviour, IDamageable
    {
        [Header("Node Settings")]
        [SerializeField] private string nodeName = "Tree";
        [SerializeField] private int maxHP = 25;
        [SerializeField] private int defense = 0;
        [SerializeField] private float popupHeightOffset = 1.4f;

        [Header("Tool Tier Gating (v0.7.0)")]
        [SerializeField] private ToolType requiredToolType = ToolType.Any;
        [SerializeField] [Range(0, 5)] private int requiredToolTier = 0;

        [Header("Visuals & Drops")]
        [SerializeField] private SpriteRenderer spriteRenderer;
        [SerializeField] private Material whiteFlashMaterial;
        [SerializeField] private WorldHealthBar healthBar;
        [SerializeField] private GameObject pickupPrefab;
        [SerializeField] private int minDrops = 2;
        [SerializeField] private int maxDrops = 3;

        private ItemDataSO _seam;
        public void ConfigureSeam(ItemDataSO material)
        {
            _seam = material;
            // A special seam inherits the same pickaxe requirement as the local ore.
            if (material != null) nodeName = material.displayName;
        }

        private int _currentHP;
        private bool _hasAwoken;
        private int _coopNodeIndex = -1;
        private float _shakeTimer;
        private float _flashTimer;
        private Vector3 _baseLocalPosition;
        private Color _originalColor = Color.white;
        private Material _originalMaterial;

        public bool IsAlive => (!_hasAwoken && maxHP > 0) || _currentHP > 0;
        public int CurrentHP => _currentHP;
        public int MaxHP => maxHP;
        public int Defense => defense;
        public float KnockbackResist => 1f;
        public DamageTargetType TargetType => DamageTargetType.ResourceNode;
        public Vector3 HitPopupPosition => transform.position + new Vector3(0f, popupHeightOffset, 0f);
        public string NodeName => nodeName;
        public ToolType RequiredToolType => requiredToolType;
        public int RequiredToolTier => requiredToolTier;

        public void ConfigureToolRequirement(ToolType toolType, int toolTier, int overrideMaxHp = -1)
        {
            requiredToolType = toolType;
            requiredToolTier = Mathf.Clamp(toolTier, 0, 5);
            if (overrideMaxHp > 0)
            {
                maxHP = overrideMaxHp;
                _currentHP = maxHP;
            }
            else if (_currentHP <= 0)
            {
                _currentHP = maxHP;
            }
            EntityRegistry.RegisterResourceNode(this);
        }

        public bool CanHarvestWith(ToolType attackerToolType, int attackerToolTier, out string failMessage)
        {
            failMessage = string.Empty;
            if (requiredToolTier <= 0)
            {
                return true;
            }

            bool wrongType = requiredToolType != ToolType.Any && attackerToolType != requiredToolType;
            bool lowTier = attackerToolTier < requiredToolTier;

            if (wrongType || lowTier)
            {
                failMessage = $"Necesitas {PixelFrontier.Inventory.ItemDataSO.FormatRequiredToolName(requiredToolType, requiredToolTier)}";
                return false;
            }

            return true;
        }

        private void Awake()
        {
            _hasAwoken = true;
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            }
            if (spriteRenderer != null)
            {
                _baseLocalPosition = spriteRenderer.transform.localPosition;
                _originalColor = spriteRenderer.color;
                _originalMaterial = spriteRenderer.sharedMaterial;
            }

            _currentHP = maxHP;
            healthBar?.SetHealth(_currentHP, maxHP);
        }

        private void OnEnable()
        {
            _coopNodeIndex = CoopCombatRegistry.RegisterResourceNode(this);
            EntityRegistry.RegisterResourceNode(this);
        }

        private void OnDisable()
        {
            EntityRegistry.UnregisterResourceNode(this);
            CoopCombatRegistry.UnregisterResourceNode(_coopNodeIndex);
            _coopNodeIndex = -1;
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (_shakeTimer > 0f)
            {
                _shakeTimer -= dt;
                if (spriteRenderer != null)
                {
                    if (_shakeTimer > 0f)
                    {
                        float offset = Mathf.Sin(_shakeTimer * 55f) * 0.08f;
                        spriteRenderer.transform.localPosition = _baseLocalPosition + new Vector3(offset, 0f, 0f);
                    }
                    else
                    {
                        spriteRenderer.transform.localPosition = _baseLocalPosition;
                    }
                }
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

        public DamageResult TakeDamage(in DamageInfo damageInfo)
        {
            if (!IsAlive)
            {
                return new DamageResult(0, false, false);
            }

            if (!CanHarvestWith(damageInfo.AttackerToolType, damageInfo.AttackerToolTier, out string failMsg))
            {
                _shakeTimer = 0.12f;
                EventBus.Publish(new FloatingWorldNoticeEvent(HitPopupPosition, failMsg, new Color(1f, 0.72f, 0.24f, 1f)));
                EventBus.Publish(new CoopToastMessageEvent(failMsg));
                return new DamageResult(0, false, false);
            }

            int tierAdvantage = Mathf.Max(0, damageInfo.AttackerToolTier - Mathf.Max(1, requiredToolTier));
            float efficiencyMult = damageInfo.SkillMultiplier * (1f + tierAdvantage * 0.65f);

            if (CoopRuntimeBridge.IsCoopSessionActive &&
                CoopRuntimeBridge.OnCoopRequestDamageResourceNode != null &&
                _coopNodeIndex >= 0)
            {
                CoopRuntimeBridge.OnCoopRequestDamageResourceNode(
                    _coopNodeIndex,
                    damageInfo.RawAttackerAtk,
                    efficiencyMult);
                return new DamageResult(1, false, false);
            }

            var scaledInfo = new DamageInfo(
                damageInfo.RawAttackerAtk,
                efficiencyMult,
                damageInfo.HitDirection,
                damageInfo.KnockbackForce,
                damageInfo.Attacker,
                damageInfo.AttackerToolType,
                damageInfo.AttackerToolTier);
            return ApplyAuthoritativeDamage(in scaledInfo);
        }

        public DamageResult ApplyAuthoritativeDamage(in DamageInfo damageInfo)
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
            PlayHitVisuals();

            bool killed = _currentHP <= 0;
            if (killed)
            {
                HarvestAndDisable(spawnLocalDrops: true);
            }

            return new DamageResult(calc.Damage, calc.IsCritical, killed);
        }

        public void ApplyNetworkDamageSnapshot(
            int newHp,
            int scaledMaxHp,
            int damageAmount,
            bool isCritical,
            bool harvested,
            bool spawnLocalDrops = true)
        {
            int effectiveMax = scaledMaxHp > 0 ? scaledMaxHp : maxHP;
            _currentHP = Mathf.Clamp(newHp, 0, effectiveMax);
            healthBar?.SetHealth(_currentHP, effectiveMax);

            if (damageAmount > 0)
            {
                EventBus.Publish(new DamageDealtEvent(HitPopupPosition, damageAmount, isCritical, false));
                PlayHitVisuals();
            }

            if (harvested || _currentHP <= 0)
            {
                HarvestAndDisable(spawnLocalDrops);
            }
        }

        private void PlayHitVisuals()
        {
            _shakeTimer = 0.16f;
            if (spriteRenderer != null)
            {
                if (whiteFlashMaterial != null) spriteRenderer.sharedMaterial = whiteFlashMaterial;
                spriteRenderer.color = whiteFlashMaterial != null ? Color.white : new Color(1f, 0.88f, 0.65f, 1f);
                _flashTimer = 0.085f;
            }
            PixelBurstSpawner.Instance?.SpawnResourceHit(HitPopupPosition, nodeName);
        }

        private void HarvestAndDisable(bool spawnLocalDrops)
        {
            if (!gameObject.activeSelf) return;
            if (spawnLocalDrops && _seam != null) AdventureSession.GrantMaterial(_seam, 2, transform.position);
            string dropItemId = string.Empty;
            if (pickupPrefab != null)
            {
                if (pickupPrefab.TryGetComponent(out PickupItem template))
                {
                    dropItemId = template.ItemId;
                }

                if (spawnLocalDrops && ObjectPool.Instance != null)
                {
                    int dropCount = Random.Range(minDrops, maxDrops + 1);
                    for (int i = 0; i < dropCount; i++)
                    {
                        Vector3 spawnPos = transform.position + new Vector3(Random.Range(-0.35f, 0.35f), 0.7f, 0f);
                        GameObject drop = ObjectPool.Instance.Spawn(pickupPrefab, spawnPos, Quaternion.identity);
                        if (drop != null && drop.TryGetComponent(out PickupItem pickup))
                        {
                            pickup.Launch(new Vector2(Random.Range(-2.4f, 2.4f), Random.Range(3.4f, 5.2f)));
                        }
                    }
                }
            }

            if (spawnLocalDrops)
            {
                // Provide fuel alongside smeltable ores, independent of the random chest pool.
                if (AdventureSession.Current != null && (dropItemId == "copper_ore" || dropItemId == "iron_ore"))
                {
                    var coal = InventoryManager.Instance?.ItemDatabase?.GetItemById("coal");
                    if (coal != null) PickupItem.SpawnDynamicDrop(coal, 1, transform.position + Vector3.up * .65f,
                        new Vector2(.9f, 3.5f), false);
                }
                EventBus.Publish(new ResourceHarvestedEvent(nodeName, dropItemId));
            }
            gameObject.SetActive(false);
            if (!Application.isPlaying) EntityRegistry.UnregisterResourceNode(this);
        }
    }
}
