using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Pets;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Pet Collection, Feeding, Affinity & Side-by-Side Comparison modal (Phase 8).
    /// </summary>
    public sealed class PetCollectionUI : MonoBehaviour
    {
        private const int MaxVisibleSlots = 6;

        [SerializeField] private TextMeshProUGUI rosterSummaryText;
        [SerializeField] private TextMeshProUGUI comparisonText;
        [SerializeField] private UnityEngine.UI.Button feedActiveButton;
        [SerializeField] private UnityEngine.UI.Button equipSelectedButton;
        [SerializeField] private UnityEngine.UI.Button cycleCompareButton;
        [SerializeField] private UnityEngine.UI.Button closeButton;

        private readonly UnityEngine.UI.Button[] _petButtons = new UnityEngine.UI.Button[MaxVisibleSlots];
        private readonly PetCardView[] _cards = new PetCardView[MaxVisibleSlots];
        private RectTransform _primaryRoot, _secondaryRoot;
        private PetStatsView _primary, _secondary;
        private bool _compareVisible = true;
        private string _selectedPetId = string.Empty;
        private string _comparePetId = string.Empty;

        private void Awake()
        {
            BuildUiIfNeeded();
            UIStyleToolkit.ApplyUniformModalTheme(this);
            if (feedActiveButton != null) feedActiveButton.onClick.AddListener(HandleFeedClicked);
            if (equipSelectedButton != null) equipSelectedButton.onClick.AddListener(HandleEquipClicked);
            if (cycleCompareButton != null) cycleCompareButton.onClick.AddListener(HandleCycleCompareClicked);
            if (closeButton != null) closeButton.onClick.AddListener(HandleCloseClicked);
        }

        private void OnDestroy()
        {
            if (feedActiveButton != null) feedActiveButton.onClick.RemoveListener(HandleFeedClicked);
            if (equipSelectedButton != null) equipSelectedButton.onClick.RemoveListener(HandleEquipClicked);
            if (cycleCompareButton != null) cycleCompareButton.onClick.RemoveListener(HandleCycleCompareClicked);
            if (closeButton != null) closeButton.onClick.RemoveListener(HandleCloseClicked);
            for (int i = 0; i < _petButtons.Length; i++)
            {
                if (_petButtons[i] != null) _petButtons[i].onClick.RemoveAllListeners();
            }
        }

        private void OnEnable()
        {
            BuildUiIfNeeded();
            EventBus.Subscribe<HatcheryUpdatedEvent>(OnHatcheryEvent);
            EventBus.Subscribe<ActivePetChangedEvent>(OnPetChangedEvent);
            Refresh();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<HatcheryUpdatedEvent>(OnHatcheryEvent);
            EventBus.Unsubscribe<ActivePetChangedEvent>(OnPetChangedEvent);
        }

        private void OnHatcheryEvent(HatcheryUpdatedEvent _) => Refresh();
        private void OnPetChangedEvent(ActivePetChangedEvent _) => Refresh();

        public void SelectPet(string petId)
        {
            _selectedPetId = petId ?? string.Empty;
            Refresh();
        }

        public void SelectComparePet(string petId)
        {
            _compareVisible = true;
            _comparePetId = petId ?? string.Empty;
            Refresh();
        }

        public void Refresh()
        {
            BuildUiIfNeeded();
            var hatchery = PetHatchery.Instance;
            if (hatchery == null) return;

            var owned = hatchery.OwnedPets;
            if (owned.Count == 0) _selectedPetId = string.Empty;
            if (owned.Count > 0 && (string.IsNullOrEmpty(_selectedPetId) || hatchery.GetOwnedPet(_selectedPetId) == null))
            {
                _selectedPetId = !string.IsNullOrEmpty(hatchery.ActivePetId) ? hatchery.ActivePetId : owned[0].PetId;
            }
            if (owned.Count >= 2 && (string.IsNullOrEmpty(_comparePetId) || _comparePetId == _selectedPetId || hatchery.GetOwnedPet(_comparePetId) == null))
            {
                for (int i = 0; i < owned.Count; i++)
                {
                    if (owned[i].PetId != _selectedPetId)
                    {
                        _comparePetId = owned[i].PetId;
                        break;
                    }
                }
            }

            for (int i = 0; i < _petButtons.Length; i++)
            {
                if (_petButtons[i] == null) continue;
                bool has = i < owned.Count;
                _petButtons[i].gameObject.SetActive(has);
                if (!has) continue;

                OwnedPetState st = owned[i];
                PetDataSO data = hatchery.PetDatabase != null ? hatchery.PetDatabase.GetPetById(st.PetId) : null;
                int columns = Mathf.Clamp(owned.Count, 1, MaxVisibleSlots);
                float width = Mathf.Min(.24f, .96f / columns);
                float x = .5f + (i - columns * .5f) * width;
                IconUI.SetArea((RectTransform)_petButtons[i].transform, x, .51f, x + width, .89f, 5);
                _cards[i].Bind(st, data, st.PetId == hatchery.ActivePetId, st.PetId == _selectedPetId);
            }

            var selected = hatchery.GetOwnedPet(_selectedPetId);
            var other = owned.Count >= 2 && _compareVisible ? hatchery.GetOwnedPet(_comparePetId) : null;
            _primary.Bind(selected, selected == null ? null : hatchery.PetDatabase?.GetPetById(selected.PetId));
            _secondary.Bind(other, other == null ? null : hatchery.PetDatabase?.GetPetById(other.PetId));
            rosterSummaryText.gameObject.SetActive(owned.Count == 0);
            comparisonText.gameObject.SetActive(owned.Count == 1);
            IconUI.SetArea(_primaryRoot, .026f, .145f, owned.Count >= 2 && other == null ? .974f : .493f, .49f);
            _primaryRoot.gameObject.SetActive(selected != null);
            _secondaryRoot.gameObject.SetActive(other != null || owned.Count == 1);

            if (equipSelectedButton != null)
            {
                equipSelectedButton.interactable = selected != null && _selectedPetId != hatchery.ActivePetId;
            }
            if (feedActiveButton != null)
            {
                feedActiveButton.interactable = owned.Count > 0;
            }
            if (cycleCompareButton != null)
            {
                cycleCompareButton.interactable = owned.Count >= 2;
            }
        }

        private void HandleFeedClicked()
        {
            var hatchery = PetHatchery.Instance;
            if (hatchery == null) return;
            string targetId = !string.IsNullOrEmpty(_selectedPetId) ? _selectedPetId : hatchery.ActivePetId;
            if (string.IsNullOrEmpty(targetId)) return;
            hatchery.FeedPet(targetId, 25, 10);
            Refresh();
        }

        private void HandleEquipClicked()
        {
            var hatchery = PetHatchery.Instance;
            if (hatchery == null || string.IsNullOrEmpty(_selectedPetId)) return;
            hatchery.SetActivePet(_selectedPetId);
            Refresh();
        }

        private void HandleCycleCompareClicked()
        {
            var hatchery = PetHatchery.Instance;
            if (hatchery == null || hatchery.OwnedPets.Count < 2) return;

            var owned = hatchery.OwnedPets;
            if (owned.Count == 2)
            {
                _compareVisible = !_compareVisible;
                Refresh();
                return;
            }
            _compareVisible = true;
            int idx = 0;
            for (int i = 0; i < owned.Count; i++)
            {
                if (owned[i].PetId == _comparePetId) { idx = i; break; }
            }
            for (int step = 1; step <= owned.Count; step++)
            {
                string cand = owned[(idx + step) % owned.Count].PetId;
                if (cand != _selectedPetId)
                {
                    _comparePetId = cand;
                    break;
                }
            }
            Refresh();
        }

        private void HandleCloseClicked()
        {
            if (UIModalManager.Instance != null) UIModalManager.Instance.CloseModal(gameObject);
            else gameObject.SetActive(false);
        }

        private void BuildUiIfNeeded()
        {
            if (_primary != null) return;

            var rt = GetComponent<RectTransform>();
            if (rt == null) rt = gameObject.AddComponent<RectTransform>();
            if (rt.sizeDelta.sqrMagnitude < 1f) rt.sizeDelta = new Vector2(820f, 540f);

            var bg = GetComponent<Image>();
            if (bg == null) bg = gameObject.AddComponent<Image>();
            bg.color = UIStyleToolkit.WoodInnerBg;

            CreateText("TitleText", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -14f), new Vector2(-120f, 40f), "COLECCIÓN DE MASCOTAS", 24f, TextAlignmentOptions.Center, UIStyleToolkit.GoldHeaderText);

            closeButton = CreateBtn("CloseBtn", "X", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-16f, -14f), new Vector2(44f, 38f), UIStyleToolkit.TabWoodInactiveTint, out _);

            for (int i = 0; i < MaxVisibleSlots; i++)
            {
                int slot = i;
                var card = IconUI.Area(transform, $"PetCard_{i}");
                var image = card.gameObject.AddComponent<Image>();
                var button = card.gameObject.AddComponent<Button>();
                button.targetGraphic = image;
                _petButtons[i] = button;
                _cards[i] = new PetCardView(button);
                button.onClick.AddListener(() =>
                {
                    var h = PetHatchery.Instance;
                    if (h != null && slot < h.OwnedPets.Count) SelectPet(h.OwnedPets[slot].PetId);
                });
                card.gameObject.SetActive(false);
            }

            rosterSummaryText = IconUI.Label(IconUI.Area(transform, "EmptyCollection", .05f, .2f, .95f, .86f), 21, TextAlignmentOptions.Center);
            rosterSummaryText.text = "Aún no tienes mascotas. Incuba un huevo en el pueblo.";
            _primaryRoot = DetailPanel("SelectedPet", .026f, .493f);
            _secondaryRoot = DetailPanel("ComparePet", .507f, .974f);
            _primary = new PetStatsView(IconUI.Area(_primaryRoot, "Stats", inset: 8));
            _secondary = new PetStatsView(IconUI.Area(_secondaryRoot, "Stats", inset: 8));
            comparisonText = IconUI.Label(IconUI.Area(_secondaryRoot, "CompareHint", inset: 18), 18, TextAlignmentOptions.Center);
            comparisonText.text = "Consigue otra mascota para comparar sus habilidades.";

            var kit = UIStyleToolkit.GetKit();
            equipSelectedButton = Footer("EquipPetBtn", "EQUIPAR", 0, kit?.shield);
            feedActiveButton = Footer("FeedPetBtn", "ALIMENTAR", 1, kit?.food);
            cycleCompareButton = Footer("CycleCompareBtn", "COMPARAR", 2, kit?.compare);
        }

        private RectTransform DetailPanel(string title, float left, float right)
        {
            var panel = IconUI.Area(transform, title, left, .145f, right, .49f);
            UIStyleToolkit.ApplyPanelSurface(panel.gameObject.AddComponent<Image>(), UIStyleToolkit.PanelSurface.CardWood);
            return panel;
        }

        private Button Footer(string id, string caption, int index, Sprite icon)
        {
            var anchor = new Vector2(.5f, 0);
            var button = CreateBtn(id, caption, anchor, anchor, anchor,
                new Vector2((index - 1) * 262, 18), new Vector2(252, 48),
                index == 0 ? UIStyleToolkit.ReadyGreenTint : UIStyleToolkit.TabWoodInactiveTint, out _);
            IconUI.Action(button, icon, 30);
            return button;
        }

        private TextMeshProUGUI CreateText(string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, string text, float fontSize, TextAlignmentOptions align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = align;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }

        private UnityEngine.UI.Button CreateBtn(string name, string label, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color tint, out TextMeshProUGUI lbl)
        {
            var btn = UIStyleToolkit.CreateStyledButton(name, transform, null, tint, label, null, 14f, out lbl);
            var rt = btn.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return btn;
        }
    }
}
