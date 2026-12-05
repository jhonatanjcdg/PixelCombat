using System;
using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using UnityEngine;

namespace PixelFrontier.Pets
{
    [Serializable]
    public sealed class OwnedPetState
    {
        public string PetId;
        public int Level = 1;
        public int XP;

        public int XpToNextLevel => Mathf.Max(50, Level * 50);
    }

    [Serializable]
    public sealed class IncubatingEggJob
    {
        public PetDataSO PetData;
        public string EggItemId;
        public float RemainingSeconds;
        public float TotalSeconds;

        public float Progress => TotalSeconds > 0f ? Mathf.Clamp01(1f - (RemainingSeconds / TotalSeconds)) : 1f;
    }

    /// <summary>
    /// Persistent Pet Hatchery & Roster manager (GDD §6.4).
    /// Supports time-based incubation across scenes, Inspector debug completion, XP leveling, and evolution at level 10.
    /// </summary>
    public sealed class PetHatchery : MonoBehaviour
    {
        public static PetHatchery Instance { get; private set; }

        [SerializeField] private PetDatabaseSO petDatabase;

        [Header("Debug Shortcut (Inspector)")]
        [SerializeField] private float debugIncubationMultiplier = 1f;
        [SerializeField] private bool debugHatchAllNow;

        private readonly List<OwnedPetState> _ownedPets = new();
        private readonly List<IncubatingEggJob> _incubatingEggs = new();

        public PetDatabaseSO PetDatabase => petDatabase;
        public IReadOnlyList<OwnedPetState> OwnedPets => _ownedPets;
        public IReadOnlyList<IncubatingEggJob> IncubatingEggs => _incubatingEggs;
        public string ActivePetId { get; private set; } = string.Empty;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (Application.isPlaying && transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        private void Start()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                LoadFromPlayerData(GameManager.Instance.CurrentSaveData);
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (debugHatchAllNow)
            {
                debugHatchAllNow = false;
                DebugFinishAllIncubationsNow();
                return;
            }

            if (_incubatingEggs.Count > 0)
            {
                Tick(Time.deltaTime * Mathf.Max(1f, debugIncubationMultiplier));
            }
        }

        public void InitializeForTests(PetDatabaseSO database)
        {
            petDatabase = database;
            _ownedPets.Clear();
            _incubatingEggs.Clear();
            ActivePetId = string.Empty;
        }

        public bool StartIncubation(ItemDataSO eggItem, InventoryManager inventory)
        {
            if (eggItem == null || eggItem.category != ItemCategory.Egg || inventory == null || petDatabase == null)
            {
                return false;
            }

            PetDataSO petData = !string.IsNullOrEmpty(eggItem.petId)
                ? petDatabase.GetPetById(eggItem.petId)
                : petDatabase.GetPetByEggItemId(eggItem.itemId);

            if (petData == null || !inventory.RemoveItem(eggItem, 1))
            {
                return false;
            }

            float duration = Mathf.Max(1f, petData.incubationSeconds);
            _incubatingEggs.Add(new IncubatingEggJob
            {
                PetData = petData,
                EggItemId = eggItem.itemId,
                RemainingSeconds = duration,
                TotalSeconds = duration
            });

            SyncAndSave();
            EventBus.Publish(new HatcheryUpdatedEvent());
            return true;
        }

        [ContextMenu("Debug: Eclosionar Todos los Huevos Ahora")]
        public void DebugFinishAllIncubationsNow()
        {
            if (_incubatingEggs.Count == 0) return;

            float maxRemaining = 0f;
            for (int i = 0; i < _incubatingEggs.Count; i++)
            {
                if (_incubatingEggs[i].RemainingSeconds > maxRemaining)
                {
                    maxRemaining = _incubatingEggs[i].RemainingSeconds;
                }
            }

            Tick(maxRemaining + 0.1f);
        }

        public void Tick(float deltaTime)
        {
            if (_incubatingEggs.Count == 0 || deltaTime <= 0f)
            {
                return;
            }

            bool anyCompleted = false;
            for (int i = _incubatingEggs.Count - 1; i >= 0; i--)
            {
                IncubatingEggJob job = _incubatingEggs[i];
                job.RemainingSeconds -= deltaTime;
                if (job.RemainingSeconds <= 0f)
                {
                    _incubatingEggs.RemoveAt(i);
                    UnlockOrBoostPet(job.PetData);
                    anyCompleted = true;
                }
            }

            if (anyCompleted)
            {
                SyncAndSave();
            }
            else if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                SaveToPlayerData(GameManager.Instance.CurrentSaveData);
            }

            EventBus.Publish(new HatcheryUpdatedEvent());
        }

        public bool SetActivePet(string petId)
        {
            if (string.IsNullOrEmpty(petId))
            {
                ActivePetId = string.Empty;
                SyncAndSave();
                PublishActivePet();
                return true;
            }

            if (GetOwnedPet(petId) == null)
            {
                return false;
            }

            ActivePetId = petId;
            SyncAndSave();
            PublishActivePet();
            return true;
        }

