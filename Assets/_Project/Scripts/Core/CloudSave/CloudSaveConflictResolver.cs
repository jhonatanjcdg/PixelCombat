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
        public static int ComputeSlotScore(CharacterSlotData slot)
        {
            if (slot == null || !slot.isCreated) return 0;

            int score = 25;
            score += Mathf.Max(0, slot.level - 1) * 100;
            score += Mathf.Max(0, slot.experience) / 10;

            int totalItems = SumSlotQuantities(slot.inventory) + SumSlotQuantities(slot.hotbar);
            score += totalItems * 4;

            if (slot.equippedItems != null)
            {
                for (int i = 0; i < slot.equippedItems.Count; i++)
                {
                    if (!string.IsNullOrEmpty(slot.equippedItems[i].itemId)) score += 35;
                }
            }
            if (slot.socketedCards != null)
            {
                for (int i = 0; i < slot.socketedCards.Count; i++)
                {
                    if (slot.socketedCards[i].cardItemIds != null)
                    {
                        score += slot.socketedCards[i].cardItemIds.Count * 20;
                    }
                }
            }

            return score;
        }

        private static int SumSlotQuantities(System.Collections.Generic.List<InventorySlotSaveData> list)
        {
            if (list == null) return 0;
            int total = 0;
            for (int i = 0; i < list.Count; i++)
            {
                if (!string.IsNullOrEmpty(list[i].itemId) && list[i].quantity > 0)
                {
                    total += list[i].quantity;
                }
            }
            return total;
        }

        public static int ComputeProgressScore(PlayerSaveData data)
        {
            if (data == null) return 0;

            int score = 0;
            bool hasCreatedSlots = false;
            if (data.characterSlots != null)
            {
                for (int i = 0; i < data.characterSlots.Count; i++)
                {
                    if (data.characterSlots[i] != null && data.characterSlots[i].isCreated)
                    {
                        hasCreatedSlots = true;
                        score += ComputeSlotScore(data.characterSlots[i]);
                    }
                }
            }

            if (!hasCreatedSlots)
            {
                score += Mathf.Max(0, data.level - 1) * 100;
                score += Mathf.Max(0, data.experience) / 10;
                int rootItems = SumSlotQuantities(data.inventory) + SumSlotQuantities(data.hotbar);
                score += rootItems * 4;

                if (data.equippedItems != null)
                {
                    for (int i = 0; i < data.equippedItems.Count; i++)
                    {
                        if (!string.IsNullOrEmpty(data.equippedItems[i].itemId)) score += 35;
                    }
                }
                if (data.socketedCards != null)
                {
                    for (int i = 0; i < data.socketedCards.Count; i++)
                    {
                        if (data.socketedCards[i].cardItemIds != null)
                        {
                            score += data.socketedCards[i].cardItemIds.Count * 20;
                        }
                    }
                }
            }

            score += SumSlotQuantities(data.storageVault) * 4;
            score += (data.completedQuestIds != null ? data.completedQuestIds.Count : 0) * 150;
            score += (data.discoveredRecipeIds != null ? data.discoveredRecipeIds.Count : 0) * 35;
            score += (data.ownedPets != null ? data.ownedPets.Count : 0) * 80;
            score += Mathf.Max(0, data.highestBiomeUnlocked - 1) * 120;
            score += Mathf.Max(0, data.highestSurvivalDay) * 45;
            score += Mathf.Max(0, data.smelterLevel - 1) * 50;
            score += Mathf.Max(0, data.gold) / 25;
            score += Mathf.Max(0, data.survivalTokens) * 10;
            score += Mathf.Max(0, data.gems) * 15;
            if (data.secondaryWeaponUnlocked) score += 250;
            if (data.secretWallBroken) score += 100;

            return score;
        }

        private static bool HasDivergentCharacterProgress(PlayerSaveData local, PlayerSaveData cloud)
        {
            bool localHasMore = false;
            bool cloudHasMore = false;

            int maxSlots = PlayerSaveData.MaxCharacterSlots;
            for (int i = 0; i < maxSlots; i++)
            {
                CharacterSlotData ls = local.characterSlots != null && i < local.characterSlots.Count ? local.characterSlots[i] : null;
                CharacterSlotData cs = cloud.characterSlots != null && i < cloud.characterSlots.Count ? cloud.characterSlots[i] : null;

                int lScore = ComputeSlotScore(ls);
                int cScore = ComputeSlotScore(cs);

                if (lScore > cScore) localHasMore = true;
                else if (cScore > lScore) cloudHasMore = true;
            }

            return localHasMore && cloudHasMore;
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

            // Multi-hero divergence guard: if each copy has strictly higher progress on a different hero slot,
            // never silently overwrite an inactive hero — ask the player explicitly.
            if (HasDivergentCharacterProgress(local, cloud))
            {
                return new CloudConflictReport(CloudConflictDecision.ManualConflict, localScore, cloudScore, localTs, cloudTs,
                    "Conflicto entre héroes: ambas copias tienen avances distintos en sus ranuras de personaje. Elige cuál conservar.");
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
            int items = SumSlotQuantities(data.inventory) + SumSlotQuantities(data.storageVault);
            int heroCount = 0;
            int maxLevel = Mathf.Max(1, data.level);
            if (data.characterSlots != null)
            {
                for (int i = 0; i < data.characterSlots.Count; i++)
                {
                    CharacterSlotData s = data.characterSlots[i];
                    if (s != null && s.isCreated)
                    {
                        heroCount++;
                        if (s.level > maxLevel) maxLevel = s.level;
                    }
                }
            }
            string heroLabel = heroCount > 1 ? $"{heroCount} héroes (máx Nv.{maxLevel})" : $"Nv.{maxLevel}";
            string timeText = data.lastSavedUtcUnixMs > 0
                ? DateTimeOffset.FromUnixTimeMilliseconds(data.lastSavedUtcUnixMs).ToLocalTime().ToString("dd/MM HH:mm")
                : "Sin fecha";
            return $"{heroLabel} · Ítems:{items} · Misiones:{quests} · Oro:{data.gold}\nPuntos:{score} · Fecha:{timeText}";
        }
    }
}
