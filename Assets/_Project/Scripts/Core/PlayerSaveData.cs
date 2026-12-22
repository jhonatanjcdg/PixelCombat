using System;
using System.Collections.Generic;

namespace PixelFrontier.Core
{
    /// <summary>
    /// Serializable inventory item entry stored inside <see cref="PlayerSaveData"/>.
    /// </summary>
    [Serializable]
    public struct InventorySlotSaveData
    {
        public string itemId;
        public int quantity;
    }

    [Serializable]
    public struct EquippedSlotSaveData
    {
        public int slotIndex;
        public string itemId;
    }

    [Serializable]
    public struct SmeltingJobSaveData
    {
        public string recipeId;
        public float remainingSeconds;
        public float totalSeconds;
    }

    [Serializable]
    public struct PetSaveData
    {
        public string petId;
        public int level;
        public int xp;
        public int affinity;
    }

    [Serializable]
    public struct IncubatingEggSaveData
    {
        public string petId;
        public string eggItemId;
        public float remainingSeconds;
        public float totalSeconds;
    }

    [Serializable]
    public struct EquipmentCardSaveData
    {
        public int equipSlotIndex;
        public List<string> cardItemIds;
    }

    [Serializable]
    public struct QuestProgressSaveData
    {
        public string questId;
        public int stepA;
        public int stepB;
        public int stepC;
        public bool completed;
    }

    [Serializable]
    public struct SurvivalStructureSaveData
    {
        public int structureId;
        public int trapType;
        public float posX;
        public float posY;
        public int currentHP;
        public int level;
    }

    [Serializable]
    public struct SurvivalPerkRankSaveData
    {
        public int perkType;
        public int rank;
    }

    [Serializable]
    public class SurvivalSessionStatsData
    {
        public int nightsSurvived;
        public int enemiesDefeated;
        public int bossesDefeated;
        public int resourcesGathered;
        public int structuresBuilt;
        public int totalDamageDealt;
        public int rewardTokens;
        public int rewardGold;
    }

    [Serializable]
    public class SurvivalRunSaveData
    {
        public bool hasActiveRun;
        public int seed;
        public int dayNumber = 1;
        public bool isNight;
        public float phaseRemainingSeconds = 120f;
        public int activeNightEvent;
        public int savedWood;
        public int savedStone;
        public int savedIron;
        public List<SurvivalStructureSaveData> structures = new();
        public List<SurvivalPerkRankSaveData> activePerks = new();
        public SurvivalSessionStatsData stats = new();

        public void EnsureInitialized()
        {
            structures ??= new List<SurvivalStructureSaveData>();
            activePerks ??= new List<SurvivalPerkRankSaveData>();
            stats ??= new SurvivalSessionStatsData();
            if (dayNumber < 1) dayNumber = 1;
        }
    }

    [Serializable]
    public struct TownBuildingSaveData
    {
        public int buildingType;
        public int level;
    }

    [Serializable]
    public struct FarmPlotSaveData
    {
        public int plotIndex;
        public int cropType;
        public float remainingSeconds;
        public float totalSeconds;
        public bool watered;
    }

    [Serializable]
    public struct ExtendedQuestProgressData
    {
        public string questId;
        public int currentCount;
        public bool completed;
        public bool claimed;
    }

    [Serializable]
    public class CodexSaveData
    {
        public List<string> discoveredEnemyIds = new();
        public List<int> enemyKillCounts = new();
        public List<string> discoveredItemIds = new();
        public List<string> defeatedBossIds = new();
        public List<string> discoveredPetIds = new();
        public List<string> caughtFishIds = new();
        public List<string> unlockedAchievementIds = new();
        public List<string> claimedAchievementIds = new();
        public int totalFishCaught;
        public int totalCropsHarvested;
        public int totalBuildingsUpgraded;
        public int totalEnemiesDefeated;

        public void EnsureInitialized()
        {
            discoveredEnemyIds ??= new List<string>();
            enemyKillCounts ??= new List<int>();
            discoveredItemIds ??= new List<string>();
            defeatedBossIds ??= new List<string>();
            discoveredPetIds ??= new List<string>();
            caughtFishIds ??= new List<string>();
            unlockedAchievementIds ??= new List<string>();
            claimedAchievementIds ??= new List<string>();
        }
    }

