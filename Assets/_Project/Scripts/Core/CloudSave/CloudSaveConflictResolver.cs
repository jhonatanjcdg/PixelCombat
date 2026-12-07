using System;
using UnityEngine;

namespace PixelFrontier.Core.CloudSave
{
    public enum CloudConflictDecision
    {
        NoChange,
        UseLocal,
        UseCloud,
        ManualConflict
    }

    public readonly struct CloudConflictReport
    {
        public CloudConflictDecision Decision { get; }
        public int LocalProgressScore { get; }
        public int CloudProgressScore { get; }
        public long LocalTimestampMs { get; }
        public long CloudTimestampMs { get; }
        public string Reason { get; }

        public CloudConflictReport(
            CloudConflictDecision decision,
            int localProgressScore,
            int cloudProgressScore,
            long localTimestampMs,
            long cloudTimestampMs,
            string reason)
        {
            Decision = decision;
            LocalProgressScore = localProgressScore;
            CloudProgressScore = cloudProgressScore;
            LocalTimestampMs = localTimestampMs;
            CloudTimestampMs = cloudTimestampMs;
            Reason = reason ?? string.Empty;
        }
    }

    /// <summary>
    /// Deterministic Cloud Save conflict resolver comparing <see cref="PlayerSaveData.lastSavedUtcUnixMs"/>
    /// and weighted progression score (level, items, completed quests, recipes, pets, biomes, currencies).
    /// Strictly prevents overwriting an advanced save with an empty/fresh save and raises
    /// <see cref="CloudConflictDecision.ManualConflict"/> on ambiguous disagreements.
    /// </summary>
    public static class CloudSaveConflictResolver
    {
        public static int ComputeProgressScore(PlayerSaveData data)
        {
            if (data == null) return 0;

            int score = 0;
            score += Mathf.Max(0, data.level - 1) * 100;
            score += Mathf.Max(0, data.experience) / 10;

            int totalItems = 0;
            if (data.inventory != null)
            {
                for (int i = 0; i < data.inventory.Count; i++)
                {
                    if (!string.IsNullOrEmpty(data.inventory[i].itemId) && data.inventory[i].quantity > 0)
                    {
                        totalItems += data.inventory[i].quantity;
                    }
                }
            }
            if (data.hotbar != null)
            {
                for (int i = 0; i < data.hotbar.Count; i++)
                {
                    if (!string.IsNullOrEmpty(data.hotbar[i].itemId) && data.hotbar[i].quantity > 0)
                    {
                        totalItems += data.hotbar[i].quantity;
                    }
                }
            }
            if (data.storageVault != null)
            {
                for (int i = 0; i < data.storageVault.Count; i++)
                {
                    if (!string.IsNullOrEmpty(data.storageVault[i].itemId) && data.storageVault[i].quantity > 0)
                    {
                        totalItems += data.storageVault[i].quantity;
                    }
                }
            }
            if (data.equippedItems != null)
            {
                for (int i = 0; i < data.equippedItems.Count; i++)
                {
                    if (!string.IsNullOrEmpty(data.equippedItems[i].itemId))
                    {
                        score += 35;
                    }
                }
            }

            score += totalItems * 4;
            score += (data.completedQuestIds != null ? data.completedQuestIds.Count : 0) * 150;
            score += (data.discoveredRecipeIds != null ? data.discoveredRecipeIds.Count : 0) * 35;
            score += (data.ownedPets != null ? data.ownedPets.Count : 0) * 80;
            score += Mathf.Max(0, data.highestBiomeUnlocked - 1) * 120;
            score += Mathf.Max(0, data.highestSurvivalDay) * 45;
            score += Mathf.Max(0, data.gold) / 25;
            score += Mathf.Max(0, data.survivalTokens) * 10;
            score += Mathf.Max(0, data.gems) * 15;
            if (data.secondaryWeaponUnlocked) score += 250;
            if (data.secretWallBroken) score += 100;

            return score;
        }

        public static bool IsEffectivelyEmpty(PlayerSaveData data)
        {
            return data == null || ComputeProgressScore(data) <= 0;
        }

