using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Pets;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Compact HUD badge showing the active pet (portrait, name, level, XP bar).
    /// Tapping it opens a clear info card detailing Evolution (Lv.10), Attack Damage, and exact Passive Bonus.
    /// </summary>
    public sealed class PetInfoHUD : MonoBehaviour
    {
        [Header("Compact HUD Badge")]
        [SerializeField] private GameObject badgeRoot;
        [SerializeField] private Button badgeButton;
        [SerializeField] private Image badgePetIcon;
        [SerializeField] private TextMeshProUGUI badgeTitleText;
        [SerializeField] private Image badgeXpFill;

        [Header("Expandable Pet Detail Card")]
        [SerializeField] private GameObject infoCardRoot;
        [SerializeField] private Button closeCardButton;
        [SerializeField] private Image cardPetIcon;
        [SerializeField] private TextMeshProUGUI cardTitleText;
        [SerializeField] private Image cardXpFill;
        [SerializeField] private TextMeshProUGUI cardXpText;
        [SerializeField] private TextMeshProUGUI cardDetailsText;
        [SerializeField] private PetQuickSwitcherUI petQuickSwitcher;

        private void Awake()
        {
            if (badgeTitleText != null)
            {
                var title = badgeTitleText.rectTransform;
                title.anchorMin = Vector2.zero;
                title.anchorMax = Vector2.one;
                title.offsetMin = new Vector2(53, 22);
                title.offsetMax = new Vector2(-7, -5);
                badgeTitleText.margin = new Vector4(1, 1, 1, 1);
                badgeTitleText.enableAutoSizing = true;
                badgeTitleText.fontSizeMin = 8;
                badgeTitleText.fontSizeMax = 15;
                badgeTitleText.textWrappingMode = TextWrappingModes.Normal;
                badgeTitleText.alignment = TextAlignmentOptions.MidlineLeft;
            }
            if (badgeButton != null) badgeButton.onClick.AddListener(HandleBadgeClicked);
            if (closeCardButton != null) closeCardButton.onClick.AddListener(CloseInfoCard);
            if (infoCardRoot != null) infoCardRoot.SetActive(false);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<ActivePetChangedEvent>(HandlePetUpdated);
            EventBus.Subscribe<HatcheryUpdatedEvent>(HandleHatcheryUpdated);
            Refresh();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<ActivePetChangedEvent>(HandlePetUpdated);
            EventBus.Unsubscribe<HatcheryUpdatedEvent>(HandleHatcheryUpdated);
        }

        private void Start()
        {
            if (badgeButton != null && badgeButton.targetGraphic is Image img && img.sprite == null)
                ModalVisualTheme.ApplyHudFrame(img, ModalVisualTheme.Trim.Jade, action: true);
            if (badgeXpFill != null)
                badgeXpFill.color = new Color32(139, 223, 176, 255);
            Refresh();
        }

        private void HandleBadgeClicked()
        {
            if (petQuickSwitcher != null)
            {
                if (infoCardRoot != null) infoCardRoot.SetActive(false);
                petQuickSwitcher.Toggle();
                return;
            }
            ToggleInfoCard();
        }

        public void ToggleInfoCard()
        {
            if (infoCardRoot == null) return;
            bool open = !infoCardRoot.activeSelf;
            infoCardRoot.SetActive(open);
            if (open)
            {
                UIStyleToolkit.ApplyModalTheme(infoCardRoot.transform);
                infoCardRoot.transform.SetAsLastSibling();
                Refresh();
            }
        }

        public void CloseInfoCard()
        {
            if (infoCardRoot != null) infoCardRoot.SetActive(false);
        }

        private void HandlePetUpdated(ActivePetChangedEvent evt) => Refresh();
        private void HandleHatcheryUpdated(HatcheryUpdatedEvent evt) => Refresh();

        public void Refresh()
        {
            PetHatchery h = PetHatchery.Instance;
            PetDataSO data = h != null ? h.GetActivePetData() : null;
            OwnedPetState st = h != null ? h.GetActivePetState() : null;

            bool hasPet = data != null && st != null;
            if (badgeRoot != null) badgeRoot.SetActive(hasPet);
            if (!hasPet)
            {
                if (infoCardRoot != null) infoCardRoot.SetActive(false);
                return;
            }

            Sprite sp = data.GetSpriteForLevel(st.Level);
            string evoStar = data.IsEvolved(st.Level) ? " [EVO]" : string.Empty;
            string petName = data.GetNameForLevel(st.Level);
            float xpRatio = st.XpToNextLevel > 0 ? Mathf.Clamp01((float)st.XP / st.XpToNextLevel) : 0f;

            if (badgePetIcon != null)
            {
                badgePetIcon.enabled = sp != null;
                badgePetIcon.sprite = sp;
                badgePetIcon.preserveAspect = true;
            }
            if (badgeTitleText != null)
            {
                badgeTitleText.text = $"{petName}{evoStar} Nv.{st.Level}";
            }
            if (badgeXpFill != null)
            {
                badgeXpFill.fillAmount = xpRatio;
            }

            if (cardPetIcon != null)
            {
                cardPetIcon.enabled = sp != null;
                cardPetIcon.sprite = sp;
                cardPetIcon.preserveAspect = true;
            }
            if (cardTitleText != null)
            {
                cardTitleText.text = $"{petName}{evoStar}  (Nv.{st.Level})";
            }
            if (cardXpFill != null)
            {
                cardXpFill.fillAmount = xpRatio;
            }
            if (cardXpText != null)
            {
                cardXpText.text = $"XP: {st.XP} / {st.XpToNextLevel}";
            }
            if (cardDetailsText != null)
            {
                string evoLine = data.IsEvolved(st.Level)
                    ? $"<color=#FFD84D>[EVO] Evolucionada (Nv.{data.evolveLevel}+)</color>"
                    : $"<color=#A8B8D0>Evoluciona en Nv.{data.evolveLevel}</color>";
                cardDetailsText.text =
                    $"{evoLine}\n" +
                    $"<color=#FF9E8A>Ataque automático:</color> {data.GetAttackForLevel(st.Level, st.Affinity)} DMG cada {data.attackInterval:0.#}s\n" +
                    $"<color=#7EF0A8>Bono pasivo:</color> {data.GetPassiveSummaryForLevel(st.Level, st.Affinity)}";
            }
        }
    }
}
