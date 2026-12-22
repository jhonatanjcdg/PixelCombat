using System;
using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using UnityEngine.SceneManagement;
using UnityEngine;

namespace PixelFrontier.Player
{
    public enum SkillExecutionKind
    {
        MeleeAoE = 0,
        DashStrike = 1,
        ShieldGuard = 2,
        PerfectCounter = 3,
        WarCryBuff = 4,
        Projectile = 5,
        HealWave = 6,
        ShortBlink = 7
    }

    public sealed class ClassSkillDefinition
    {
        public string SkillId { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public string Archetype { get; }
        public int RequiredLevel { get; }
        public string PrerequisiteSkillId { get; }
        public int MpCost { get; }
        public float CooldownSeconds { get; }
        public float DamageMultiplier { get; }
        public ElementType Element { get; }
        public SkillExecutionKind Kind { get; }
        public float Radius { get; }

        public ClassSkillDefinition(
            string skillId,
            string displayName,
            string description,
            string archetype,
            int requiredLevel,
            string prerequisiteSkillId,
            int mpCost,
            float cooldownSeconds,
            float damageMultiplier,
            ElementType element,
            SkillExecutionKind kind,
            float radius = 2.6f)
        {
            SkillId = skillId;
            DisplayName = displayName;
            Description = description;
            Archetype = archetype;
            RequiredLevel = requiredLevel;
            PrerequisiteSkillId = prerequisiteSkillId ?? string.Empty;
            MpCost = mpCost;
            CooldownSeconds = cooldownSeconds;
            DamageMultiplier = damageMultiplier;
            Element = element;
            Kind = kind;
            Radius = radius;
        }
    }

    public static class ClassSkillSystem
    {
        private static readonly ClassSkillDefinition[] AllSkills =
        {
            // Vanguard (6)
            new("vg_heavy_strike", "Golpe Poderoso", "Tajo pesado que inflige 1.75x daño y gran retroceso.", "Vanguard", 1, "", 8, 3.0f, 1.75f, ElementType.Physical, SkillExecutionKind.MeleeAoE, 2.4f),
            new("vg_charge", "Embestida", "Avanza velozmente golpeando enemigos en el camino.", "Vanguard", 2, "vg_heavy_strike", 10, 4.5f, 1.55f, ElementType.Physical, SkillExecutionKind.DashStrike, 2.2f),
            new("vg_shield_guard", "Escudo Protector", "Reduce el daño recibido un 55% durante 4s.", "Vanguard", 4, "vg_heavy_strike", 12, 7.0f, 1.0f, ElementType.Physical, SkillExecutionKind.ShieldGuard),
            new("vg_perfect_counter", "Contraataque Perfecto", "Abre una ventana de parry que devuelve el impacto.", "Vanguard", 6, "vg_shield_guard", 10, 5.5f, 2.0f, ElementType.Physical, SkillExecutionKind.PerfectCounter, 2.6f),
            new("vg_whirlwind", "Torbellino", "Ataque giratorio de 360° que golpea alrededor.", "Vanguard", 8, "vg_charge", 16, 6.0f, 1.90f, ElementType.Physical, SkillExecutionKind.MeleeAoE, 3.4f),
            new("vg_war_cry", "Grito de Guerra", "Aumenta el ataque +30% durante 8s y empuja enemigos.", "Vanguard", 10, "vg_whirlwind", 18, 12.0f, 1.1f, ElementType.Physical, SkillExecutionKind.WarCryBuff, 3.2f),

            // Mystic (6)
            new("my_magic_bolt", "Proyectil Mágico", "Dispara un orbe arcano rápido a distancia.", "Mystic", 1, "", 6, 1.8f, 1.45f, ElementType.Lightning, SkillExecutionKind.Projectile, 9.0f),
            new("my_fireball", "Bola de Fuego", "Lanza fuego explosivo que quema al objetivo.", "Mystic", 2, "my_magic_bolt", 12, 4.0f, 1.80f, ElementType.Fire, SkillExecutionKind.Projectile, 9.5f),
            new("my_frost_nova", "Nova de Hielo", "Onda gélida radial que congela a los enemigos cercanos.", "Mystic", 4, "my_magic_bolt", 14, 5.5f, 1.50f, ElementType.Ice, SkillExecutionKind.MeleeAoE, 4.0f),
            new("my_heal", "Curación", "Restaura vida al héroe y aliados cercanos.", "Mystic", 6, "my_frost_nova", 16, 8.0f, 1.0f, ElementType.Physical, SkillExecutionKind.HealWave, 6.5f),
            new("my_blink", "Teletransporte Corto", "Desplazamiento instantáneo con breve invulnerabilidad.", "Mystic", 8, "my_fireball", 12, 5.0f, 1.0f, ElementType.Dark, SkillExecutionKind.ShortBlink),
            new("my_arcane_storm", "Tormenta Arcana", "Descarga eléctrica múltiple de gran alcance.", "Mystic", 10, "my_blink", 24, 10.0f, 2.25f, ElementType.Lightning, SkillExecutionKind.MeleeAoE, 5.2f)
        };

