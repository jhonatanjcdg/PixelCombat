using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.Pets;
using TMPro;
using UnityEngine;

namespace PixelFrontier.UI
{
    public sealed class PetHatcheryUI : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.Button closeButton;
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private UnityEngine.UI.Button debugHatchNowButton;

        [Header("Available Eggs (up to 4)")]
        [SerializeField] private UnityEngine.UI.Button[] eggButtons;
        [SerializeField] private UnityEngine.UI.Image[] eggIcons;
        [SerializeField] private TextMeshProUGUI[] eggLabels;

        [Header("Owned Pets (4)")]
        [SerializeField] private UnityEngine.UI.Button[] petButtons;
        [SerializeField] private UnityEngine.UI.Image[] petIcons;
        [SerializeField] private TextMeshProUGUI[] petLabels;
        [SerializeField] private TextMeshProUGUI activePetDetailText;

        private readonly List<ItemDataSO> _foundEggs = new();

        private void Awake()
        {
            UIStyleToolkit.ApplyUniformModalTheme(this, 0.88f);
            if (closeButton != null) closeButton.onClick.AddListener(() => gameObject.SetActive(false));
            if (debugHatchNowButton != null) debugHatchNowButton.onClick.AddListener(HandleDebugHatchNow);

            if (eggButtons != null)
            {
                for (int i = 0; i < eggButtons.Length; i++)
                {
                    int idx = i;
                    if (eggButtons[i] != null) eggButtons[i].onClick.AddListener(() => StartIncubatingEgg(idx));
                }
            }

            if (petButtons != null)
            {
                for (int i = 0; i < petButtons.Length; i++)
                {
                    int idx = i;
                    if (petButtons[i] != null) petButtons[i].onClick.AddListener(() => EquipOwnedPet(idx));
                }
            }
        }

        private void OnEnable()
        {
            EventBus.Subscribe<HatcheryUpdatedEvent>(OnHatcheryChanged);
            EventBus.Subscribe<InventoryChangedEvent>(OnInventoryChanged);
            RefreshAll();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<HatcheryUpdatedEvent>(OnHatcheryChanged);
            EventBus.Unsubscribe<InventoryChangedEvent>(OnInventoryChanged);
        }

        private void Update()
        {
            if (PetHatchery.Instance != null && PetHatchery.Instance.IncubatingEggs.Count > 0)
            {
                RefreshStatusHeader();
            }
        }

        private void OnHatcheryChanged(HatcheryUpdatedEvent evt) => RefreshAll();
        private void OnInventoryChanged(InventoryChangedEvent evt) => RefreshEggList();

        public void RefreshAll()
        {
            RefreshStatusHeader();
            RefreshEggList();
            RefreshOwnedPets();
        }

        private void RefreshStatusHeader()
        {
            if (statusText == null) return;
            PetHatchery h = PetHatchery.Instance;
            if (h == null)
            {
                statusText.text = "Incubadora no inicializada.";
                return;
            }

            if (h.IncubatingEggs.Count == 0)
            {
                OwnedPetState active = h.GetActivePetState();
                PetDataSO data = h.GetActivePetData();
                statusText.text = active != null && data != null
                    ? $"Mascota Activa: {data.GetNameForLevel(active.Level)} (Nv.{active.Level}) · {data.GetPassiveSummaryForLevel(active.Level)}"
                    : "Selecciona un huevo del inventario para incubar.";
                if (activePetDetailText != null)
                {
                    activePetDetailText.text = active != null && data != null
                        ? data.GetFullCapabilitySummary(active.Level, active.XP, active.XpToNextLevel)
                        : "Aún no tienes mascota equipada. Las mascotas atacan enemigos, suben de nivel y evolucionan en Nv.10.";
                }
                return;
            }

            IncubatingEggJob first = h.IncubatingEggs[0];
            int sec = Mathf.CeilToInt(first.RemainingSeconds);
            statusText.text = $"Incubando ({h.IncubatingEggs.Count}): {first.PetData.displayName} — {sec}s restantes";
            if (activePetDetailText != null)
            {
                OwnedPetState active = h.GetActivePetState();
                PetDataSO data = h.GetActivePetData();
                activePetDetailText.text = active != null && data != null
                    ? data.GetFullCapabilitySummary(active.Level, active.XP, active.XpToNextLevel)
                    : $"Incubando {first.PetData.displayName} ({first.PetData.GetPassiveSummaryForLevel(1)})...";
            }
        }

