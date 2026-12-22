using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.Pets;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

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

        private PetCardView[] _cards;
        private PetStatsView _stats;
        private RectTransform _grid;

        private void Awake()
        {
            UIStyleToolkit.ApplyUniformModalTheme(this);
            IconUI.Action(debugHatchNowButton, UIStyleToolkit.GetKit()?.star);
            if (activePetDetailText != null)
                _stats = new PetStatsView(IconUI.Area(activePetDetailText.transform, "Stats"), true);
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
                _cards = new PetCardView[petButtons.Length];
                for (int i = 0; i < petButtons.Length; i++)
                {
                    int idx = i;
                    if (petButtons[i] == null) continue;
                    if (_grid == null)
                    {
                        _grid = IconUI.Area(petButtons[i].transform.parent, "PetGrid");
                        var layout = _grid.gameObject.AddComponent<LayoutElement>();
                        layout.flexibleWidth = layout.flexibleHeight = 1;
                    }
                    var rt = (RectTransform)petButtons[i].transform;
                    rt.SetParent(_grid, false);
                    float x = i % 2 * .5f;
                    float height = 1f / Mathf.Ceil(petButtons.Length * .5f);
                    float top = 1f - i / 2 * height;
                    _cards[i] = new PetCardView(petButtons[i], petIcons != null && i < petIcons.Length ? petIcons[i] : null,
                        petLabels != null && i < petLabels.Length ? petLabels[i] : null);
                    IconUI.SetArea(rt, x, top - height, x + .5f, top, 5);
                    petButtons[i].onClick.AddListener(() => EquipOwnedPet(idx));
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
                statusText.text = "Toca un huevo para incubarlo o una mascota para equiparla.";
                return;
            }

            IncubatingEggJob first = h.IncubatingEggs[0];
            int sec = Mathf.CeilToInt(first.RemainingSeconds);
            statusText.text = $"Incubando ({h.IncubatingEggs.Count}) · {first.PetData.displayName} · {sec} s restantes";
        }

        [SerializeField] private GameObject emptyEggs;
        [SerializeField] private GameObject emptyPets;

        private void RefreshEggList()
        {
            _foundEggs.Clear();
            InventoryManager inv = InventoryManager.Instance;
            if (inv != null)
            {
                AddEggsFromContainer(inv.GetContainer(InventoryContainerType.Backpack));
                AddEggsFromContainer(inv.GetContainer(InventoryContainerType.Hotbar));
            }

            if (emptyEggs != null) emptyEggs.SetActive(_foundEggs.Count == 0);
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
            var active = h != null ? h.GetActivePetState() : null;
            var activeData = h != null ? h.GetActivePetData() : null;
            _stats?.Bind(active, activeData);
            if (activePetDetailText != null)
                activePetDetailText.text = activeData != null && active != null ? string.Empty
                    : "Equipa una mascota para recibir su bonificación y ver sus habilidades.";

            bool empty = h == null || h.OwnedPets.Count == 0;
            if (emptyPets != null) emptyPets.SetActive(empty);
            if (_grid != null) _grid.gameObject.SetActive(!empty);
            for (int i = 0; _cards != null && i < _cards.Length; i++)
            {
                if (_cards[i] == null) continue;
                bool has = !empty && i < h.OwnedPets.Count;
                petButtons[i].gameObject.SetActive(has);
                if (!has) continue;
                var state = h.OwnedPets[i];
                _cards[i].Bind(state, h.PetDatabase?.GetPetById(state.PetId), h.ActivePetId == state.PetId, false);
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