        public static IReadOnlyList<ClassSkillDefinition> GetAllSkills() => AllSkills;

        public static List<ClassSkillDefinition> GetSkillsForArchetype(string archetype)
        {
            string norm = GameManager.NormalizeArchetype(archetype);
            var list = new List<ClassSkillDefinition>(6);
            for (int i = 0; i < AllSkills.Length; i++)
            {
                if (string.Equals(AllSkills[i].Archetype, norm, StringComparison.OrdinalIgnoreCase))
                {
                    list.Add(AllSkills[i]);
                }
            }
            return list;
        }

        public static ClassSkillDefinition GetSkillById(string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return null;
            for (int i = 0; i < AllSkills.Length; i++)
            {
                if (string.Equals(AllSkills[i].SkillId, skillId, StringComparison.OrdinalIgnoreCase))
                {
                    return AllSkills[i];
                }
            }
            return null;
        }

        public static bool IsSkillUnlocked(PlayerSaveData save, string skillId)
        {
            if (save == null || string.IsNullOrEmpty(skillId) || save.unlockedSkillIds == null) return false;
            return save.unlockedSkillIds.Contains(skillId);
        }

        public static bool TryUnlockSkill(PlayerSaveData save, string skillId, out string message)
        {
            if (save == null)
            {
                message = "Partida no disponible.";
                return false;
            }

            ClassSkillDefinition def = GetSkillById(skillId);
            if (def == null)
            {
                message = "Habilidad desconocida.";
                return false;
            }

            save.unlockedSkillIds ??= new List<string>();
            if (save.unlockedSkillIds.Contains(def.SkillId))
            {
                message = $"{def.DisplayName} ya está desbloqueada.";
                return false;
            }

            string normArch = GameManager.NormalizeArchetype(save.heroArchetype);
            if (!string.Equals(def.Archetype, normArch, StringComparison.OrdinalIgnoreCase))
            {
                message = "Esta habilidad pertenece a otra clase.";
                return false;
            }

            if (save.level < def.RequiredLevel)
            {
                message = $"Requiere nivel {def.RequiredLevel}.";
                return false;
            }

            if (!string.IsNullOrEmpty(def.PrerequisiteSkillId) && !save.unlockedSkillIds.Contains(def.PrerequisiteSkillId))
            {
                ClassSkillDefinition pre = GetSkillById(def.PrerequisiteSkillId);
                message = $"Requiere desbloquear primero: {pre?.DisplayName ?? def.PrerequisiteSkillId}.";
                return false;
            }

            if (save.skillPoints < 1)
            {
                message = "No tienes puntos de habilidad suficientes.";
                return false;
            }

            save.skillPoints--;
            save.unlockedSkillIds.Add(def.SkillId);
            if (string.IsNullOrEmpty(save.equippedSkillSlot1)) save.equippedSkillSlot1 = def.SkillId;
            else if (string.IsNullOrEmpty(save.equippedSkillSlot2)) save.equippedSkillSlot2 = def.SkillId;

            save.SyncRootToActiveCharacterSlot();
            message = $"¡Habilidad desbloqueada: {def.DisplayName}!";
            return true;
        }

        public static bool TryEquipSkill(PlayerSaveData save, string skillId, int slotIndex0Or1, out string message)
        {
            if (save == null || !IsSkillUnlocked(save, skillId))
            {
                message = "Debes desbloquear la habilidad primero.";
                return false;
            }

            if (slotIndex0Or1 == 0) save.equippedSkillSlot1 = skillId;
            else save.equippedSkillSlot2 = skillId;

            save.SyncRootToActiveCharacterSlot();
            ClassSkillDefinition def = GetSkillById(skillId);
            message = $"Equipada en Ranura {slotIndex0Or1 + 1}: {def?.DisplayName ?? skillId}.";
            return true;
        }
    }

    public sealed class PlayerSkillExecutor : MonoBehaviour
    {
        private readonly Dictionary<string, float> _readyAt = new();
        private readonly Collider2D[] _hits = new Collider2D[64];
        private readonly HashSet<IDamageable> _damaged = new();
        private PlayerStats _stats;
        private PlayerController _controller;

        private void Awake()
        {
            _stats = GetComponent<PlayerStats>();
            _controller = GetComponent<PlayerController>();
        }

        public float GetRemainingCooldown(string skillId)
        {
            if (string.IsNullOrEmpty(skillId)) return 0f;
            return _readyAt.TryGetValue(skillId, out float ready) ? Mathf.Max(0f, ready - Time.time) : 0f;
        }

        public string GetEquippedSkillId(int slotIndex0Or1)
        {
            PlayerSaveData save = GameManager.Instance?.CurrentSaveData;
            if (save == null || slotIndex0Or1 < 0 || slotIndex0Or1 > 1) return string.Empty;
            string id = slotIndex0Or1 == 0 ? save.equippedSkillSlot1 : save.equippedSkillSlot2;
            return ClassSkillSystem.IsSkillUnlocked(save, id) ? id : string.Empty;
        }