    /// <summary>
    /// Per-character progression data (v0.7.0 PSG2-style 3-slot account).
    /// Each character keeps its own Name, Archetype, Level/XP, Backpack (Row 1 = Hotbar) and Equipment,
    /// while ALL Town/Account resources (Storage, Gold, Tokens, Gems, Pets, Smelter, Quests, Recipes, Unlocks) are 100% shared.
    /// </summary>
    [Serializable]
    public class CharacterSlotData
    {
        public bool isCreated;
        public string heroName = "Adventurer";
        public string heroArchetype = "Vanguard";
        public int level = 1;
        public int experience;
        public int skillPoints;
        public List<string> unlockedSkillIds = new();
        public string equippedSkillSlot1 = string.Empty;
        public string equippedSkillSlot2 = string.Empty;
        public List<InventorySlotSaveData> inventory = new();
        public List<InventorySlotSaveData> hotbar = new();
        public List<EquippedSlotSaveData> equippedItems = new();
        public List<EquipmentCardSaveData> socketedCards = new();
        public List<string> favoriteItemIds = new();
        public List<string> lockedItemIds = new();
        public List<string> favoriteRecipeIds = new();
        public List<EquipmentEnhancementSaveData> equipmentEnhancements = new();
        public List<EquipmentEnchantmentSaveData> equipmentEnchantments = new();

        public static CharacterSlotData CreateEmpty()
        {
            return new CharacterSlotData
            {
                isCreated = false,
                heroName = string.Empty,
                heroArchetype = "Vanguard",
                level = 1,
                experience = 0,
                skillPoints = 0,
                unlockedSkillIds = new List<string>(),
                equippedSkillSlot1 = string.Empty,
                equippedSkillSlot2 = string.Empty,
                inventory = new List<InventorySlotSaveData>(),
                hotbar = new List<InventorySlotSaveData>(),
                equippedItems = new List<EquippedSlotSaveData>(),
                socketedCards = new List<EquipmentCardSaveData>(),
                favoriteItemIds = new List<string>(),
                lockedItemIds = new List<string>(),
                favoriteRecipeIds = new List<string>(),
                equipmentEnhancements = new List<EquipmentEnhancementSaveData>(),
                equipmentEnchantments = new List<EquipmentEnchantmentSaveData>()
            };
        }
    }

    [Serializable]
    public struct EquipmentEnhancementSaveData
    {
        public int slotIndex;
        public int enhancementLevel;
    }

    [Serializable]
    public struct EquipmentEnchantmentSaveData
    {
        public int slotIndex;
        public int enchantType;
        public float value;
    }

    /// <summary>
    /// Root JSON-serializable player progression DTO compatible with UnityEngine.JsonUtility and IL2CPP.
    /// </summary>
    [Serializable]
    public class PlayerSaveData
    {
        public const int CurrentSchemaVersion = 2;
        public const int MaxCharacterSlots = 3;

        public int schemaVersion = CurrentSchemaVersion;
        public long lastSavedUtcUnixMs;
        public int cloudRevision;
        public int lastSyncedCloudRevision;

        // Active Character Slot Index (0..2) + 3 Character Slots
        public int activeCharacterSlot;
        public List<CharacterSlotData> characterSlots = new();

        // Active Character Mirror (always synchronized with characterSlots[activeCharacterSlot] for seamless compat)
        public string heroName = "Adventurer";
        public string heroArchetype = "Vanguard";
        public int level = 1;
        public int experience;
        public int skillPoints;
        public List<string> unlockedSkillIds = new();
        public string equippedSkillSlot1 = string.Empty;
        public string equippedSkillSlot2 = string.Empty;
        public List<InventorySlotSaveData> inventory = new();
        public List<InventorySlotSaveData> hotbar = new();
        public List<EquippedSlotSaveData> equippedItems = new();
        public List<EquipmentCardSaveData> socketedCards = new();
        public List<string> favoriteItemIds = new();
        public List<string> lockedItemIds = new();
        public List<string> favoriteRecipeIds = new();
        public List<EquipmentEnhancementSaveData> equipmentEnhancements = new();
        public List<EquipmentEnchantmentSaveData> equipmentEnchantments = new();

