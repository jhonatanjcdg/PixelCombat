using PixelFrontier.Combat;
using PixelFrontier.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PixelFrontier.World
{
    public enum TrapType
    {
        WoodWall,
        SpikeTrap,
        Torch
    }

    public sealed class TrapBase : MonoBehaviour, IDamageable
    {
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
        private float _spikeTimer;
        private readonly Collider2D[] _hitBuffer = new Collider2D[8];

        public bool IsAlive => _currentHP > 0;
        public int CurrentHP => _currentHP;
        public int Defense => defense;
        public float KnockbackResist => 1f;
        public DamageTargetType TargetType => DamageTargetType.ResourceNode;
        public Vector3 HitPopupPosition => transform.position + new Vector3(0f, 1.0f, 0f);
        public TrapType Kind => trapType;

        private void Awake()
        {
            _currentHP = maxHP;
            healthBar?.SetHealth(_currentHP, maxHP);
            if (pointLight != null)
            {
                pointLight.enabled = trapType == TrapType.Torch;
            }
        }

        private void Update()
        {
            if (trapType != TrapType.SpikeTrap || !IsAlive) return;

            _spikeTimer -= Time.deltaTime;
            if (_spikeTimer <= 0f)
            {
                _spikeTimer = spikeTickInterval;
                TriggerSpikeDamage();
            }
        }

        public void InitializeForTests(TrapType type, int hp, int dmg)
        {
            trapType = type;
            maxHP = hp;
            _currentHP = hp;
            spikeDamage = dmg;
        }

        public DamageResult TakeDamage(in DamageInfo damageInfo)
        {
            if (trapType != TrapType.WoodWall || !IsAlive)
            {
                return new DamageResult(0, false, false);
            }

            DamageCalculator.CalculationResult calc = DamageCalculator.Calculate(
                damageInfo.RawAttackerAtk, defense, damageInfo.SkillMultiplier);

            _currentHP = Mathf.Max(0, _currentHP - calc.Damage);
            healthBar?.SetHealth(_currentHP, maxHP);
            EventBus.Publish(new DamageDealtEvent(HitPopupPosition, calc.Damage, calc.IsCritical, false));

            bool killed = _currentHP <= 0;
            if (killed)
            {
                gameObject.SetActive(false);
            }

            return new DamageResult(calc.Damage, calc.IsCritical, killed);
        }

        public int TriggerSpikeDamage()
        {
            ContactFilter2D filter = default;
            filter.useLayerMask = true;
            filter.layerMask = enemyLayer;
            filter.useTriggers = true;

            int count = Physics2D.OverlapBox((Vector2)transform.position + new Vector2(0f, 0.3f), spikeBoxSize, 0f, filter, _hitBuffer);
            int hitEnemies = 0;

            for (int i = 0; i < count; i++)
            {
                Collider2D col = _hitBuffer[i];
                if (col == null) continue;
                IDamageable target = col.GetComponentInParent<IDamageable>();
                if (target != null && target.IsAlive && target.TargetType == DamageTargetType.Enemy)
                {
                    var info = new DamageInfo(spikeDamage, 1f, 0f, 0f, gameObject);
                    target.TakeDamage(in info);
                    hitEnemies++;
                }
            }

            return hitEnemies;
        }
    }
}