        public static CloudConflictReport Resolve(PlayerSaveData local, PlayerSaveData cloud)
        {
            int localScore = ComputeProgressScore(local);
            int cloudScore = ComputeProgressScore(cloud);
            long localTs = local != null ? local.lastSavedUtcUnixMs : 0;
            long cloudTs = cloud != null ? cloud.lastSavedUtcUnixMs : 0;

            if (local == null && cloud == null)
            {
                return new CloudConflictReport(CloudConflictDecision.NoChange, 0, 0, 0, 0, "Sin datos locales ni en la nube.");
            }

            if (cloud == null)
            {
                return new CloudConflictReport(CloudConflictDecision.UseLocal, localScore, 0, localTs, 0, "No existe respaldo en la nube; se subirá la partida local.");
            }

            if (local == null)
            {
                return new CloudConflictReport(CloudConflictDecision.UseCloud, 0, cloudScore, 0, cloudTs, "Sin partida local; se descargará desde la nube.");
            }

            if (localTs == cloudTs && localScore == cloudScore)
            {
                return new CloudConflictReport(CloudConflictDecision.NoChange, localScore, cloudScore, localTs, cloudTs, "Local y nube ya están sincronizados.");
            }

            bool localEmpty = IsEffectivelyEmpty(local);
            bool cloudEmpty = IsEffectivelyEmpty(cloud);

            // Safety shield: never overwrite an advanced save with a brand-new/empty save regardless of timestamp.
            if (localEmpty && !cloudEmpty)
            {
                return new CloudConflictReport(CloudConflictDecision.UseCloud, localScore, cloudScore, localTs, cloudTs,
                    "Protección activa: se conserva el progreso avanzado de la nube frente a una partida local vacía.");
            }

            if (cloudEmpty && !localEmpty)
            {
                return new CloudConflictReport(CloudConflictDecision.UseLocal, localScore, cloudScore, localTs, cloudTs,
                    "Protección activa: se conserva el progreso local avanzado frente a una nube vacía.");
            }

            // Clear winner: newer timestamp AND greater-or-equal progression score.
            if (localTs > cloudTs && localScore >= cloudScore)
            {
                return new CloudConflictReport(CloudConflictDecision.UseLocal, localScore, cloudScore, localTs, cloudTs,
                    "La partida local es más reciente y tiene mayor o igual progreso.");
            }

            if (cloudTs > localTs && cloudScore >= localScore)
            {
                return new CloudConflictReport(CloudConflictDecision.UseCloud, localScore, cloudScore, localTs, cloudTs,
                    "La partida en la nube es más reciente y tiene mayor o igual progreso.");
            }

            // Same timestamp but strictly different progress -> pick higher progress.
            if (localTs == cloudTs)
            {
                return localScore > cloudScore
                    ? new CloudConflictReport(CloudConflictDecision.UseLocal, localScore, cloudScore, localTs, cloudTs, "Misma fecha; la partida local tiene mayor progreso.")
                    : new CloudConflictReport(CloudConflictDecision.UseCloud, localScore, cloudScore, localTs, cloudTs, "Misma fecha; la partida en la nube tiene mayor progreso.");
            }

            // Ambiguous conflict: one copy has a newer timestamp while the other has strictly higher progress.
            return new CloudConflictReport(CloudConflictDecision.ManualConflict, localScore, cloudScore, localTs, cloudTs,
                "Conflicto detectado: una copia es más reciente pero la otra tiene mayor progreso. Elige cuál conservar.");
        }

        public static string FormatSummary(PlayerSaveData data)
        {
            if (data == null) return "Vacía";
            int score = ComputeProgressScore(data);
            int quests = data.completedQuestIds != null ? data.completedQuestIds.Count : 0;
            int items = 0;
            if (data.inventory != null)
            {
                for (int i = 0; i < data.inventory.Count; i++) items += Mathf.Max(0, data.inventory[i].quantity);
            }
            string timeText = data.lastSavedUtcUnixMs > 0
                ? DateTimeOffset.FromUnixTimeMilliseconds(data.lastSavedUtcUnixMs).ToLocalTime().ToString("dd/MM HH:mm")
                : "Sin fecha";
            return $"Nv.{data.level} · Ítems:{items} · Misiones:{quests} · Oro:{data.gold}\nPuntos:{score} · Fecha:{timeText}";
        }
    }
}