        public bool AddActivePetXp(int xpAmount)
        {
            if (xpAmount <= 0 || string.IsNullOrEmpty(ActivePetId))
            {
                return false;
            }

            OwnedPetState state = GetOwnedPet(ActivePetId);
            if (state == null) return false;

            int prevLevel = state.Level;
            state.XP += xpAmount;
            while (state.XP >= state.XpToNextLevel)
            {
                state.XP -= state.XpToNextLevel;
                state.Level++;
            }

            SyncAndSave();
            if (state.Level != prevLevel)
            {
                PublishActivePet();
            }
            EventBus.Publish(new HatcheryUpdatedEvent());
            return true;
        }

        public OwnedPetState GetOwnedPet(string petId)
        {
            if (string.IsNullOrEmpty(petId)) return null;
            for (int i = 0; i < _ownedPets.Count; i++)
            {
                if (_ownedPets[i].PetId == petId) return _ownedPets[i];
            }
            return null;
        }

        public OwnedPetState GetActivePetState()
        {
            return GetOwnedPet(ActivePetId);
        }

        public PetDataSO GetActivePetData()
        {
            return petDatabase != null ? petDatabase.GetPetById(ActivePetId) : null;
        }

        public void SaveToPlayerData(PlayerSaveData save)
        {
            if (save == null) return;

            save.activePetId = ActivePetId ?? string.Empty;

            save.ownedPets.Clear();
            for (int i = 0; i < _ownedPets.Count; i++)
            {
                save.ownedPets.Add(new PetSaveData
                {
                    petId = _ownedPets[i].PetId,
                    level = _ownedPets[i].Level,
                    xp = _ownedPets[i].XP
                });
            }

            save.incubatingEggs.Clear();
            for (int i = 0; i < _incubatingEggs.Count; i++)
            {
                IncubatingEggJob job = _incubatingEggs[i];
                if (job.PetData == null) continue;
                save.incubatingEggs.Add(new IncubatingEggSaveData
                {
                    petId = job.PetData.petId,
                    eggItemId = job.EggItemId,
                    remainingSeconds = Mathf.Max(0.01f, job.RemainingSeconds),
                    totalSeconds = Mathf.Max(0.1f, job.TotalSeconds)
                });
            }

            save.lastHatcheryUtcUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        }

        public void LoadFromPlayerData(PlayerSaveData save)
        {
            _ownedPets.Clear();
            _incubatingEggs.Clear();
            ActivePetId = string.Empty;

            if (save == null) return;

            if (save.ownedPets != null)
            {
                for (int i = 0; i < save.ownedPets.Count; i++)
                {
                    PetSaveData p = save.ownedPets[i];
                    if (!string.IsNullOrEmpty(p.petId))
                    {
                        _ownedPets.Add(new OwnedPetState
                        {
                            PetId = p.petId,
                            Level = Mathf.Max(1, p.level),
                            XP = Mathf.Max(0, p.xp)
                        });
                    }
                }
            }

            if (petDatabase != null && save.incubatingEggs != null)
            {
                for (int i = 0; i < save.incubatingEggs.Count; i++)
                {
                    IncubatingEggSaveData e = save.incubatingEggs[i];
                    PetDataSO data = petDatabase.GetPetById(e.petId);
                    if (data != null)
                    {
                        _incubatingEggs.Add(new IncubatingEggJob
                        {
                            PetData = data,
                            EggItemId = e.eggItemId,
                            RemainingSeconds = Mathf.Max(0.01f, e.remainingSeconds),
                            TotalSeconds = Mathf.Max(0.1f, e.totalSeconds)
                        });
                    }
                }
            }

            ActivePetId = !string.IsNullOrEmpty(save.activePetId) && GetOwnedPet(save.activePetId) != null
                ? save.activePetId
                : (_ownedPets.Count > 0 ? _ownedPets[0].PetId : string.Empty);

            PublishActivePet();
            EventBus.Publish(new HatcheryUpdatedEvent());
        }

        private void UnlockOrBoostPet(PetDataSO petData)
        {
            if (petData == null) return;

            OwnedPetState existing = GetOwnedPet(petData.petId);
            if (existing != null)
            {
                existing.XP += 150;
                while (existing.XP >= existing.XpToNextLevel)
                {
                    existing.XP -= existing.XpToNextLevel;
                    existing.Level++;
                }
            }
            else
            {
                _ownedPets.Add(new OwnedPetState
                {
                    PetId = petData.petId,
                    Level = 1,
                    XP = 0
                });
            }

            AudioManager.Instance?.PlaySFX(SfxId.EggHatch, 1.0f);

            if (string.IsNullOrEmpty(ActivePetId))
            {
                ActivePetId = petData.petId;
            }

            PublishActivePet();
        }

        private void SyncAndSave()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                SaveToPlayerData(GameManager.Instance.CurrentSaveData);
                GameManager.Instance.SaveGame();
            }
        }

        private void PublishActivePet()
        {
            OwnedPetState state = GetActivePetState();
            PetDataSO data = GetActivePetData();
            if (state != null && data != null)
            {
                EventBus.Publish(new ActivePetChangedEvent(
                    data.petId,
                    data.GetNameForLevel(state.Level),
                    state.Level,
                    data.IsEvolved(state.Level)));
            }
            else
            {
                EventBus.Publish(new ActivePetChangedEvent(string.Empty, string.Empty, 0, false));
            }
        }
    }
}