        // 100% Shared Town & Account Progression
        public int gold;
        public int survivalTokens;
        public int gems;

        public string lastSceneName = "02_TownHub";
        public int highestBiomeUnlocked = 1;
        public int completedExplorationBiomes;
        public int highestSurvivalDay;
        public bool smelterUnlocked = true; // v0.7.0: Unlocked by default from minute 1
        public int smelterLevel = 1; // v0.8.0: Upgradable furnace level 1..5 (shared Town progression)
        public bool secondaryWeaponUnlocked; // v0.7.0: Unlocked account-wide by defeating Inferno Depths boss
        public bool secretWallBroken;
        public bool secretChestOpened;

        public List<InventorySlotSaveData> storageVault = new();
        public int unlockedStorageSlots = 50;
        public int unlockedStorageTabs = 2; // v0.7.2: 6 shared Storage Chest tabs (2 unlocked initially, 4 unlockable with Gold/Gems)
        public int unlockedBackpackTabs = 2; // Legacy v0.7.1 field kept for seamless save migration into Storage tabs
        public List<SmeltingJobSaveData> smeltingQueue = new();
        public List<InventorySlotSaveData> pendingSmeltRewards = new();
        public long lastSmeltUtcUnixMs;
        public List<string> discoveredRecipeIds = new();
        public List<string> completedQuestIds = new();
        public List<string> activeQuestIds = new();

        // Phase 4: Shared Pets & Quest Step Tracking
        public string activePetId = string.Empty;
        public List<PetSaveData> ownedPets = new();
        public List<IncubatingEggSaveData> incubatingEggs = new();
        public long lastHatcheryUtcUnixMs;
        public List<QuestProgressSaveData> questProgress = new();

        // Phase 7: Persistent Survival Run State
        public SurvivalRunSaveData survivalRun = new();

        // Phase 8: Account-Wide Shared Town, Farming, Extended Quests & Codex
        public List<TownBuildingSaveData> townBuildings = new();
        public List<FarmPlotSaveData> farmPlots = new();
        public List<ExtendedQuestProgressData> extendedQuests = new();
        public CodexSaveData codex = new();

        public static PlayerSaveData CreateDefault()
        {
            var data = new PlayerSaveData
            {
                schemaVersion = CurrentSchemaVersion,
                lastSavedUtcUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(),
                activeCharacterSlot = 0,
                characterSlots = new List<CharacterSlotData>(MaxCharacterSlots),
                heroName = "Adventurer",
                heroArchetype = "Vanguard",
                level = 1,
                experience = 0,
                skillPoints = 0,
                unlockedSkillIds = new List<string>(),
                equippedSkillSlot1 = string.Empty,
                equippedSkillSlot2 = string.Empty,
                gold = 0,
                survivalTokens = 0,
                gems = 0,
                lastSceneName = "02_TownHub",
                highestBiomeUnlocked = 1,
                highestSurvivalDay = 0,
                smelterUnlocked = true,
                smelterLevel = 1,
                secondaryWeaponUnlocked = false,
                secretWallBroken = false,
                secretChestOpened = false,
                inventory = new List<InventorySlotSaveData>(),
                hotbar = new List<InventorySlotSaveData>(),
                storageVault = new List<InventorySlotSaveData>(),
                unlockedStorageSlots = 50,
                unlockedStorageTabs = 2,
                unlockedBackpackTabs = 2,
                equippedItems = new List<EquippedSlotSaveData>(),
                smeltingQueue = new List<SmeltingJobSaveData>(),
                pendingSmeltRewards = new List<InventorySlotSaveData>(),
                lastSmeltUtcUnixMs = 0,
                discoveredRecipeIds = new List<string>(),
                completedQuestIds = new List<string>(),
                activeQuestIds = new List<string>(),
                activePetId = string.Empty,
                ownedPets = new List<PetSaveData>(),
                incubatingEggs = new List<IncubatingEggSaveData>(),
                lastHatcheryUtcUnixMs = 0,
                socketedCards = new List<EquipmentCardSaveData>(),
                favoriteItemIds = new List<string>(),
                lockedItemIds = new List<string>(),
                favoriteRecipeIds = new List<string>(),
                equipmentEnhancements = new List<EquipmentEnhancementSaveData>(),
                equipmentEnchantments = new List<EquipmentEnchantmentSaveData>(),
                questProgress = new List<QuestProgressSaveData>()
            };

            for (int i = 0; i < MaxCharacterSlots; i++)
            {
                data.characterSlots.Add(CharacterSlotData.CreateEmpty());
            }

            return data;
        }

