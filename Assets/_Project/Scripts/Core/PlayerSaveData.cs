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
        public List<InventorySlotSaveData> inventory = new();
        public List<InventorySlotSaveData> hotbar = new();
        public List<EquippedSlotSaveData> equippedItems = new();
        public List<EquipmentCardSaveData> socketedCards = new();

        public static CharacterSlotData CreateEmpty()
        {
            return new CharacterSlotData
            {
                isCreated = false,
                heroName = string.Empty,
                heroArchetype = "Vanguard",
                level = 1,
                experience = 0,
                inventory = new List<InventorySlotSaveData>(),
                hotbar = new List<InventorySlotSaveData>(),
                equippedItems = new List<EquippedSlotSaveData>(),
                socketedCards = new List<EquipmentCardSaveData>()
            };
        }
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

        // Active Character Slot Index (0..2) + 3 Character Slots
        public int activeCharacterSlot;
        public List<CharacterSlotData> characterSlots = new();

        // Active Character Mirror (always synchronized with characterSlots[activeCharacterSlot] for seamless compat)
        public string heroName = "Adventurer";
        public string heroArchetype = "Vanguard";
        public int level = 1;
        public int experience;
        public List<InventorySlotSaveData> inventory = new();
        public List<InventorySlotSaveData> hotbar = new();
        public List<EquippedSlotSaveData> equippedItems = new();
        public List<EquipmentCardSaveData> socketedCards = new();

        // 100% Shared Town & Account Progression
        public int gold;
        public int survivalTokens;
        public int gems;

        public string lastSceneName = "02_TownHub";
        public int highestBiomeUnlocked = 1;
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
                lastSmeltUtcUnixMs = 0,
                discoveredRecipeIds = new List<string>(),
                completedQuestIds = new List<string>(),
                activeQuestIds = new List<string>(),
                activePetId = string.Empty,
                ownedPets = new List<PetSaveData>(),
                incubatingEggs = new List<IncubatingEggSaveData>(),
                lastHatcheryUtcUnixMs = 0,
                socketedCards = new List<EquipmentCardSaveData>(),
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
            }

            activeCharacterSlot = Math.Clamp(activeCharacterSlot, 0, MaxCharacterSlots - 1);
            unlockedBackpackTabs = Math.Clamp(unlockedBackpackTabs < 2 ? 2 : unlockedBackpackTabs, 2, 6);
            smelterLevel = Math.Clamp(smelterLevel < 1 ? 1 : smelterLevel, 1, 5);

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
            slot.inventory = CopySlots(inventory);
            slot.hotbar = CopySlots(hotbar);
            slot.equippedItems = CopyEquipped(equippedItems);
            slot.socketedCards = CopyCards(socketedCards);
        }

        public void SyncActiveCharacterSlotToRoot()
        {
            EnsureCharacterSlotsInitialized();
            CharacterSlotData slot = characterSlots[activeCharacterSlot];
            heroName = string.IsNullOrEmpty(slot.heroName) ? "Adventurer" : slot.heroName;
            heroArchetype = string.IsNullOrEmpty(slot.heroArchetype) ? "Vanguard" : slot.heroArchetype;
            level = Math.Max(1, slot.level);
            experience = Math.Max(0, slot.experience);
            inventory = CopySlots(slot.inventory);
            hotbar = CopySlots(slot.hotbar);
            equippedItems = CopyEquipped(slot.equippedItems);
            socketedCards = CopyCards(slot.socketedCards);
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

            if (grantStarterTools)
            {
                // Row 1 / Hotbar starter tools: Wooden Pickaxe (slot 0) + Wooden Axe (slot 1)
                fresh.inventory.Add(new InventorySlotSaveData { itemId = "wooden_pickaxe", quantity = 1 });
                fresh.inventory.Add(new InventorySlotSaveData { itemId = "wooden_axe", quantity = 1 });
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
                SyncActiveCharacterSlotToRoot();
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
