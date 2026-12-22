using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Player;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PixelFrontier.World
{
    public enum TrapType
    {
        WoodWall = 0,
        SpikeTrap = 1,
        Torch = 2,
        StoneWall = 3,
        IronWall = 4,
        Door = 5,
        Barricade = 6,
        Platform = 7,
        Watchtower = 8,
        ArrowTurret = 9,
        MagicTurret = 10,
        FireTrap = 11,
        FrostTrap = 12,
        Campfire = 13,
        RepairStation = 14
    }

    public sealed class TrapBase : MonoBehaviour, IDamageable
    {
        public const int MaxStructureLevel = 3;

        [SerializeField] private TrapType trapType = TrapType.WoodWall;
        [SerializeField] private int maxHP = 60;
        [SerializeField] private int defense = 2;
        [SerializeField] private int spikeDamage = 8;
        [SerializeField] private float spikeTickInterval = 0.8f;
        [SerializeField] private Vector2 spikeBoxSize = new(1.1f, 0.6f);
        [SerializeField] private LayerMask enemyLayer;
        [SerializeField] private Light2D pointLight;
        [SerializeField] private WorldHealthBar healthBar;

        private int _currentHP;
        private int _level = 1;
        private int _structureId;
        private float _actionRange = 1.2f;
        private float _spikeTimer;
        private bool _isDoorOpen;
        private float _defenseMultiplier = 1f;
        private float _trapDamageMultiplier = 1f;
        private readonly Collider2D[] _hitBuffer = new Collider2D[8];

        public bool IsAlive => _currentHP > 0;
        public int CurrentHP => _currentHP;
        public int MaxHP => maxHP;
        public int Level => _level;
        public int StructureId => _structureId;
        public int ActionPower => Mathf.RoundToInt(spikeDamage * _trapDamageMultiplier);
        public float ActionRange => _actionRange;
        public bool IsDoorOpen => _isDoorOpen;
        public int Defense => Mathf.RoundToInt(defense * _defenseMultiplier);
        public float KnockbackResist => 1f;
        public DamageTargetType TargetType => DamageTargetType.ResourceNode;
        public Vector3 HitPopupPosition => transform.position + new Vector3(0f, 1.0f, 0f);
        public TrapType Kind => trapType;

        private void Awake()
        {
            if (maxHP <= 0) maxHP = SurvivalStructureCatalog.Get(trapType).BaseMaxHP;
            _currentHP = maxHP;
            healthBar?.SetHealth(_currentHP, maxHP);
            UpdateLightState();
            EntityRegistry.RegisterTrap(this);
        }

        private void OnEnable()
        {
            EntityRegistry.RegisterTrap(this);
        }

        private void OnDisable()
        {
            EntityRegistry.UnregisterTrap(this);
        }

        private void Update()
        {
            if (!IsAlive) return;
            TickBehavior(Time.deltaTime);
        }

        public void InitializeForTests(TrapType type, int hp, int dmg)
        {
            trapType = type;
            maxHP = hp;
            _currentHP = hp;
            spikeDamage = dmg;
            _level = 1;
            _defenseMultiplier = 1f;
            _trapDamageMultiplier = 1f;
            healthBar?.SetHealth(_currentHP, maxHP);
            UpdateLightState();
            EntityRegistry.RegisterTrap(this);
        }

        public static int ComputeMaxHpForLevel(TrapType type, int level)
        {
            int clampedLevel = Mathf.Clamp(level, 1, MaxStructureLevel);
            StructureDefinition def = SurvivalStructureCatalog.Get(type);
            float lvlScale = 1f + (clampedLevel - 1) * 0.30f;
            return Mathf.Max(1, Mathf.RoundToInt(def.BaseMaxHP * lvlScale));
        }

        public void ConfigureFromCatalog(TrapType type, int structureId = 0, int level = 1, int overrideHp = -1)
        {
            trapType = type;
            _structureId = structureId;
            _level = Mathf.Clamp(level, 1, MaxStructureLevel);

            StructureDefinition def = SurvivalStructureCatalog.Get(type);
            float lvlScale = 1f + (_level - 1) * 0.30f;
            maxHP = ComputeMaxHpForLevel(type, _level);
            defense = Mathf.RoundToInt(def.BaseDefense * lvlScale);
            spikeDamage = Mathf.RoundToInt(def.ActionPower * lvlScale);
            spikeTickInterval = def.ActionInterval > 0f ? def.ActionInterval : 0.8f;
            _actionRange = def.Range > 0f ? def.Range : 1.2f;
            _currentHP = overrideHp > 0 ? Mathf.Min(overrideHp, maxHP) : maxHP;

            healthBar?.SetHealth(_currentHP, maxHP);
            UpdateLightState();
            EntityRegistry.RegisterTrap(this);
        }

        public void ApplyDefenseMultiplier(float mult) => _defenseMultiplier = Mathf.Max(0.5f, mult);
        public void ApplyTrapDamageMultiplier(float mult) => _trapDamageMultiplier = Mathf.Max(0.5f, mult);

        public int Repair(int amount)
        {
            if (amount <= 0 || _currentHP <= 0 || _currentHP >= maxHP) return 0;
            int before = _currentHP;
            _currentHP = Mathf.Min(maxHP, _currentHP + amount);
            healthBar?.SetHealth(_currentHP, maxHP);
            return _currentHP - before;
        }

        public bool TryUpgrade()
        {
            if (_level >= MaxStructureLevel || !IsAlive) return false;
            float hpRatio = maxHP > 0 ? (float)_currentHP / maxHP : 1f;
            ConfigureFromCatalog(trapType, _structureId, _level + 1);
            _currentHP = Mathf.Clamp(Mathf.CeilToInt(maxHP * hpRatio), 1, maxHP);
            healthBar?.SetHealth(_currentHP, maxHP);
            return true;
        }

        public void ToggleDoor()
        {
            if (trapType != TrapType.Door) return;
            _isDoorOpen = !_isDoorOpen;
            if (TryGetComponent<Collider2D>(out var col))
            {
                col.isTrigger = _isDoorOpen;
            }
        }

        public static bool HasWatchtowerAura(Vector3 position)
        {
            var all = EntityRegistry.Traps;
            for (int i = 0; i < all.Count; i++)
            {
                TrapBase t = all[i];
                if (t == null || !t.IsAlive || !t.gameObject.activeInHierarchy || t.Kind != TrapType.Watchtower) continue;
                float rangeSqr = t.ActionRange * t.ActionRange;
                if (((Vector2)t.transform.position - (Vector2)position).sqrMagnitude <= rangeSqr) return true;
            }
            return false;
        }

        public void TickBehavior(float dt)
        {
            if (!IsAlive || dt <= 0f) return;

            bool needsTick = trapType == TrapType.SpikeTrap ||
                             trapType == TrapType.FireTrap ||
                             trapType == TrapType.FrostTrap ||
                             trapType == TrapType.Barricade ||
                             trapType == TrapType.ArrowTurret ||
                             trapType == TrapType.MagicTurret ||
                             trapType == TrapType.Campfire ||
                             trapType == TrapType.RepairStation;
            if (!needsTick) return;

            _spikeTimer -= dt;
            if (_spikeTimer > 0f) return;
            _spikeTimer = spikeTickInterval > 0f ? spikeTickInterval : 0.8f;

            switch (trapType)
            {
                case TrapType.SpikeTrap:
                case TrapType.FireTrap:
                case TrapType.FrostTrap:
                case TrapType.Barricade:
                    TriggerSpikeDamage();
                    break;
                case TrapType.ArrowTurret:
                case TrapType.MagicTurret:
                    TriggerTurretShot();
                    break;
                case TrapType.Campfire:
                    TriggerCampfireHeal();
                    break;
                case TrapType.RepairStation:
                    TriggerAutoRepair();
                    break;
            }
        }

        public DamageResult TakeDamage(in DamageInfo damageInfo)
        {
            StructureDefinition def = SurvivalStructureCatalog.Get(trapType);
            if (!def.IsDamageable || !IsAlive)
            {
                return new DamageResult(0, false, false);
            }

            DamageCalculator.CalculationResult calc = DamageCalculator.Calculate(
                damageInfo.RawAttackerAtk, Defense, damageInfo.SkillMultiplier);

            _currentHP = Mathf.Max(0, _currentHP - calc.Damage);
            healthBar?.SetHealth(_currentHP, maxHP);
            EventBus.Publish(new DamageDealtEvent(HitPopupPosition, calc.Damage, calc.IsCritical, false));

            if (CoopRuntimeBridge.IsCoopHost && _structureId > 0 && CoopRuntimeBridge.OnCoopRequestStructureAction != null)
            {
                CoopRuntimeBridge.OnCoopRequestStructureAction(4, _structureId, (int)trapType, transform.position, _currentHP, _level);
            }

            bool killed = _currentHP <= 0;
            if (killed)
            {
                gameObject.SetActive(false);
                if (!Application.isPlaying) EntityRegistry.UnregisterTrap(this);
            }

            return new DamageResult(calc.Damage, calc.IsCritical, killed);
        }

        public int TriggerSpikeDamage()
        {
            ContactFilter2D filter = default;
            if (enemyLayer.value != 0)
            {
                filter.useLayerMask = true;
                filter.layerMask = enemyLayer;
            }
            filter.useTriggers = true;

            int count = Physics2D.OverlapBox((Vector2)transform.position + new Vector2(0f, 0.3f), spikeBoxSize, 0f, filter, _hitBuffer);
            int hitEnemies = 0;
            int dmg = ActionPower;

            for (int i = 0; i < count; i++)
            {
                Collider2D col = _hitBuffer[i];
                if (col == null) continue;
                IDamageable target = col.GetComponentInParent<IDamageable>();
                if (target != null && target.IsAlive && target.TargetType == DamageTargetType.Enemy)
                {
                    var info = new DamageInfo(dmg, 1f, 0f, 0f, gameObject);
                    target.TakeDamage(in info);
                    if (trapType == TrapType.FireTrap && col.GetComponentInParent<StatusEffectHandler>() is StatusEffectHandler burnTarget)
                    {
                        burnTarget.ApplyEffect(StatusEffectType.Burn, 3.0f);
                    }
                    else if (trapType == TrapType.FrostTrap && col.GetComponentInParent<StatusEffectHandler>() is StatusEffectHandler slowTarget)
                    {
                        slowTarget.ApplyEffect(StatusEffectType.Cold, 3.0f);
                    }
                    hitEnemies++;
                }
            }

            return hitEnemies;
        }

        public bool TriggerTurretShot()
        {
            var enemies = EntityRegistry.Enemies;
            EnemyAI nearest = null;
            float bestDistSqr = _actionRange * _actionRange;
            Vector2 origin = transform.position;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyAI e = enemies[i];
                if (e == null || !e.IsAlive || !e.gameObject.activeInHierarchy) continue;
                float dSqr = ((Vector2)e.transform.position - origin).sqrMagnitude;
                if (dSqr <= bestDistSqr)
                {
                    bestDistSqr = dSqr;
                    nearest = e;
                }
            }
            if (nearest == null) return false;

            float mult = trapType == TrapType.MagicTurret ? 1.25f : 1.0f;
            var info = new DamageInfo(ActionPower, mult, 0f, 0f, gameObject);
            nearest.TakeDamage(in info);
            return true;
        }

        public int TriggerCampfireHeal()
        {
            var players = EntityRegistry.Players;
            int healed = 0;
            float rangeSqr = _actionRange * _actionRange;
            Vector2 origin = transform.position;
            for (int i = 0; i < players.Count; i++)
            {
                PlayerStats p = players[i];
                if (p == null || !p.IsAlive || !p.gameObject.activeInHierarchy) continue;
                if (((Vector2)p.transform.position - origin).sqrMagnitude <= rangeSqr)
                {
                    p.Heal(ActionPower);
                    healed++;
                }
            }
            return healed;
        }

        public int TriggerAutoRepair()
        {
            var all = EntityRegistry.Traps;
            int repairedCount = 0;
            float rangeSqr = _actionRange * _actionRange;
            Vector2 origin = transform.position;
            for (int i = 0; i < all.Count; i++)
            {
                TrapBase t = all[i];
                if (t == null || t == this || !t.IsAlive || !t.gameObject.activeInHierarchy || t.CurrentHP >= t.MaxHP) continue;
                if (((Vector2)t.transform.position - origin).sqrMagnitude <= rangeSqr)
                {
                    if (t.Repair(ActionPower) > 0) repairedCount++;
                }
            }
            return repairedCount;
        }

        private void UpdateLightState()
        {
            if (pointLight == null) return;
            StructureDefinition def = SurvivalStructureCatalog.Get(trapType);
            pointLight.enabled = def.HasLight && IsAlive;
            if (pointLight.enabled)
            {
                pointLight.color = def.Tint;
            }
        }
    }
}
