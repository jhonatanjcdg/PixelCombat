using System;
using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using UnityEngine;

namespace PixelFrontier.Player
{
    /// <summary>
    /// Manages GDD §4.3 Status Effects on the player (10 s base duration, no stacking per type,
    /// timer refresh on re-apply, multiple distinct types coexist).
    /// </summary>
    public sealed class StatusEffectHandler : MonoBehaviour
    {
        public const float DefaultDurationSeconds = 10f;
        public const float PoisonTickIntervalSeconds = 1.5f;
        public const float BurnTickIntervalSeconds = 1.0f;
        public const float ColdSpeedMultiplier = 0.65f; // -35% move & attack speed
        public const float BurnDefenseMultiplier = 0.85f; // -15% DEF
        public const float WeaknessAttackMultiplier = 0.75f; // v0.7.1: Debilidad (ex-Fatigue) = -25% ATK for 10s

        private sealed class ActiveEffectState
        {
            public StatusEffectType Type;
            public float RemainingSeconds;
            public float TickAccumulator;
        }

        private readonly Dictionary<StatusEffectType, ActiveEffectState> _activeEffects = new();
        private readonly List<StatusEffectType> _expiredScratch = new(4);
        private readonly List<StatusEffectSnapshot> _snapshotScratch = new(4);

        private PlayerStats _playerStats;
        private StatusEffectMask _equipmentImmunityMask = StatusEffectMask.None;

        public StatusEffectMask EquipmentImmunityMask => _equipmentImmunityMask;
        public float AttackMultiplier => HasEffect(StatusEffectType.Fatigue) ? WeaknessAttackMultiplier : 1f;
        public float MoveSpeedMultiplier => HasEffect(StatusEffectType.Cold) ? ColdSpeedMultiplier : 1f;
        public float AttackSpeedMultiplier => HasEffect(StatusEffectType.Cold) ? ColdSpeedMultiplier : 1f;
        public float DefenseMultiplier => HasEffect(StatusEffectType.Burn) ? BurnDefenseMultiplier : 1f;
        public int ActiveCount => _activeEffects.Count;

        private void Awake()
        {
            _playerStats = GetComponent<PlayerStats>();
        }

        private void Update()
        {
            if (_activeEffects.Count > 0)
            {
                Tick(Time.deltaTime);
            }
        }

        public void InitializeForTests(PlayerStats stats)
        {
            _playerStats = stats;
        }

        public void SetImmunityMask(StatusEffectMask mask)
        {
            _equipmentImmunityMask = mask;
            if (mask == StatusEffectMask.None || _activeEffects.Count == 0)
            {
                return;
            }

            CureEffects(mask);
        }

        public bool IsImmuneTo(StatusEffectType type)
        {
            return StatusEffectMaskUtility.Contains(_equipmentImmunityMask, type);
        }

        public bool HasEffect(StatusEffectType type)
        {
            return _activeEffects.ContainsKey(type);
        }

        public float GetRemainingDuration(StatusEffectType type)
        {
            return _activeEffects.TryGetValue(type, out ActiveEffectState state) ? state.RemainingSeconds : 0f;
        }

        public IReadOnlyList<StatusEffectSnapshot> GetActiveSnapshots()
        {
            BuildSnapshots();
            return _snapshotScratch;
        }

        public bool ApplyEffect(StatusEffectType type, float duration = DefaultDurationSeconds)
        {
            if (duration <= 0f || IsImmuneTo(type))
            {
                return false;
            }

            if (_playerStats != null && !_playerStats.IsAlive)
            {
                return false;
            }

            if (_activeEffects.TryGetValue(type, out ActiveEffectState existing))
            {
                // Do not stack; reset timer.
                existing.RemainingSeconds = Mathf.Max(existing.RemainingSeconds, duration);
            }
            else
            {
                _activeEffects[type] = new ActiveEffectState
                {
                    Type = type,
                    RemainingSeconds = duration,
                    TickAccumulator = 0f
                };
            }

            PublishState();
            return true;
        }