        public void EnsureCharacterSlotsInitialized(bool markLegacySlot0Created = false)
        {
            characterSlots ??= new List<CharacterSlotData>(MaxCharacterSlots);
            while (characterSlots.Count < MaxCharacterSlots)
            {
                characterSlots.Add(CharacterSlotData.CreateEmpty());
            }
            if (characterSlots.Count > MaxCharacterSlots)
            {
                characterSlots.RemoveRange(MaxCharacterSlots, characterSlots.Count - MaxCharacterSlots);
            }

            for (int i = 0; i < MaxCharacterSlots; i++)
            {
                if (characterSlots[i] == null) characterSlots[i] = CharacterSlotData.CreateEmpty();
                characterSlots[i].inventory ??= new List<InventorySlotSaveData>();
                characterSlots[i].hotbar ??= new List<InventorySlotSaveData>();
                characterSlots[i].equippedItems ??= new List<EquippedSlotSaveData>();
                characterSlots[i].socketedCards ??= new List<EquipmentCardSaveData>();
                characterSlots[i].unlockedSkillIds ??= new List<string>();
                characterSlots[i].favoriteItemIds ??= new List<string>();
                characterSlots[i].lockedItemIds ??= new List<string>();
                characterSlots[i].favoriteRecipeIds ??= new List<string>();
                characterSlots[i].equipmentEnhancements ??= new List<EquipmentEnhancementSaveData>();
                characterSlots[i].equipmentEnchantments ??= new List<EquipmentEnchantmentSaveData>();
            }
            unlockedSkillIds ??= new List<string>();
            favoriteItemIds ??= new List<string>();
            lockedItemIds ??= new List<string>();
            favoriteRecipeIds ??= new List<string>();
            equipmentEnhancements ??= new List<EquipmentEnhancementSaveData>();
            equipmentEnchantments ??= new List<EquipmentEnchantmentSaveData>();

            activeCharacterSlot = Math.Clamp(activeCharacterSlot, 0, MaxCharacterSlots - 1);
            unlockedBackpackTabs = Math.Clamp(unlockedBackpackTabs < 2 ? 2 : unlockedBackpackTabs, 2, 6);
            smelterLevel = Math.Clamp(smelterLevel < 1 ? 1 : smelterLevel, 1, 5);
            pendingSmeltRewards ??= new List<InventorySlotSaveData>();
            survivalRun ??= new SurvivalRunSaveData();
            survivalRun.EnsureInitialized();
            townBuildings ??= new List<TownBuildingSaveData>();
            farmPlots ??= new List<FarmPlotSaveData>();
            extendedQuests ??= new List<ExtendedQuestProgressData>();
            codex ??= new CodexSaveData();
            codex.EnsureInitialized();

            // Migrate legacy single-character saves into Slot 0 transparently
            bool anyCreated = false;
            for (int i = 0; i < MaxCharacterSlots; i++)
            {
                if (characterSlots[i].isCreated) { anyCreated = true; break; }
            }

            if (!anyCreated && (markLegacySlot0Created || HasRootCharacterData()))
            {
                activeCharacterSlot = 0;
                characterSlots[0].isCreated = true;
                SyncRootToActiveCharacterSlot();
            }
        }

        private bool HasRootCharacterData()
        {
            if (level > 1 || experience > 0) return true;
            if (inventory != null)
            {
                for (int i = 0; i < inventory.Count; i++)
                {
                    if (!string.IsNullOrEmpty(inventory[i].itemId) && inventory[i].quantity > 0) return true;
                }
            }
            if (equippedItems != null && equippedItems.Count > 0) return true;
            return false;
        }

        public CharacterSlotData GetCharacterSlot(int index)
        {
            EnsureCharacterSlotsInitialized();
            if (index < 0 || index >= MaxCharacterSlots) return null;
            return characterSlots[index];
        }

