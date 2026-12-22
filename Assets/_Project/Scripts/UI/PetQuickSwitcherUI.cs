using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Pets;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Compact 1-tap Pet Selector popup accessible from InventoryUI's active pet card
    /// AND from the PetInfoHUD badge without returning to the Town Hatchery.
    /// </summary>
    public sealed class PetQuickSwitcherUI : MonoBehaviour
    {
        [Header("Header & Empty State")]
        [SerializeField] private Button closeButton;
        [SerializeField] private TextMeshProUGUI headerText;
        [SerializeField] private TextMeshProUGUI emptyStateText;

        [Header("Pet Rows (up to 8 hatched pets)")]
        [SerializeField] private GameObject[] rowRoots;
        [SerializeField] private Button[] rowButtons;
        [SerializeField] private Image[] rowBackgrounds;
        [SerializeField] private Image[] rowPetIcons;
        [SerializeField] private Image[] rowEvoStarIcons;
        [SerializeField] private TextMeshProUGUI[] rowInfoTexts;
        [SerializeField] private TextMeshProUGUI[] rowActionLabels;

        private readonly List<string> _rowPetIds = new();
        private PetHatchery _overrideHatchery;

        public void InitializeForTests(PetHatchery hatchery)
        {
            _overrideHatchery = hatchery;
        }

        private PetHatchery ResolveHatchery() => _overrideHatchery != null ? _overrideHatchery : PetHatchery.Instance;

        private static readonly Color ActiveRowColor = new(0.14f, 0.34f, 0.24f, 0.98f);
        private static readonly Color NormalRowColor = new(0.14f, 0.17f, 0.25f, 0.96f);

        private void Awake()
        {
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(Close);
            }

            if (rowButtons != null)
            {
                for (int i = 0; i < rowButtons.Length; i++)
                {
                    int idx = i;
                    if (rowButtons[i] != null)
                    {
                        rowButtons[i].onClick.AddListener(() => SelectRow(idx));
                    }
                }
            }
        }

        private void OnEnable()
        {
            EventBus.Subscribe<ActivePetChangedEvent>(HandlePetChanged);
            EventBus.Subscribe<HatcheryUpdatedEvent>(HandleHatcheryUpdated);
            Refresh();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<ActivePetChangedEvent>(HandlePetChanged);
            EventBus.Unsubscribe<HatcheryUpdatedEvent>(HandleHatcheryUpdated);
        }

        public void Open()
        {
            UIModalManager.OpenPanel(gameObject);
        }

        public void Close()
        {
            if (UIModalManager.Instance != null) UIModalManager.Instance.CloseModal(gameObject);
            else gameObject.SetActive(false);
        }

        public void Toggle()
        {
            if (gameObject.activeSelf) Close();
            else Open();
        }

        public bool SelectPetById(string petId)
        {
            PetHatchery h = ResolveHatchery();
            if (h == null || string.IsNullOrEmpty(petId)) return false;

            if (h.SetActivePet(petId))
            {
                AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.85f);
                Refresh();
                return true;
            }
            return false;
        }

        private void SelectRow(int rowIndex)
        {
            if (rowIndex < 0 || rowIndex >= _rowPetIds.Count) return;
            if (SelectPetById(_rowPetIds[rowIndex]))
            {
                Close();
            }
        }

        private void HandlePetChanged(ActivePetChangedEvent evt) => Refresh();
        private void HandleHatcheryUpdated(HatcheryUpdatedEvent evt) => Refresh();

        public void Refresh()
        {
            _rowPetIds.Clear();

            PetHatchery h = ResolveHatchery();
            IReadOnlyList<OwnedPetState> owned = h != null ? h.OwnedPets : null;
            PetDatabaseSO db = h != null ? h.PetDatabase : null;
            string activeId = h != null ? h.ActivePetId : string.Empty;

            int ownedCount = owned != null ? owned.Count : 0;
            if (headerText != null)
            {
                headerText.text = $"CAMBIAR MASCOTA ({ownedCount})";
            }

            if (emptyStateText != null)
            {
                emptyStateText.gameObject.SetActive(ownedCount == 0);
                if (ownedCount == 0)
                {
                    emptyStateText.text = "Aún no tienes mascotas eclosionadas.\nIncuba un huevo en la Incubadora del Pueblo.";
                }
            }

            int maxRows = rowRoots != null ? rowRoots.Length : 0;
            int visible = 0;

            for (int i = 0; i < ownedCount && visible < maxRows; i++)
            {
                OwnedPetState st = owned[i];
                PetDataSO data = db != null ? db.GetPetById(st.PetId) : null;
                if (data == null) continue;

                bool isActive = st.PetId == activeId;
                bool evolved = data.IsEvolved(st.Level);
                Sprite sp = data.GetSpriteForLevel(st.Level);
                string petName = data.GetNameForLevel(st.Level);
                int atk = data.GetAttackForLevel(st.Level, st.Affinity);
                string passive = data.GetPassiveSummaryForLevel(st.Level, st.Affinity);

                _rowPetIds.Add(st.PetId);
                if (rowRoots[visible] != null) rowRoots[visible].SetActive(true);
                if (rowBackgrounds != null && visible < rowBackgrounds.Length && rowBackgrounds[visible] != null)
                {
                    rowBackgrounds[visible].color = isActive ? ActiveRowColor : NormalRowColor;
                }
                if (rowPetIcons != null && visible < rowPetIcons.Length && rowPetIcons[visible] != null)
                {
                    rowPetIcons[visible].enabled = sp != null;
                    rowPetIcons[visible].sprite = sp;
                    rowPetIcons[visible].preserveAspect = true;
                }
                if (rowEvoStarIcons != null && visible < rowEvoStarIcons.Length && rowEvoStarIcons[visible] != null)
                {
                    rowEvoStarIcons[visible].enabled = evolved;
                }
                if (rowInfoTexts != null && visible < rowInfoTexts.Length && rowInfoTexts[visible] != null)
                {
                    string evoTag = evolved ? " [EVO]" : string.Empty;
                    rowInfoTexts[visible].text =
                        $"<b>{petName}{evoTag}</b>  <color=#FFD84D>Nv.{st.Level}</color>  ({st.XP}/{st.XpToNextLevel} XP)\n" +
                        $"<color=#FFAE99>ATK {atk}</color>  ·  <color=#8FF2A6>{passive}</color>";
                }
                if (rowActionLabels != null && visible < rowActionLabels.Length && rowActionLabels[visible] != null)
                {
                    rowActionLabels[visible].text = isActive ? "ACTIVA" : "ELEGIR";
                }

                visible++;
            }

            for (int i = visible; i < maxRows; i++)
            {
                if (rowRoots[i] != null) rowRoots[i].SetActive(false);
            }

            if (transform is RectTransform panel)
            {
                if (visible == 0)
                {
                    panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 220f);
                }
                else if (rowRoots[visible - 1] != null && rowRoots[visible - 1].transform is RectTransform lastRow && lastRow.parent == panel
                    && Mathf.Approximately(lastRow.anchorMin.y, 1f) && Mathf.Approximately(lastRow.pivot.y, 1f))
                {
                    // Rows are anchored to the top. Leave a margin below the last visible row.
                    float height = -lastRow.anchoredPosition.y + lastRow.rect.height + 20f;
                    panel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, height);
                }
            }
        }
    }
}
