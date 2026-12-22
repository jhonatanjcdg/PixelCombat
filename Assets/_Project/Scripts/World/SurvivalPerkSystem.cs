using System;
using System.Collections.Generic;
using PixelFrontier.Core;
using UnityEngine;

namespace PixelFrontier.World
{
    public enum SurvivalPerkType
    {
        IncreasedDamage = 0,
        Regeneration = 1,
        BetterDefenses = 2,
        CheaperRepair = 3,
        FasterGathering = 4,
        EnhancedTraps = 5
    }

    public readonly struct SurvivalPerkChoice
    {
        public SurvivalPerkType Type { get; }
        public int NextRank { get; }
        public string Title { get; }
        public string Description { get; }

        public SurvivalPerkChoice(SurvivalPerkType type, int nextRank, string title, string description)
        {
            Type = type;
            NextRank = nextRank;
            Title = title;
            Description = description;
        }
    }

    /// <summary>
    /// Temporary per-run Survival progression perks offered after surviving each night (Phase 7).
    /// </summary>
    public sealed class SurvivalPerkSystem
    {
        public const int MaxPerkRank = 3;

        private readonly Dictionary<SurvivalPerkType, int> _ranks = new();

        public int GetRank(SurvivalPerkType perk) => _ranks.TryGetValue(perk, out int r) ? r : 0;

        public float DamageMultiplier => 1f + 0.15f * GetRank(SurvivalPerkType.IncreasedDamage);
        public float RegenHpPerSecond => 2.0f * GetRank(SurvivalPerkType.Regeneration);
        public float DefenseMultiplier => 1f + 0.25f * GetRank(SurvivalPerkType.BetterDefenses);
        public float RepairCostMultiplier => Mathf.Max(0.25f, 1f - 0.25f * GetRank(SurvivalPerkType.CheaperRepair));
        public float GatheringSpeedMultiplier => 1f + 0.25f * GetRank(SurvivalPerkType.FasterGathering);
        public float TrapDamageMultiplier => 1f + 0.25f * GetRank(SurvivalPerkType.EnhancedTraps);

        public bool ApplyPerk(SurvivalPerkType perk)
        {
            int cur = GetRank(perk);
            if (cur >= MaxPerkRank) return false;
            _ranks[perk] = cur + 1;
            return true;
        }

        public List<SurvivalPerkChoice> GenerateChoices(int nightNumber, int seed, int count = 3)
        {
            var pool = new List<SurvivalPerkType>();
            foreach (SurvivalPerkType p in Enum.GetValues(typeof(SurvivalPerkType)))
            {
                if (GetRank(p) < MaxPerkRank) pool.Add(p);
            }

            var rng = new System.Random((nightNumber * 7919) ^ (seed * 104729));
            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = rng.Next(0, i + 1);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }

            int take = Mathf.Min(count, pool.Count);
            var choices = new List<SurvivalPerkChoice>(take);
            for (int i = 0; i < take; i++)
            {
                SurvivalPerkType p = pool[i];
                int nextRank = GetRank(p) + 1;
                choices.Add(new SurvivalPerkChoice(p, nextRank, GetPerkTitleEs(p), GetPerkDescriptionEs(p, nextRank)));
            }
            return choices;
        }

        public List<SurvivalPerkRankSaveData> ExportSaveData()
        {
            var list = new List<SurvivalPerkRankSaveData>(_ranks.Count);
            foreach (var kv in _ranks)
            {
                if (kv.Value > 0)
                {
                    list.Add(new SurvivalPerkRankSaveData { perkType = (int)kv.Key, rank = kv.Value });
                }
            }
            return list;
        }

        public void ImportSaveData(List<SurvivalPerkRankSaveData> saved)
        {
            _ranks.Clear();
            if (saved == null) return;
            for (int i = 0; i < saved.Count; i++)
            {
                var entry = saved[i];
                if (Enum.IsDefined(typeof(SurvivalPerkType), entry.perkType) && entry.rank > 0)
                {
                    _ranks[(SurvivalPerkType)entry.perkType] = Mathf.Clamp(entry.rank, 1, MaxPerkRank);
                }
            }
        }

        public void ResetAll() => _ranks.Clear();

        public static string GetPerkTitleEs(SurvivalPerkType perk)
        {
            return perk switch
            {
                SurvivalPerkType.IncreasedDamage => "Furia Nocturna",
                SurvivalPerkType.Regeneration => "Vitalidad Constante",
                SurvivalPerkType.BetterDefenses => "Fortificación",
                SurvivalPerkType.CheaperRepair => "Maestro Carpintero",
                SurvivalPerkType.FasterGathering => "Recolección Veloz",
                SurvivalPerkType.EnhancedTraps => "Trampas Letales",
                _ => "Mejora"
            };
        }

        public static string GetPerkDescriptionEs(SurvivalPerkType perk, int rank)
        {
            return perk switch
            {
                SurvivalPerkType.IncreasedDamage => $"+{rank * 15}% daño contra enemigos",
                SurvivalPerkType.Regeneration => $"Regenera {rank * 2} HP/s",
                SurvivalPerkType.BetterDefenses => $"+{rank * 25}% defensa en estructuras",
                SurvivalPerkType.CheaperRepair => $"-{Mathf.Min(75, rank * 25)}% costo al reparar",
                SurvivalPerkType.FasterGathering => $"+{rank * 25}% velocidad de recolección",
                SurvivalPerkType.EnhancedTraps => $"+{rank * 25}% daño en trampas y torretas",
                _ => string.Empty
            };
        }
    }
}