        public void SyncRootToActiveCharacterSlot()
        {
            EnsureCharacterSlotsInitialized();
            CharacterSlotData slot = characterSlots[activeCharacterSlot];
            slot.heroName = heroName ?? "Adventurer";
            slot.heroArchetype = string.IsNullOrEmpty(heroArchetype) ? "Vanguard" : heroArchetype;
            slot.level = Math.Max(1, level);
            slot.experience = Math.Max(0, experience);
            slot.skillPoints = Math.Max(0, skillPoints);
            slot.unlockedSkillIds = unlockedSkillIds != null ? new List<string>(unlockedSkillIds) : new List<string>();
            slot.equippedSkillSlot1 = equippedSkillSlot1 ?? string.Empty;
            slot.equippedSkillSlot2 = equippedSkillSlot2 ?? string.Empty;
            slot.inventory = CopySlots(inventory);
            slot.hotbar = CopySlots(hotbar);
            slot.equippedItems = CopyEquipped(equippedItems);
            slot.socketedCards = CopyCards(socketedCards);
            slot.favoriteItemIds = favoriteItemIds != null ? new List<string>(favoriteItemIds) : new List<string>();
            slot.lockedItemIds = lockedItemIds != null ? new List<string>(lockedItemIds) : new List<string>();
            slot.favoriteRecipeIds = favoriteRecipeIds != null ? new List<string>(favoriteRecipeIds) : new List<string>();
            slot.equipmentEnhancements = equipmentEnhancements != null ? new List<EquipmentEnhancementSaveData>(equipmentEnhancements) : new List<EquipmentEnhancementSaveData>();
            slot.equipmentEnchantments = equipmentEnchantments != null ? new List<EquipmentEnchantmentSaveData>(equipmentEnchantments) : new List<EquipmentEnchantmentSaveData>();
        }

        public void SyncActiveCharacterSlotToRoot()
        {
            EnsureCharacterSlotsInitialized();
            CopyCharacterToRoot(characterSlots[activeCharacterSlot]);
        }

        private void CopyCharacterToRoot(CharacterSlotData slot)
        {
            heroName = string.IsNullOrEmpty(slot.heroName) ? "Adventurer" : slot.heroName;
            heroArchetype = string.IsNullOrEmpty(slot.heroArchetype) ? "Vanguard" : slot.heroArchetype;
            level = Math.Max(1, slot.level);
            experience = Math.Max(0, slot.experience);
            skillPoints = Math.Max(0, slot.skillPoints);
            unlockedSkillIds = slot.unlockedSkillIds != null ? new List<string>(slot.unlockedSkillIds) : new List<string>();
            equippedSkillSlot1 = slot.equippedSkillSlot1 ?? string.Empty;
            equippedSkillSlot2 = slot.equippedSkillSlot2 ?? string.Empty;
            inventory = CopySlots(slot.inventory);
            hotbar = CopySlots(slot.hotbar);
            equippedItems = CopyEquipped(slot.equippedItems);
            socketedCards = CopyCards(slot.socketedCards);
            favoriteItemIds = slot.favoriteItemIds != null ? new List<string>(slot.favoriteItemIds) : new List<string>();
            lockedItemIds = slot.lockedItemIds != null ? new List<string>(slot.lockedItemIds) : new List<string>();
            favoriteRecipeIds = slot.favoriteRecipeIds != null ? new List<string>(slot.favoriteRecipeIds) : new List<string>();
            equipmentEnhancements = slot.equipmentEnhancements != null ? new List<EquipmentEnhancementSaveData>(slot.equipmentEnhancements) : new List<EquipmentEnhancementSaveData>();
            equipmentEnchantments = slot.equipmentEnchantments != null ? new List<EquipmentEnchantmentSaveData>(slot.equipmentEnchantments) : new List<EquipmentEnchantmentSaveData>();
        }

        public bool SwitchActiveCharacterSlot(int targetSlotIndex)
        {
            EnsureCharacterSlotsInitialized();
            if (targetSlotIndex < 0 || targetSlotIndex >= MaxCharacterSlots) return false;
            if (!characterSlots[targetSlotIndex].isCreated) return false;

            if (characterSlots[activeCharacterSlot].isCreated)
            {
                SyncRootToActiveCharacterSlot();
            }

            activeCharacterSlot = targetSlotIndex;
            SyncActiveCharacterSlotToRoot();
            return true;
        }