        public bool CureEffect(StatusEffectType type)
        {
            if (!_activeEffects.Remove(type))
            {
                return false;
            }

            PublishState();
            return true;
        }

        public int CureEffects(StatusEffectMask mask)
        {
            if (mask == StatusEffectMask.None || _activeEffects.Count == 0)
            {
                return 0;
            }

            _expiredScratch.Clear();
            foreach (KeyValuePair<StatusEffectType, ActiveEffectState> kvp in _activeEffects)
            {
                if (StatusEffectMaskUtility.Contains(mask, kvp.Key))
                {
                    _expiredScratch.Add(kvp.Key);
                }
            }

            for (int i = 0; i < _expiredScratch.Count; i++)
            {
                _activeEffects.Remove(_expiredScratch[i]);
            }

            if (_expiredScratch.Count > 0)
            {
                PublishState();
            }

            return _expiredScratch.Count;
        }

        public void ClearAllEffects()
        {
            if (_activeEffects.Count == 0) return;
            _activeEffects.Clear();
            PublishState();
        }

        public int CalculatePoisonTickDamage(int maxHp)
        {
            return 1 + Mathf.FloorToInt(Mathf.Max(0, maxHp) / 15f);
        }

        public int CalculateBurnTickDamage(int maxHp)
        {
            return Mathf.Max(1, Mathf.FloorToInt(Mathf.Max(1, maxHp) * 0.03f));
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f || _activeEffects.Count == 0)
            {
                return;
            }

            if (_playerStats != null && !_playerStats.IsAlive)
            {
                ClearAllEffects();
                return;
            }

            bool stateChanged = false;
            _expiredScratch.Clear();

            foreach (KeyValuePair<StatusEffectType, ActiveEffectState> kvp in _activeEffects)
            {
                ActiveEffectState state = kvp.Value;
                float effectiveDt = Mathf.Min(deltaTime, state.RemainingSeconds);
                int displayedSeconds = Mathf.CeilToInt(state.RemainingSeconds);
                state.RemainingSeconds -= deltaTime;
                stateChanged |= Mathf.CeilToInt(state.RemainingSeconds) != displayedSeconds;

                if (state.Type == StatusEffectType.Poison)
                {
                    state.TickAccumulator += effectiveDt;
                    while (state.TickAccumulator >= PoisonTickIntervalSeconds)
                    {
                        state.TickAccumulator -= PoisonTickIntervalSeconds;
                        ApplyDotTick(CalculatePoisonTickDamage(_playerStats != null ? _playerStats.MaxHP : 120));
                    }
                }
                else if (state.Type == StatusEffectType.Burn)
                {
                    state.TickAccumulator += effectiveDt;
                    while (state.TickAccumulator >= BurnTickIntervalSeconds)
                    {
                        state.TickAccumulator -= BurnTickIntervalSeconds;
                        ApplyDotTick(CalculateBurnTickDamage(_playerStats != null ? _playerStats.MaxHP : 120));
                    }
                }

                if (state.RemainingSeconds <= 0f)
                {
                    _expiredScratch.Add(state.Type);
                    stateChanged = true;
                }
            }

            for (int i = 0; i < _expiredScratch.Count; i++)
            {
                _activeEffects.Remove(_expiredScratch[i]);
            }

            // The HUD displays whole seconds. Damage still ticks at simulation speed.
            if (stateChanged)
            {
                PublishState();
            }
        }

        private void ApplyDotTick(int damage)
        {
            if (_playerStats != null && _playerStats.IsAlive)
            {
                _playerStats.ApplyDirectDamage(Mathf.Max(1, damage), false);
            }
        }

        private void BuildSnapshots()
        {
            _snapshotScratch.Clear();
            foreach (KeyValuePair<StatusEffectType, ActiveEffectState> kvp in _activeEffects)
            {
                _snapshotScratch.Add(new StatusEffectSnapshot(kvp.Key, Mathf.Max(0f, kvp.Value.RemainingSeconds)));
            }
        }

        private void PublishState()
        {
            BuildSnapshots();
            EventBus.Publish(new StatusEffectsChangedEvent(_snapshotScratch));
        }
    }
}