        public bool TryCastEquippedSlot(int slotIndex0Or1, out string statusMessage)
        {
            string skillId = GetEquippedSkillId(slotIndex0Or1);
            return TryCastSkill(skillId, out statusMessage);
        }

        public bool TryCastSkill(string skillId, out string statusMessage)
        {
            if (_stats == null) _stats = GetComponent<PlayerStats>();
            if (_controller == null) _controller = GetComponent<PlayerController>();

            ClassSkillDefinition def = ClassSkillSystem.GetSkillById(skillId);
            if (def == null || _stats == null || !_stats.IsAlive)
            {
                statusMessage = "Habilidad no disponible.";
                return false;
            }

            float cd = GetRemainingCooldown(def.SkillId);
            if (cd > 0.05f)
            {
                statusMessage = $"{def.DisplayName} en recarga ({cd:0.0}s).";
                return false;
            }

            if (!_stats.TrySpendMana(def.MpCost))
            {
                statusMessage = "Maná insuficiente.";
                return false;
            }

            _readyAt[def.SkillId] = Time.time + def.CooldownSeconds;
            ExecuteSkillEffect(def);
            statusMessage = def.DisplayName;
            return true;
        }

        private void ExecuteSkillEffect(ClassSkillDefinition def)
        {
            float dir = _controller != null ? _controller.FacingDirection : 1f;
            Vector3 origin = transform.position + new Vector3(0f, 0.7f, 0f);

            switch (def.Kind)
            {
                case SkillExecutionKind.MeleeAoE:
                    DamageEnemiesInRadius(origin + new Vector3(dir * 0.8f, 0f, 0f), def.Radius, def.DamageMultiplier, dir, 6f, def.Element);
                    break;

                case SkillExecutionKind.DashStrike:
                    _controller?.ApplyDashImpulse(13f, 0.22f);
                    DamageEnemiesInRadius(origin + new Vector3(dir * 1.1f, 0f, 0f), def.Radius, def.DamageMultiplier, dir, 7f, def.Element);
                    break;

                case SkillExecutionKind.ShieldGuard:
                    _stats.ApplyTemporaryDefenseBuff(0.55f, 4.0f);
                    break;

                case SkillExecutionKind.PerfectCounter:
                    _stats.TriggerParryWindow(0.45f);
                    break;

                case SkillExecutionKind.WarCryBuff:
                    _stats.ApplyTemporaryAttackBuff(1.30f, 8.0f);
                    DamageEnemiesInRadius(origin, def.Radius, def.DamageMultiplier, dir, 7.5f, def.Element);
                    break;

                case SkillExecutionKind.HealWave:
                    int heal = Mathf.Max(20, Mathf.RoundToInt(_stats.MaxHP * 0.30f));
                    PlayerCombat.CastHealingWave(_stats, heal, def.Radius);
                    break;

                case SkillExecutionKind.ShortBlink:
                    _stats.GrantBriefInvulnerability(0.32f);
                    _controller?.ApplyDashImpulse(16f, 0.16f);
                    break;

                case SkillExecutionKind.Projectile:
                    bool fire = def.Element == ElementType.Fire;
                    bool ice = def.Element == ElementType.Ice;
                    var visual = fire ? ProjectileVisualType.Fireball :
                        ice ? ProjectileVisualType.FrostShard : ProjectileVisualType.ArcaneOrb;
                    int attack = Mathf.RoundToInt(_stats.Attack * def.DamageMultiplier);
                    Vector2 direction = Vector2.right * dir;
                    PlayerProjectile.SpawnPooled(origin, direction, 14f, attack, 4.5f, visual, default,
                        gameObject, fire, ice, element: def.Element, maxDistance: def.Radius);
                    if (CoopRuntimeBridge.IsCoopSessionActive)
                        CoopRuntimeBridge.OnCoopBroadcastPlayerProjectile?.Invoke(origin, direction, (int)visual,
                            14f, attack, 4.5f, fire, ice, SceneManager.GetActiveScene().name);
                    break;
            }

            AudioManager.Instance?.PlaySFX(SfxId.Hit, 1.05f);
            if (Application.isPlaying)
            {
                EventBus.Publish(new FloatingWorldNoticeEvent(origin + new Vector3(0f, 1.0f, 0f), def.DisplayName, new Color(0.65f, 0.92f, 1f, 1f)));
            }
        }

        private void DamageEnemiesInRadius(Vector3 center, float radius, float mult, float dir, float kb, ElementType element)
        {
            _damaged.Clear();
            var filter = new ContactFilter2D { useTriggers = true };
            int count = Physics2D.OverlapCircle(center, radius, filter, _hits);
            for (int i = 0; i < count; i++)
            {
                Collider2D c = _hits[i];
                if (c == null || c.transform.IsChildOf(transform)) continue;
                IDamageable dmg = c.GetComponentInParent<IDamageable>();
                if (dmg != null && dmg.IsAlive && dmg.TargetType == DamageTargetType.Enemy && _damaged.Add(dmg))
                {
                    var info = new DamageInfo(_stats.Attack, mult, dir, kb, gameObject, ToolType.None, 0, element);
                    dmg.TakeDamage(in info);
                }
            }
        }
    }
}
