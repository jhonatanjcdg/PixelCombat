using System;
using PixelFrontier.Core;
using PixelFrontier.Player;
using PixelFrontier.World;
using UnityEngine;

namespace PixelFrontier.Combat
{
    /// <summary>
    /// Shared damageable combat base for enemies and bosses (HP, Co-op & zone scaling,
    /// elemental Burn/Freeze, hit flash, knockback, health bar, and NGO authoritative damage routing).
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D))]
    public abstract class CombatEntityBase : MonoBehaviour, IDamageable
    {
        [Header("Stats")]
        [SerializeField] protected int maxHP = 30;
        [SerializeField] protected int defense = 1;
        [SerializeField] protected int attackDamage = 12;
        [SerializeField] protected float knockbackForce = 4.0f;
        [SerializeField] protected float knockbackResist = 0.1f;

        [Header("Visuals & Drops")]
        [SerializeField] protected EnemyDataSO enemyData;
        [SerializeField] protected string enemyId = "slime";
        [SerializeField] protected ElementType innateElement = ElementType.Physical;
        [SerializeField] protected SpriteRenderer spriteRenderer;
        [SerializeField] protected Material whiteFlashMaterial;
        [SerializeField] protected WorldHealthBar healthBar;

        protected Rigidbody2D _rb;
        protected int _currentHP;
        protected int _scaledMaxHP;
        protected int _coopEntityKey;
        protected float _flashTimer;
        protected Color _originalColor = Color.white;
        protected Material _originalMaterial;
        protected EnemyVisualAnimator _visualAnimator;
        protected bool _isCoopClientPuppet;
        protected bool _isDeadProcessed;
        protected float _burnTimer;
        protected float _burnTickTimer;
        protected float _freezeTimer;
        private float _poisonTimer;
        protected float _zoneHpMultiplier = 1f;
        protected float _zoneAtkMultiplier = 1f;

        public bool IsBurning => _burnTimer > 0f;
        public bool IsFrozen => _freezeTimer > 0f;
        public bool IsPoisoned => _poisonTimer > 0f;
        public ElementalReactionType LastReaction { get; private set; }

        public Func<int, float, float, float, int, bool> DirectNetworkDamageHandler { get; set; }
        public Action<int, bool, bool> OnHostAuthoritativeHitApplied { get; set; }

        public bool IsAlive => _currentHP > 0 && !_isDeadProcessed;
        public int CurrentHP => _currentHP;
        public int EffectiveMaxHP => _scaledMaxHP > 0 ? _scaledMaxHP : maxHP;
        public int CoopEntityKey => _coopEntityKey;
        public void SetCoopEntityKeyForTests(int key) => _coopEntityKey = key;
        public string EnemyId => enemyData != null && !string.IsNullOrEmpty(enemyData.enemyId) ? enemyData.enemyId : enemyId;
        public EnemyDataSO EnemyData => enemyData;

        protected ExplorationEnemyBalance DungeonBalance =>
            WorldSelectionState.ForScene(gameObject.scene.name)?.GetExplorationBalance(enemyData);

        public void BindEnemyData(EnemyDataSO data)
        {
            enemyData = data;
            if (data == null) return;
            if (!string.IsNullOrEmpty(data.enemyId)) enemyId = data.enemyId;
            var balance = DungeonBalance;
            maxHP = Mathf.Max(1, balance?.maxHP ?? data.maxHP);
            defense = Mathf.Max(0, balance?.defense ?? data.defense);
            attackDamage = Mathf.Max(1, balance?.attackDamage ?? data.attackDamage);
            ApplyEnemyData(data);

            // Spawners can bind after Awake. Preserve the HP fraction and existing zone scaling.
            if (_scaledMaxHP > 0)
            {
                float fraction = (float)_currentHP / _scaledMaxHP;
                _scaledMaxHP = Mathf.Max(1, Mathf.RoundToInt(CoopDifficultyScaler.ScaleMaxHPForCurrentSession(maxHP) * _zoneHpMultiplier));
                if (IsAlive) _currentHP = Mathf.Max(1, Mathf.RoundToInt(_scaledMaxHP * fraction));
                healthBar?.SetHealth(_currentHP, _scaledMaxHP);
            }
        }

        protected abstract void ApplyEnemyData(EnemyDataSO data);

        public bool FacingLeft => spriteRenderer != null && spriteRenderer.flipX;
        public int Defense => defense;
        public float KnockbackResist => knockbackResist;
        public DamageTargetType TargetType => DamageTargetType.Enemy;
        public abstract Vector3 HitPopupPosition { get; }

        protected int EffectiveAttackDamage => Mathf.Max(1, Mathf.RoundToInt(attackDamage * _zoneAtkMultiplier));

        protected virtual void InitializeCombatBase()
        {
            BindEnemyData(enemyData);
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

            _scaledMaxHP = Mathf.Max(1, Mathf.RoundToInt(CoopDifficultyScaler.ScaleMaxHPForCurrentSession(maxHP) * _zoneHpMultiplier));
            _currentHP = _scaledMaxHP;
            healthBar?.SetHealth(_currentHP, _scaledMaxHP);
        }

        protected void HandleCoopDifficultyChanged(CoopDifficultyScaleChangedEvent evt)
        {
            ApplyCoopDifficultyScale(evt.ActivePlayerCount);
        }

        public void ApplyZoneDifficultyMultiplier(int zoneIndex)
        {
            int z = Mathf.Max(0, zoneIndex);
            _zoneHpMultiplier = z switch
            {
                0 => 1.0f,
                1 => 1.18f,
                2 => 1.38f,
                _ => 1.60f
            };
            // Keep guardian hits below the boss's heavy attacks even in the last branch.
            _zoneAtkMultiplier = 1f + Mathf.Min(z, 3) * (DungeonBalance != null ? .07f : .12f);

            int newMax = Mathf.Max(1, Mathf.RoundToInt(CoopDifficultyScaler.ScaleMaxHPForCurrentSession(maxHP) * _zoneHpMultiplier));
            if (_scaledMaxHP <= 0)
            {
                _scaledMaxHP = newMax;
                _currentHP = newMax;
            }
            else if (newMax != _scaledMaxHP)
            {
                float ratio = Mathf.Clamp01((float)_currentHP / _scaledMaxHP);
                _scaledMaxHP = newMax;
                if (IsAlive) _currentHP = Mathf.Max(1, Mathf.RoundToInt(_scaledMaxHP * ratio));
            }
            healthBar?.SetHealth(_currentHP, _scaledMaxHP);
        }

        public void ApplyEliteModifiers(float hpMult, float atkMult, Color? tint = null, float scaleMult = 1f)
        {
            float clampedHp = Mathf.Max(1f, hpMult);
            float clampedAtk = Mathf.Max(1f, atkMult);
            _zoneHpMultiplier *= clampedHp;
            _zoneAtkMultiplier *= clampedAtk;

            int newMax = Mathf.Max(1, Mathf.RoundToInt(CoopDifficultyScaler.ScaleMaxHPForCurrentSession(maxHP) * _zoneHpMultiplier));
            _scaledMaxHP = newMax;
            _currentHP = newMax;
            healthBar?.SetHealth(_currentHP, _scaledMaxHP);

            if (scaleMult > 1.01f)
            {
                transform.localScale = new Vector3(scaleMult, scaleMult, 1f);
            }
            if (tint.HasValue && spriteRenderer != null)
            {
                _originalColor = tint.Value;
                spriteRenderer.color = tint.Value;
            }
        }

        public virtual void ApplyCoopDifficultyScale(int playerCount)
        {
            int newMax = Mathf.Max(1, Mathf.RoundToInt(CoopDifficultyScaler.ScaleMaxHP(maxHP, playerCount) * _zoneHpMultiplier));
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
            OnHealthChanged();
        }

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

        protected void TickCombatBaseTimers(float dt, float burnPercentPerTick, int minBurnDamage, bool suppressTintOverride = false)
        {
            if (_poisonTimer > 0f) _poisonTimer -= dt;
            if (_flashTimer > 0f)
            {
                _flashTimer -= dt;
                if (_flashTimer <= 0f && spriteRenderer != null)
                {
                    if (_originalMaterial != null) spriteRenderer.sharedMaterial = _originalMaterial;
                    if (!suppressTintOverride) spriteRenderer.color = ResolveElementalTint();
                }
            }
            else if (!suppressTintOverride && spriteRenderer != null && (_burnTimer > 0f || _freezeTimer > 0f))
            {
                spriteRenderer.color = ResolveElementalTint();
            }

            if (_freezeTimer > 0f)
            {
                _freezeTimer -= dt;
                if (_freezeTimer <= 0f && _flashTimer <= 0f && !suppressTintOverride && spriteRenderer != null)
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
                    int burnDmg = Mathf.Max(minBurnDamage, Mathf.RoundToInt(EffectiveMaxHP * burnPercentPerTick));
                    _currentHP = Mathf.Max(0, _currentHP - burnDmg);
                    healthBar?.SetHealth(_currentHP, EffectiveMaxHP);
                    OnHealthChanged();
                    EventBus.Publish(new DamageDealtEvent(HitPopupPosition, burnDmg, false, false));
                    if (VFXManager.Instance != null)
                    {
                        VFXManager.Instance.SpawnBurst(HitPopupPosition, new Color(1f, 0.48f, 0.12f, 1f), new Color(1f, 0.88f, 0.25f, 1f), 5, 2.4f, -1.2f, 0.28f, 0.42f);
                    }
                    else
                    {
                        PixelBurstVfx.Spawn(HitPopupPosition, new Color(1f, 0.48f, 0.12f, 1f), new Color(1f, 0.88f, 0.25f, 1f), 5, 2.4f, -1.2f, 0.28f, 0.42f);
                    }
                    if (_currentHP <= 0) OnEntityDie();
                }
                if (_burnTimer <= 0f && _flashTimer <= 0f && !suppressTintOverride && spriteRenderer != null)
                {
                    spriteRenderer.color = ResolveElementalTint();
                }
            }
        }

        protected virtual Color ResolveElementalTint()
        {
            if (_freezeTimer > 0f) return new Color(0.55f, 0.88f, 1f, 1f);
            if (_burnTimer > 0f) return new Color(1f, 0.64f, 0.42f, 1f);
            return _originalColor;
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
            OnHealthChanged();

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

            if (_isCoopClientPuppet || CoopRuntimeBridge.IsCoopClient)
            {
                if (DirectNetworkDamageHandler != null)
                {
                    DirectNetworkDamageHandler(
                        damageInfo.RawAttackerAtk,
                        damageInfo.SkillMultiplier,
                        damageInfo.HitDirection,
                        damageInfo.KnockbackForce,
                        (int)damageInfo.Element);
                    return new DamageResult(1, false, false);
                }

                if (_coopEntityKey != 0 && CoopRuntimeBridge.OnClientRequestEnemyDamage != null)
                {
                    CoopRuntimeBridge.OnClientRequestEnemyDamage(
                        _coopEntityKey,
                        damageInfo.RawAttackerAtk,
                        damageInfo.SkillMultiplier,
                        damageInfo.HitDirection,
                        damageInfo.KnockbackForce,
                        (int)damageInfo.Element);
                    return new DamageResult(1, false, false);
                }
            }

            PlayerStats attacker = damageInfo.Attacker != null ? damageInfo.Attacker.GetComponent<PlayerStats>() : null;
            float critChance = DamageCalculator.BaseCritChance;
            float critMultiplier = DamageCalculator.CritMultiplier;
            if (attacker != null)
            {
                critChance += attacker.CritChanceBonus * 0.01f;
                critMultiplier += attacker.CritDamageBonus * 0.01f;
            }
            DamageCalculator.CalculationResult calc = DamageCalculator.Calculate(
                damageInfo.RawAttackerAtk, defense, damageInfo.SkillMultiplier, critChance, critMultiplier);

            int finalDmg = calc.Damage;
            if (this is BossAI && attacker != null)
                finalDmg = Mathf.RoundToInt(finalDmg * (1f + attacker.BossDamagePercent * 0.01f));

            LastReaction = ElementalReactionType.None;
            if (damageInfo.Element != ElementType.Physical)
            {
                LastReaction = ElementalSystem.EvaluateReaction(
                    damageInfo.Element,
                    _burnTimer > 0f,
                    _freezeTimer > 0f,
                    IsPoisoned,
                    out float reactionMult,
                    out string reactionLabel);
                finalDmg = DamageCalculator.ApplyElementalDamage(finalDmg, damageInfo.Element, innateElement, reactionMult);
                if (LastReaction != ElementalReactionType.None && Application.isPlaying)
                {
                    EventBus.Publish(new FloatingWorldNoticeEvent(HitPopupPosition, reactionLabel, new Color(1f, 0.85f, 0.35f, 1f)));
                }

                if (damageInfo.Element == ElementType.Poison) _poisonTimer = 4f;
                else if (damageInfo.Element == ElementType.Fire) ApplyElementalStatus(true, false, 4f);
                else if (damageInfo.Element == ElementType.Ice) ApplyElementalStatus(false, true, 4f);
            }

            int maxHealth = EffectiveMaxHP;
            int hpLost = Mathf.Min(_currentHP, finalDmg);
            _currentHP -= hpLost;
            if (attacker != null && attacker.LifeStealPercent > 0f)
                attacker.Heal(Mathf.RoundToInt(hpLost * attacker.LifeStealPercent * 0.01f));
            healthBar?.SetHealth(_currentHP, maxHealth);
            EventBus.Publish(new DamageDealtEvent(HitPopupPosition, finalDmg, calc.IsCritical, false));
            OnHealthChanged();
            OnAfterAuthoritativeDamage(in damageInfo);
            OnPlayHitFeedback();

            bool killed = _currentHP <= 0;
            if (OnHostAuthoritativeHitApplied != null)
            {
                OnHostAuthoritativeHitApplied.Invoke(finalDmg, calc.IsCritical, killed);
            }
            else if (CoopRuntimeBridge.IsCoopSessionActive && CoopRuntimeBridge.IsHost && _coopEntityKey != 0)
            {
                CoopRuntimeBridge.OnHostBroadcastEnemyDamage?.Invoke(
                    _coopEntityKey, _currentHP, maxHealth, finalDmg, calc.IsCritical, killed);
            }

            if (killed)
            {
                OnEntityDie();
            }

            return new DamageResult(finalDmg, calc.IsCritical, killed);
        }

        public void ApplyNetworkDamageSnapshot(int newHp, int scaledMaxHp, int damageAmount, bool isCritical, bool killed)
        {
            if (scaledMaxHp > 0) _scaledMaxHP = scaledMaxHp;
            _currentHP = Mathf.Clamp(newHp, 0, EffectiveMaxHP);
            healthBar?.SetHealth(_currentHP, EffectiveMaxHP);
            OnHealthChanged();

            if (damageAmount > 0)
            {
                EventBus.Publish(new DamageDealtEvent(HitPopupPosition, damageAmount, isCritical, false));
                OnPlayHitFeedback();
            }

            if (killed || _currentHP <= 0)
            {
                OnEntityDie();
            }
        }

        protected void PlayWhiteHitFlash(bool allowColorOverwrite = true)
        {
            if (spriteRenderer != null)
            {
                if (whiteFlashMaterial != null)
                {
                    spriteRenderer.sharedMaterial = whiteFlashMaterial;
                }
                if (allowColorOverwrite)
                {
                    spriteRenderer.color = whiteFlashMaterial != null ? Color.white : new Color(1f, 0.55f, 0.55f, 1f);
                }
                _flashTimer = 0.085f;
            }
            _visualAnimator?.TriggerHitPunch();
        }

        protected void HideDeadVisualsOnly()
        {
            if (_rb != null) _rb.linearVelocity = Vector2.zero;
            if (spriteRenderer != null) spriteRenderer.enabled = false;
            if (healthBar != null) healthBar.gameObject.SetActive(false);
            Collider2D[] cols = GetComponentsInChildren<Collider2D>();
            for (int i = 0; i < cols.Length; i++) cols[i].enabled = false;
        }

        protected void UpdateFacing(float dir)
        {
            if (spriteRenderer != null && Mathf.Abs(dir) > 0.01f)
            {
                spriteRenderer.flipX = dir < 0f;
            }
        }

        protected virtual void OnHealthChanged() { }
        protected virtual void OnAfterAuthoritativeDamage(in DamageInfo damageInfo) { }
        protected virtual void OnPlayHitFeedback() => PlayWhiteHitFlash(true);
        protected abstract void OnEntityDie();
    }
}