        private void RefreshEggList()
        {
            _foundEggs.Clear();
            InventoryManager inv = InventoryManager.Instance;
            if (inv != null)
            {
                AddEggsFromContainer(inv.GetContainer(InventoryContainerType.Backpack));
                AddEggsFromContainer(inv.GetContainer(InventoryContainerType.Hotbar));
            }

            int btnCount = eggButtons != null ? eggButtons.Length : 0;
            for (int i = 0; i < btnCount; i++)
            {
                bool has = i < _foundEggs.Count;
                if (eggButtons[i] != null) eggButtons[i].gameObject.SetActive(has);
                if (has && eggIcons != null && i < eggIcons.Length && eggIcons[i] != null)
                {
                    eggIcons[i].enabled = _foundEggs[i].icon != null;
                    eggIcons[i].sprite = _foundEggs[i].icon;
                    eggIcons[i].preserveAspect = true;
                }
                if (has && eggLabels != null && i < eggLabels.Length && eggLabels[i] != null)
                {
                    ItemDataSO egg = _foundEggs[i];
                    int count = inv != null ? inv.GetItemCount(egg) : 1;
                    PetDataSO previewPet = PetHatchery.Instance?.PetDatabase != null
                        ? PetHatchery.Instance.PetDatabase.GetPetByEggItemId(egg.itemId)
                        : null;
                    string passiveHint = previewPet != null ? $"\n<size=13><color=#9BE7FF>{previewPet.GetPassiveSummaryForLevel(1)}</color></size>" : string.Empty;
                    eggLabels[i].text = $"<b>Incubar {egg.displayName} (x{count})</b>{passiveHint}";
                }
            }
        }

        private void AddEggsFromContainer(InventorySlot[] container)
        {
            if (container == null) return;
            for (int i = 0; i < container.Length; i++)
            {
                InventorySlot slot = container[i];
                if (!slot.IsEmpty && slot.item.category == ItemCategory.Egg && !_foundEggs.Contains(slot.item))
                {
                    _foundEggs.Add(slot.item);
                }
            }
        }

        private void RefreshOwnedPets()
        {
            PetHatchery h = PetHatchery.Instance;
            int btnCount = petButtons != null ? petButtons.Length : 0;
            for (int i = 0; i < btnCount; i++)
            {
                bool has = h != null && i < h.OwnedPets.Count;
                if (petButtons[i] != null) petButtons[i].gameObject.SetActive(has);
                if (has && petIcons != null && i < petIcons.Length && petIcons[i] != null)
                {
                    OwnedPetState st = h.OwnedPets[i];
                    PetDataSO data = h.PetDatabase != null ? h.PetDatabase.GetPetById(st.PetId) : null;
                    Sprite sp = data != null ? data.GetSpriteForLevel(st.Level) : null;
                    petIcons[i].enabled = sp != null;
                    petIcons[i].sprite = sp;
                    petIcons[i].preserveAspect = true;
                }
                if (has && petLabels != null && i < petLabels.Length && petLabels[i] != null)
                {
                    OwnedPetState st = h.OwnedPets[i];
                    PetDataSO data = h.PetDatabase != null ? h.PetDatabase.GetPetById(st.PetId) : null;
                    string name = data != null ? data.GetNameForLevel(st.Level) : st.PetId;
                    string tag = h.ActivePetId == st.PetId ? " <color=#6CF28B>[ACTIVA]</color>" : string.Empty;
                    string evo = data != null && data.IsEvolved(st.Level) ? " [EVO]" : string.Empty;
                    string detail = data != null
                        ? $"\n<size=13><color=#A4DCFF>ATK {data.GetAttackForLevel(st.Level)} · {data.GetPassiveSummaryForLevel(st.Level)}</color></size>"
                        : string.Empty;
                    petLabels[i].text = $"<b>{name}{evo} Nv.{st.Level} ({st.XP}/{st.XpToNextLevel} XP)</b>{tag}{detail}";
                }
            }
        }

        private void StartIncubatingEgg(int index)
        {
            if (index < 0 || index >= _foundEggs.Count || PetHatchery.Instance == null || InventoryManager.Instance == null)
            {
                return;
            }
            PetHatchery.Instance.StartIncubation(_foundEggs[index], InventoryManager.Instance);
        }

        private void EquipOwnedPet(int index)
        {
            PetHatchery h = PetHatchery.Instance;
            if (h == null || index < 0 || index >= h.OwnedPets.Count) return;
            h.SetActivePet(h.OwnedPets[index].PetId);
        }

        private void HandleDebugHatchNow()
        {
            PetHatchery.Instance?.DebugFinishAllIncubationsNow();
        }
    }
}