        public CharacterSlotData CreateOrOverwriteCharacterSlot(int slotIndex, string name, string archetype, bool grantStarterTools = true)
        {
            EnsureCharacterSlotsInitialized();
            if (slotIndex < 0 || slotIndex >= MaxCharacterSlots) return null;

            // Preserve current active character before switching away!
            if (slotIndex != activeCharacterSlot && characterSlots[activeCharacterSlot].isCreated)
            {
                SyncRootToActiveCharacterSlot();
            }

            var fresh = CharacterSlotData.CreateEmpty();
            fresh.isCreated = true;
            fresh.heroName = string.IsNullOrWhiteSpace(name) ? $"Héroe {slotIndex + 1}" : name.Trim();
            fresh.heroArchetype = string.IsNullOrWhiteSpace(archetype) ? "Vanguard" : archetype;
            fresh.level = 1;
            fresh.experience = 0;
            fresh.skillPoints = 1;
            bool isMystic = string.Equals(fresh.heroArchetype, "Mystic", StringComparison.OrdinalIgnoreCase);
            string starterSkill = isMystic ? "my_magic_bolt" : "vg_heavy_strike";
            fresh.unlockedSkillIds.Add(starterSkill);
            fresh.equippedSkillSlot1 = starterSkill;

            if (grantStarterTools)
            {
                // Row 1 / Hotbar starter tools + class-appropriate starter weapon
                fresh.inventory.Add(new InventorySlotSaveData { itemId = "wooden_pickaxe", quantity = 1 });
                fresh.inventory.Add(new InventorySlotSaveData { itemId = "wooden_axe", quantity = 1 });
                fresh.inventory.Add(new InventorySlotSaveData { itemId = isMystic ? "apprentice_staff" : "wood_sword", quantity = 1 });
            }

            characterSlots[slotIndex] = fresh;
            activeCharacterSlot = slotIndex;
            SyncActiveCharacterSlotToRoot();
            smelterUnlocked = true;
            lastSceneName = "02_TownHub";
            return fresh;
        }

        public bool DeleteCharacterSlot(int slotIndex)
        {
            EnsureCharacterSlotsInitialized();
            if (slotIndex < 0 || slotIndex >= MaxCharacterSlots) return false;
            if (!characterSlots[slotIndex].isCreated) return false;

            characterSlots[slotIndex] = CharacterSlotData.CreateEmpty();

            if (activeCharacterSlot == slotIndex)
            {
                // Select another surviving character if one exists
                int fallback = -1;
                for (int i = 0; i < MaxCharacterSlots; i++)
                {
                    if (characterSlots[i].isCreated) { fallback = i; break; }
                }

                activeCharacterSlot = fallback >= 0 ? fallback : 0;
                // The old root still describes the deleted hero. Do not run legacy migration on it.
                CopyCharacterToRoot(characterSlots[activeCharacterSlot]);
            }

            return true;
        }

        public bool HasAnyCreatedCharacter()
        {
            EnsureCharacterSlotsInitialized();
            for (int i = 0; i < MaxCharacterSlots; i++)
            {
                if (characterSlots[i].isCreated) return true;
            }
            return false;
        }

        private static List<InventorySlotSaveData> CopySlots(List<InventorySlotSaveData> src)
        {
            var copy = new List<InventorySlotSaveData>();
            if (src != null) copy.AddRange(src);
            return copy;
        }

        private static List<EquippedSlotSaveData> CopyEquipped(List<EquippedSlotSaveData> src)
        {
            var copy = new List<EquippedSlotSaveData>();
            if (src != null) copy.AddRange(src);
            return copy;
        }

        private static List<EquipmentCardSaveData> CopyCards(List<EquipmentCardSaveData> src)
        {
            var copy = new List<EquipmentCardSaveData>();
            if (src == null) return copy;
            for (int i = 0; i < src.Count; i++)
            {
                var ids = new List<string>();
                if (src[i].cardItemIds != null) ids.AddRange(src[i].cardItemIds);
                copy.Add(new EquipmentCardSaveData { equipSlotIndex = src[i].equipSlotIndex, cardItemIds = ids });
            }
            return copy;
        }
    }
}
