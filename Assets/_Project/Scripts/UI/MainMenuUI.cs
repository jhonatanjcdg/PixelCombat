using PixelFrontier.Core;
using PixelFrontier.Crafting;
using PixelFrontier.Inventory;
using PixelFrontier.Pets;
using PixelFrontier.Quests;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    public sealed class MainMenuUI : MonoBehaviour
    {
        public const string MusicVolumePrefKey = "PF_MusicVolume";
        public const string SfxVolumePrefKey = "PF_SfxVolume";
        public const string ControlModePrefKey = "PF_ControlMode"; // 0 = D-Pad, 1 = Joystick Flotante

        [Header("Main Buttons")]
        [SerializeField] private Button continueButton;
        [SerializeField] private TextMeshProUGUI continueInfoText;
        [SerializeField] private GameObject continueCurrencyStrip;
        [SerializeField] private TextMeshProUGUI continueGoldText;
        [SerializeField] private TextMeshProUGUI continueTokenText;
        [SerializeField] private Button newGameButton;
        [SerializeField] private Button coopButton;
        [SerializeField] private Button friendsButton;
        [SerializeField] private Button settingsButton;
        [SerializeField] private Button quitButton;

        [Header("Co-op & Friends Panels (Phase 5B)")]
        [SerializeField] private GameObject coopLobbyPanel;
        [SerializeField] private GameObject friendsPanel;

        [Header("3-Slot Character Manager Panel (v0.7.0 PSG2 Shared Town)")]
        [SerializeField] private GameObject newGamePanel;
        [SerializeField] private Button closeNewGameButton;
        [SerializeField] private Button vanguardButton;
        [SerializeField] private Button mysticButton;
        [SerializeField] private TMP_InputField newHeroNameInput;
        [SerializeField] private TextMeshProUGUI selectedArchetypeHintText;
        [SerializeField] private TextMeshProUGUI sharedTownBannerText;
        [SerializeField] private Image[] slotPortraitImages;
        [SerializeField] private TextMeshProUGUI[] slotTitleTexts;
        [SerializeField] private TextMeshProUGUI[] slotDetailsTexts;
        [SerializeField] private Button[] slotPrimaryButtons;
        [SerializeField] private TextMeshProUGUI[] slotPrimaryLabels;
        [SerializeField] private Button[] slotDeleteButtons;
        [SerializeField] private TextMeshProUGUI[] slotDeleteLabels;
        [SerializeField] private Sprite vanguardSprite;
        [SerializeField] private Sprite mysticSprite;

        [Header("Data References")]
        [SerializeField] private ItemDatabaseSO itemDatabase;

        [Header("Settings Panel")]
        [SerializeField] private GameObject settingsPanel;
        [SerializeField] private Slider musicVolumeSlider;
        [SerializeField] private Slider sfxVolumeSlider;
        [SerializeField] private Button controlModeButton;
        [SerializeField] private TextMeshProUGUI controlModeLabel;
        [SerializeField] private Button closeSettingsButton;

        private string _pendingCreateArchetype = "Vanguard";
        private int _pendingDeleteSlot = -1;
        private RectTransform _menuCard;
        private RectTransform _titleBanner;
        private RectTransform _cloudBar;
        private RectTransform _heroShowcaseCard;
        private Image _showcasePortrait;
        private TextMeshProUGUI _showcaseNameText;
        private TextMeshProUGUI _showcaseStatsText;
        private TextMeshProUGUI _showcaseEquipText;
        private GameObject _accessibilitySectionRoot;
        private TextMeshProUGUI _uiScaleValueText;
        private TextMeshProUGUI _textScaleValueText;
        private TextMeshProUGUI _opacityValueText;
        private TextMeshProUGUI _leftHandedLabel;
        private TextMeshProUGUI _hapticsLabel;
        private TextMeshProUGUI _shakeLabel;
        private TextMeshProUGUI _colorblindLabel;
        private TextMeshProUGUI _offsetLabel;
        private Vector2 _homeAreaSize;
        private static readonly Color HomeGold = new Color32(248, 209, 133, 255);
        private static readonly Color HomeInk = new Color32(19, 25, 41, 255);
        private static readonly Color HomeSlate = new Color32(48, 60, 82, 255);
        private static readonly Color HomePaper = new Color32(241, 234, 217, 255);

        private void Awake()
        {
            if (continueButton != null) continueButton.onClick.AddListener(HandleContinueClicked);
            if (newGameButton != null) newGameButton.onClick.AddListener(OpenNewGamePanel);
            if (coopButton != null) coopButton.onClick.AddListener(OpenCoopPanel);
            if (friendsButton != null) friendsButton.onClick.AddListener(OpenFriendsPanel);
            if (settingsButton != null) settingsButton.onClick.AddListener(OpenSettingsPanel);
            if (quitButton != null) quitButton.onClick.AddListener(HandleQuitClicked);

            if (vanguardButton != null) vanguardButton.onClick.AddListener(() => SelectCreationArchetype("Vanguard"));
            if (mysticButton != null) mysticButton.onClick.AddListener(() => SelectCreationArchetype("Mystic"));
            if (closeNewGameButton != null) closeNewGameButton.onClick.AddListener(() => { _pendingDeleteSlot = -1; if (newGamePanel != null) newGamePanel.SetActive(false); });

            if (slotPrimaryButtons != null)
            {
                for (int i = 0; i < slotPrimaryButtons.Length; i++)
                {
                    int idx = i;
                    if (slotPrimaryButtons[i] != null)
                    {
                        slotPrimaryButtons[i].onClick.AddListener(() => HandleSlotPrimaryClicked(idx));
                    }
                }
            }

            if (slotDeleteButtons != null)
            {
                for (int i = 0; i < slotDeleteButtons.Length; i++)
                {
                    int idx = i;
                    if (slotDeleteButtons[i] != null)
                    {
                        slotDeleteButtons[i].onClick.AddListener(() => HandleSlotDeleteClicked(idx));
                    }
                }
            }

            if (closeSettingsButton != null) closeSettingsButton.onClick.AddListener(() => { if (settingsPanel != null) settingsPanel.SetActive(false); });
            if (controlModeButton != null) controlModeButton.onClick.AddListener(ToggleControlMode);

            UIStyleToolkit.AlignAudioSlider(musicVolumeSlider);
            UIStyleToolkit.AlignAudioSlider(sfxVolumeSlider);
            if (musicVolumeSlider != null)
            {
                musicVolumeSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat(MusicVolumePrefKey, 0.7f));
                musicVolumeSlider.onValueChanged.AddListener(HandleMusicVolumeChanged);
            }
            if (sfxVolumeSlider != null)
            {
                sfxVolumeSlider.SetValueWithoutNotify(PlayerPrefs.GetFloat(SfxVolumePrefKey, 0.85f));
                sfxVolumeSlider.onValueChanged.AddListener(HandleSfxVolumeChanged);
            }
        }

        private void Start()
        {
            StyleHomeMenu();
            if (newGamePanel != null) newGamePanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (coopLobbyPanel != null) coopLobbyPanel.SetActive(false);
            if (friendsPanel != null) friendsPanel.SetActive(false);

            RefreshContinueButton();
            RefreshCharacterSlotsUI();
            RefreshControlModeLabel();
            EnsureAccessibilitySettingsUI();
            RefreshAccessibilityLabels();
            UIAccessibilitySettings.OnSettingsChanged += HandleAccessibilityChanged;
            UIAccessibilitySettings.ApplyAllToScene();
        }

        private void OnDestroy()
        {
            UIAccessibilitySettings.OnSettingsChanged -= HandleAccessibilityChanged;
            if (musicVolumeSlider != null) musicVolumeSlider.onValueChanged.RemoveListener(HandleMusicVolumeChanged);
            if (sfxVolumeSlider != null) sfxVolumeSlider.onValueChanged.RemoveListener(HandleSfxVolumeChanged);
        }

        private void HandleAccessibilityChanged()
        {
            RefreshControlModeLabel();
            RefreshAccessibilityLabels();
        }

        private void Update()
        {
            if (UnityEngine.InputSystem.Keyboard.current != null &&
                UnityEngine.InputSystem.Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                _pendingDeleteSlot = -1;
                if (UIModalManager.Instance != null && UIModalManager.Instance.HasOpenModal)
                {
                    UIModalManager.Instance.CloseAllModals();
                    return;
                }
                if (friendsPanel != null && friendsPanel.activeSelf) friendsPanel.SetActive(false);
                else if (coopLobbyPanel != null && coopLobbyPanel.activeSelf) coopLobbyPanel.SetActive(false);
                else if (newGamePanel != null && newGamePanel.activeSelf) newGamePanel.SetActive(false);
                else if (settingsPanel != null && settingsPanel.activeSelf) settingsPanel.SetActive(false);
            }
        }

        private void StyleHomeMenu()
        {
            if (continueButton == null || continueButton.transform.parent is not RectTransform card)
                return;

            _menuCard = card;
            card.anchoredPosition = new Vector2(0f, -28f);
            _titleBanner = card.parent.Find("TitleBannerRoot") as RectTransform;
            _cloudBar = card.parent.Find("CloudSyncBar") as RectTransform;

            bool hasKit = UIStyleToolkit.GetKit()?.IsComplete == true;
            if (!hasKit)
            {
                SetFlatImage(card.GetComponent<Image>(), new Color32(166, 128, 76, 255));
                if (card.Find("Inner") is RectTransform inner)
                {
                    inner.sizeDelta = new Vector2(-6f, -6f);
                    SetFlatImage(inner.GetComponent<Image>(), HomeInk);
                }
            }
            else
            {
                UIStyleToolkit.ApplyPanelSurface(card.GetComponent<Image>(), UIStyleToolkit.PanelSurface.WindowMain);
                if (card.Find("Inner")?.GetComponent<Image>() is Image innerImg) innerImg.enabled = false;
            }

            if (_titleBanner != null)
            {
                var bannerImage = _titleBanner.GetComponent<Image>();
                if (bannerImage != null)
                {
                    if (hasKit)
                    {
                        _titleBanner.sizeDelta = new Vector2(880f, 150f);
                        UIStyleToolkit.ApplyPanelSurface(bannerImage, UIStyleToolkit.PanelSurface.TitleBanner);
                    }
                    else
                    {
                        bannerImage.enabled = false;
                    }
                }
                var shadow = _titleBanner.Find("TitleShadow");
                if (shadow != null)
                    shadow.gameObject.SetActive(false);

                var title = _titleBanner.Find("TitleMain")?.GetComponent<TMP_Text>();
                if (title != null)
                {
                    title.color = new Color32(255, 218, 112, 255);
                    title.textWrappingMode = TextWrappingModes.NoWrap;
                    title.enableAutoSizing = true;
                    title.fontSizeMin = 38f;
                    title.fontSizeMax = 66f;
                    title.characterSpacing = 4f;
                    title.fontStyle |= FontStyles.Bold;
                    title.rectTransform.anchoredPosition = hasKit ? new Vector2(0f, -18f) : title.rectTransform.anchoredPosition + Vector2.down * 22f;
                    var titleShadow = title.GetComponent<Shadow>() ?? title.gameObject.AddComponent<Shadow>();
                    titleShadow.effectColor = new Color32(18, 10, 14, 245);
                    titleShadow.effectDistance = new Vector2(2f, -2f);
                }

                var subtitle = _titleBanner.Find("TitleSub")?.GetComponent<TMP_Text>();
                if (subtitle != null)
                {
                    subtitle.color = new Color32(255, 242, 208, 255);
                    subtitle.textWrappingMode = TextWrappingModes.NoWrap;
                    subtitle.enableAutoSizing = true;
                    subtitle.fontSizeMin = 14f;
                    subtitle.fontSizeMax = 22f;
                    subtitle.characterSpacing = 6f;
                    subtitle.rectTransform.anchoredPosition = hasKit ? new Vector2(0f, -92f) : subtitle.rectTransform.anchoredPosition + Vector2.down * 22f;
                }
            }

            if (_cloudBar != null)
            {
                if (hasKit) UIStyleToolkit.ApplyPanelSurface(_cloudBar.GetComponent<Image>(), UIStyleToolkit.PanelSurface.CardWood);
                else SetFlatImage(_cloudBar.GetComponent<Image>(), HomeInk);
                var cloudBtn = _cloudBar.Find("CloudSyncBtn")?.GetComponent<Button>();
                StyleHomeButton(cloudBtn, HomePaper);
                if (cloudBtn != null && cloudBtn.transform.Find("Label")?.GetComponent<TMP_Text>() is TMP_Text cLbl)
                {
                    cLbl.rectTransform.offsetMin = new Vector2(14f, 4f);
                    cLbl.rectTransform.offsetMax = new Vector2(-14f, -4f);
                    cLbl.enableAutoSizing = true;
                    cLbl.fontSizeMin = 12f;
                    cLbl.fontSizeMax = 17f;
                    cLbl.textWrappingMode = TextWrappingModes.NoWrap;
                }
            }

            if (continueInfoText != null)
            {
                continueInfoText.color = HomePaper;
                continueInfoText.enableAutoSizing = true;
                continueInfoText.fontSizeMin = 15f;
                continueInfoText.fontSizeMax = 22f;
                continueInfoText.textWrappingMode = TextWrappingModes.NoWrap;
                continueInfoText.overflowMode = TextOverflowModes.Truncate;
            }
            if (continueCurrencyStrip != null)
            {
                foreach (Transform badge in continueCurrencyStrip.transform)
                {
                    if (hasKit) UIStyleToolkit.ApplyPanelSurface(badge.GetComponent<Image>(), UIStyleToolkit.PanelSurface.CardWood);
                    else SetFlatImage(badge.GetComponent<Image>(), HomeSlate);
                }
            }

            var footer = card.Find("VersionFooter")?.GetComponent<TMP_Text>();
            if (footer != null)
            {
                footer.text = $"v{Application.version}";
                footer.color = new Color32(214, 198, 172, 255);
                footer.characterSpacing = 3f;
            }

            StyleHomeButton(coopButton, HomePaper, labelText: "COOPERATIVO");
            StyleHomeButton(friendsButton, HomePaper);
            StyleHomeButton(settingsButton, HomePaper);
            StyleHomeButton(quitButton, new Color32(255, 232, 226, 255), role: UIStyleToolkit.ButtonRole.Danger);
            UIStyleToolkit.AttachClickFeedback(card.parent);
            BuildHeroShowcaseCard(card.parent as RectTransform);
            FitHomeMenu();
        }

        private void LateUpdate() => FitHomeMenu();

        private void FitHomeMenu()
        {
            if (_menuCard == null || _menuCard.parent is not RectTransform area)
                return;

            Vector2 size = area.rect.size;
            if (size == _homeAreaSize)
                return;

            float scale = Mathf.Min(1f, size.x / 1080f, size.y / 860f);
            if (scale <= 0f)
                return;

            _homeAreaSize = size;
            _menuCard.localScale = new Vector3(scale, scale, 1f);
            if (_titleBanner != null)
                _titleBanner.localScale = _menuCard.localScale;
            if (_cloudBar != null)
                _cloudBar.localScale = _menuCard.localScale;
            if (_heroShowcaseCard != null)
            {
                bool wideEnough = size.x >= 1020f;
                _heroShowcaseCard.gameObject.SetActive(wideEnough);
                _heroShowcaseCard.localScale = _menuCard.localScale;
            }
        }

        private static void SetFlatImage(Image image, Color color)
        {
            if (image == null)
                return;

            image.sprite = null;
            image.color = color;
        }

        private static void StyleHomeButton(Button button, Color labelColor, bool primary = false, string labelText = null, UIStyleToolkit.ButtonRole? role = null)
        {
            if (button == null)
                return;

            if (UIStyleToolkit.GetKit()?.IsComplete == true)
            {
                var chosenRole = role ?? (primary ? UIStyleToolkit.ButtonRole.Primary : UIStyleToolkit.ClassifyButtonRole(button.name, labelText));
                UIStyleToolkit.ApplyKitButton(button, chosenRole);
                var lbl = button.transform.Find("Label")?.GetComponent<TMP_Text>();
                if (lbl != null)
                {
                    if (!lbl.enableAutoSizing)
                    {
                        lbl.fontSizeMax = lbl.fontSize;
                        lbl.fontSizeMin = Mathf.Min(14f, lbl.fontSize);
                        lbl.enableAutoSizing = true;
                    }
                    lbl.textWrappingMode = TextWrappingModes.NoWrap;
                    lbl.overflowMode = TextOverflowModes.Truncate;
                    if (labelText != null) lbl.text = labelText;
                }
                return;
            }

            SetFlatImage(button.targetGraphic as Image, Color.white);
            ColorBlock colors = button.colors;
            colors.normalColor = primary ? HomeGold : HomeSlate;
            colors.highlightedColor = primary ? new Color32(255, 228, 171, 255) : new Color32(69, 84, 111, 255);
            colors.selectedColor = colors.highlightedColor;
            colors.pressedColor = primary ? new Color32(222, 174, 100, 255) : HomeInk;
            colors.disabledColor = new Color32(33, 41, 59, 255);
            button.colors = colors;

            var label = button.transform.Find("Label")?.GetComponent<TMP_Text>();
            if (label != null)
            {
                label.color = primary ? HomeInk : labelColor;
                if (!label.enableAutoSizing)
                {
                    label.fontSizeMax = label.fontSize;
                    label.fontSizeMin = Mathf.Min(14f, label.fontSize);
                    label.enableAutoSizing = true;
                }
                label.textWrappingMode = TextWrappingModes.NoWrap;
                label.fontStyle |= FontStyles.Bold;
                if (labelText != null)
                    label.text = labelText;
            }
        }

        public void RefreshContinueButton()
        {
            bool hasSave = GameManager.Instance != null &&
                           GameManager.Instance.HasExistingSave() &&
                           GameManager.Instance.CurrentSaveData != null &&
                           GameManager.Instance.CurrentSaveData.HasAnyCreatedCharacter();

            if (continueButton != null)
            {
                continueButton.interactable = true;
            }
            StyleHomeButton(continueButton, HomePaper, true, hasSave ? "CONTINUAR" : "JUGAR");
            StyleHomeButton(newGameButton, HomePaper, false, "PERSONAJES");
            if (continueInfoText != null)
            {
                if (hasSave && GameManager.Instance.CurrentSaveData != null)
                {
                    PlayerSaveData d = GameManager.Instance.CurrentSaveData;
                    string arch = UIPlatformHints.FormatArchetypeNameEs(d.heroArchetype);
                    string name = string.IsNullOrWhiteSpace(d.heroName) ? arch : d.heroName;
                    int questsDone = d.completedQuestIds != null ? d.completedQuestIds.Count : 0;
                    if (continueGoldText != null || continueTokenText != null)
                    {
                        continueInfoText.text = $"{name} · Nv.{Mathf.Max(1, d.level)} · Misiones {questsDone}/5";
                        if (continueCurrencyStrip != null) continueCurrencyStrip.SetActive(true);
                        if (continueGoldText != null) continueGoldText.text = d.gold.ToString();
                        if (continueTokenText != null) continueTokenText.text = d.survivalTokens.ToString();
                    }
                    else
                    {
                        continueInfoText.text = $"{name} · {arch} (Nv.{Mathf.Max(1, d.level)}) · Misiones {questsDone}/5";
                    }
                }
                else
                {
                    continueInfoText.text = "Crea tu personaje y comienza tu aventura";
                    if (continueCurrencyStrip != null) continueCurrencyStrip.SetActive(false);
                }
            }
            RefreshHeroShowcaseCard();
        }

        private void SelectCreationArchetype(string archetype)
        {
            _pendingCreateArchetype = GameManager.NormalizeArchetype(archetype);
            if (slotPrimaryButtons == null || slotPrimaryButtons.Length == 0)
            {
                // Legacy fallback if 3-slot UI is not wired
                StartNewGameWithArchetype(_pendingCreateArchetype);
                return;
            }

            AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.8f);
            RefreshCharacterSlotsUI();
        }

        public void RefreshCharacterSlotsUI()
        {
            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            save?.EnsureCharacterSlotsInitialized(GameManager.Instance.HasCommittedProgress);

            if (selectedArchetypeHintText != null)
            {
                bool isMystic = _pendingCreateArchetype == "Mystic";
                selectedArchetypeHintText.text = isMystic
                    ? "Clase para ranura vacía: <color=#C59CFF><b>MÍSTICA</b></color> (HP 95 · DEF 8 · MP 70 · +Pico y Hacha de Madera)"
                    : "Clase para ranura vacía: <color=#8FD8FF><b>VANGUARDIA</b></color> (HP 120 · DEF 5 · ATK 10 · +Pico y Hacha de Madera)";
            }

            if (UIStyleToolkit.GetKit()?.IsComplete == true)
            {
                if (vanguardButton != null)
                    UIStyleToolkit.ApplyKitButton(vanguardButton, _pendingCreateArchetype == "Vanguard" ? UIStyleToolkit.ButtonRole.Primary : UIStyleToolkit.ButtonRole.Secondary, keepColorTint: true);
                if (mysticButton != null)
                    UIStyleToolkit.ApplyKitButton(mysticButton, _pendingCreateArchetype == "Mystic" ? UIStyleToolkit.ButtonRole.Primary : UIStyleToolkit.ButtonRole.Secondary, keepColorTint: true);
            }
            else
            {
                if (vanguardButton != null && vanguardButton.TryGetComponent(out Image vImg))
                {
                    vImg.color = _pendingCreateArchetype == "Vanguard"
                        ? new Color(0.24f, 0.56f, 0.88f, 1f)
                        : new Color(0.15f, 0.20f, 0.30f, 1f);
                }
                if (mysticButton != null && mysticButton.TryGetComponent(out Image mImg))
                {
                    mImg.color = _pendingCreateArchetype == "Mystic"
                        ? new Color(0.56f, 0.30f, 0.84f, 1f)
                        : new Color(0.15f, 0.20f, 0.30f, 1f);
                }
            }

            if (sharedTownBannerText != null)
            {
                int gold = save != null ? save.gold : 0;
                int tokens = save != null ? save.survivalTokens : 0;
                int gems = save != null ? save.gems : 0;
                int pets = save?.ownedPets != null ? save.ownedPets.Count : 0;
                int tabs = save != null
                    ? Mathf.Clamp(Mathf.Max(save.unlockedStorageTabs, save.unlockedBackpackTabs),
                        InventoryManager.InitialUnlockedStorageTabs, InventoryManager.StorageTabCount)
                    : InventoryManager.InitialUnlockedStorageTabs;
                int storage = tabs * InventoryManager.StorageSlotsPerTab;
                sharedTownBannerText.text = $"Villa 100% Compartida · Oro: {gold} · Tokens: {tokens} · Gemas: {gems} · Mascotas: {pets} · Baúl: {tabs}/{InventoryManager.StorageTabCount} pestañas ({storage}/{InventoryManager.StorageSize})";
            }

            int slotCount = slotPrimaryButtons != null ? slotPrimaryButtons.Length : 0;
            for (int i = 0; i < slotCount && i < PlayerSaveData.MaxCharacterSlots; i++)
            {
                CharacterSlotData slot = save != null ? save.GetCharacterSlot(i) : null;
                bool created = slot != null && slot.isCreated;
                bool isActive = created && save != null && save.activeCharacterSlot == i;

                if (slotPortraitImages != null && i < slotPortraitImages.Length && slotPortraitImages[i] != null)
                {
                    if (created)
                    {
                        Sprite sp = slot.heroArchetype == "Mystic" ? mysticSprite : vanguardSprite;
                        slotPortraitImages[i].enabled = sp != null;
                        slotPortraitImages[i].sprite = sp;
                        slotPortraitImages[i].color = Color.white;
                        slotPortraitImages[i].preserveAspect = true;
                    }
                    else
                    {
                        Sprite sp = _pendingCreateArchetype == "Mystic" ? mysticSprite : vanguardSprite;
                        slotPortraitImages[i].enabled = sp != null;
                        slotPortraitImages[i].sprite = sp;
                        slotPortraitImages[i].color = new Color(0.42f, 0.48f, 0.62f, 0.38f);
                        slotPortraitImages[i].preserveAspect = true;
                    }
                }

                if (slotTitleTexts != null && i < slotTitleTexts.Length && slotTitleTexts[i] != null)
                {
                    string activeTag = isActive ? " <color=#6CF29B>[ACTIVO]</color>" : string.Empty;
                    slotTitleTexts[i].text = created
                        ? $"{slot.heroName}{activeTag}"
                        : $"RANURA {i + 1} (VACÍA)";
                }

                if (slotDetailsTexts != null && i < slotDetailsTexts.Length && slotDetailsTexts[i] != null)
                {
                    if (created)
                    {
                        string arch = slot.heroArchetype == "Mystic" ? "Mística" : "Vanguardia";
                        int itemCount = CountNonEmptySlots(slot);
                        int eqCount = slot.equippedItems != null ? slot.equippedItems.Count : 0;
                        slotDetailsTexts[i].text = $"{arch} · Nv.{Mathf.Max(1, slot.level)}\nMochila: {itemCount} stacks · Equipo: {eqCount}";
                    }
                    else
                    {
                        slotDetailsTexts[i].text = "Comparte Baúl, Oro, Gemas,\nMascotas, Horno y Misiones.";
                    }
                }

                if (slotPrimaryLabels != null && i < slotPrimaryLabels.Length && slotPrimaryLabels[i] != null)
                {
                    slotPrimaryLabels[i].text = created ? "JUGAR" : "CREAR AQUÍ";
                }

                if (slotDeleteButtons != null && i < slotDeleteButtons.Length && slotDeleteButtons[i] != null)
                {
                    slotDeleteButtons[i].gameObject.SetActive(created);
                }

                if (slotDeleteLabels != null && i < slotDeleteLabels.Length && slotDeleteLabels[i] != null)
                {
                    slotDeleteLabels[i].text = (_pendingDeleteSlot == i) ? "¿BORRAR?" : "BORRAR";
                }
            }
        }

        private static int CountNonEmptySlots(CharacterSlotData slot)
        {
            if (slot?.inventory == null) return 0;
            int count = 0;
            for (int i = 0; i < slot.inventory.Count; i++)
            {
                if (!string.IsNullOrEmpty(slot.inventory[i].itemId) && slot.inventory[i].quantity > 0) count++;
            }
            return count;
        }

        private void HandleSlotPrimaryClicked(int slotIndex)
        {
            _pendingDeleteSlot = -1;
            if (GameManager.Instance == null) return;

            PlayerSaveData save = GameManager.Instance.CurrentSaveData;
            save?.EnsureCharacterSlotsInitialized(GameManager.Instance.HasCommittedProgress);
            CharacterSlotData slot = save != null ? save.GetCharacterSlot(slotIndex) : null;

            if (slot != null && slot.isCreated)
            {
                GameManager.Instance.SelectCharacterSlot(slotIndex);
                LoadAllSystemsFromSave(GameManager.Instance.CurrentSaveData);
                GameManager.Instance.SetState(GameState.TownHub);
                LoadTargetScene("02_TownHub");
                return;
            }

            string enteredName = newHeroNameInput != null ? newHeroNameInput.text : string.Empty;
            GameManager.Instance.CreateCharacterInSlot(slotIndex, enteredName, _pendingCreateArchetype);
            LoadAllSystemsFromSave(GameManager.Instance.CurrentSaveData);
            LoadTargetScene("02_TownHub");
        }

        private void HandleSlotDeleteClicked(int slotIndex)
        {
            if (GameManager.Instance == null) return;

            if (_pendingDeleteSlot != slotIndex)
            {
                _pendingDeleteSlot = slotIndex;
                RefreshCharacterSlotsUI();
                return;
            }

            _pendingDeleteSlot = -1;
            GameManager.Instance.DeleteCharacterSlot(slotIndex);
            RefreshContinueButton();
            RefreshCharacterSlotsUI();
        }

        public void StartNewGameWithArchetype(string archetype)
        {
            if (GameManager.Instance != null)
            {
                GameManager.Instance.StartNewGame(archetype);
                LoadAllSystemsFromSave(GameManager.Instance.CurrentSaveData);
            }

            LoadTargetScene("02_TownHub");
        }

        private static void LoadAllSystemsFromSave(PlayerSaveData save)
        {
            if (save == null) return;
            InventoryManager.Instance?.LoadFromPlayerData(save);
            if (EquipmentManager.Instance != null && InventoryManager.Instance != null)
            {
                EquipmentManager.Instance.LoadFromPlayerData(save, InventoryManager.Instance.ItemDatabase);
            }
            SmeltingSystem.Instance?.LoadFromPlayerData(save);
            PetHatchery.Instance?.LoadFromPlayerData(save);
            QuestManager.Instance?.LoadFromPlayerData(save);
            PixelFrontier.World.FarmingSystem.Instance?.LoadFromPlayerData(save);
            PixelFrontier.World.TownProgressionSystem.Instance?.LoadFromPlayerData(save);
            PixelFrontier.World.CodexAchievementSystem.Instance?.LoadFromPlayerData(save);
            ExtendedQuestTracker.Instance?.LoadFromPlayerData(save);
        }

        private void HandleContinueClicked()
        {
            if (GameManager.Instance == null || !GameManager.Instance.HasExistingSave())
            {
                OpenNewGamePanel();
                return;
            }
            GameManager.Instance.LoadGame();
            if (!GameManager.Instance.CurrentSaveData.HasAnyCreatedCharacter())
            {
                OpenNewGamePanel();
                return;
            }
            LoadAllSystemsFromSave(GameManager.Instance.CurrentSaveData);
            string scene = SceneLoader.ResolveContinueScene(GameManager.Instance.CurrentSaveData);
            GameManager.Instance.SetState(scene == "02_TownHub" ? GameState.TownHub : GameState.Exploring);
            LoadTargetScene(scene);
        }

        private void OpenNewGamePanel()
        {
            _pendingDeleteSlot = -1;
            if (UIModalManager.Instance != null && newGamePanel != null)
            {
                UIModalManager.Instance.OpenModal(newGamePanel);
                RefreshCharacterSlotsUI();
                return;
            }
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (coopLobbyPanel != null) coopLobbyPanel.SetActive(false);
            if (friendsPanel != null) friendsPanel.SetActive(false);
            if (newGamePanel != null)
            {
                newGamePanel.SetActive(true);
                UIStyleToolkit.ApplyModalTheme(newGamePanel.transform);
            }
            RefreshCharacterSlotsUI();
        }

        private void OpenCoopPanel()
        {
            if (UIModalManager.Instance != null && coopLobbyPanel != null)
            {
                UIModalManager.Instance.OpenModal(coopLobbyPanel);
                return;
            }
            if (newGamePanel != null) newGamePanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (friendsPanel != null) friendsPanel.SetActive(false);
            if (coopLobbyPanel != null) coopLobbyPanel.SetActive(true);
        }

        private void OpenFriendsPanel()
        {
            if (UIModalManager.Instance != null && friendsPanel != null)
            {
                UIModalManager.Instance.OpenModal(friendsPanel);
                return;
            }
            if (newGamePanel != null) newGamePanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
            if (coopLobbyPanel != null) coopLobbyPanel.SetActive(false);
            if (friendsPanel != null) friendsPanel.SetActive(true);
        }

        private void OpenSettingsPanel()
        {
            if (UIModalManager.Instance != null && settingsPanel != null)
            {
                UIModalManager.Instance.OpenModal(settingsPanel);
                RefreshControlModeLabel();
                return;
            }
            if (newGamePanel != null) newGamePanel.SetActive(false);
            if (coopLobbyPanel != null) coopLobbyPanel.SetActive(false);
            if (friendsPanel != null) friendsPanel.SetActive(false);
            if (settingsPanel != null)
            {
                settingsPanel.SetActive(true);
                UIStyleToolkit.ApplyModalTheme(settingsPanel.transform);
            }
            RefreshControlModeLabel();
        }

        private void HandleMusicVolumeChanged(float val)
        {
            PlayerPrefs.SetFloat(MusicVolumePrefKey, Mathf.Clamp01(val));
            PlayerPrefs.Save();
            if (AudioManager.Instance != null) AudioManager.Instance.SetMusicVolume(val);
        }

        private void HandleSfxVolumeChanged(float val)
        {
            PlayerPrefs.SetFloat(SfxVolumePrefKey, Mathf.Clamp01(val));
            PlayerPrefs.Save();
            if (AudioManager.Instance != null) AudioManager.Instance.SetSfxVolume(val);
        }

        private void ToggleControlMode()
        {
            int next = PlayerPrefs.GetInt(ControlModePrefKey, 0) == 0 ? 1 : 0;
            PlayerPrefs.SetInt(ControlModePrefKey, next);
            PlayerPrefs.Save();
            RefreshControlModeLabel();
        }

        private void RefreshControlModeLabel()
        {
            if (controlModeLabel == null) return;
            int mode = PlayerPrefs.GetInt(ControlModePrefKey, 0);
            controlModeLabel.text = mode == 0 ? "Controles: D-Pad Táctil" : "Controles: Joystick Flotante";
        }

        private static void LoadTargetScene(string sceneName)
        {
            if (SceneLoader.Instance != null)
            {
                SceneLoader.Instance.LoadScene(sceneName, useFade: true);
            }
            else
            {
                SceneManager.LoadScene(sceneName);
            }
        }

        private static void HandleQuitClicked()
        {
            Application.Quit();
        }

        private void BuildHeroShowcaseCard(RectTransform area)
        {
            if (area == null || _heroShowcaseCard != null) return;

            var cardGo = new GameObject("HeroShowcaseCard", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            cardGo.transform.SetParent(area, false);
            _heroShowcaseCard = cardGo.GetComponent<RectTransform>();
            _heroShowcaseCard.anchorMin = new Vector2(0f, 0.5f);
            _heroShowcaseCard.anchorMax = new Vector2(0f, 0.5f);
            _heroShowcaseCard.pivot = new Vector2(0f, 0.5f);
            _heroShowcaseCard.anchoredPosition = new Vector2(28f, -28f);
            _heroShowcaseCard.sizeDelta = new Vector2(290f, 340f);
            bool hasKit = UIStyleToolkit.GetKit()?.IsComplete == true;
            if (hasKit) UIStyleToolkit.ApplyPanelSurface(cardGo.GetComponent<UnityEngine.UI.Image>(), UIStyleToolkit.PanelSurface.WindowMain);
            else SetFlatImage(cardGo.GetComponent<UnityEngine.UI.Image>(), new Color32(19, 25, 41, 232));

            var borderGo = new GameObject("ShowcaseInner", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            borderGo.transform.SetParent(cardGo.transform, false);
            var bRt = borderGo.GetComponent<RectTransform>();
            bRt.anchorMin = Vector2.zero;
            bRt.anchorMax = Vector2.one;
            bRt.offsetMin = new Vector2(10f, 10f);
            bRt.offsetMax = new Vector2(-10f, -10f);
            var borderImg = borderGo.GetComponent<UnityEngine.UI.Image>();
            if (hasKit) borderImg.enabled = false;
            else SetFlatImage(borderImg, new Color32(34, 42, 62, 240));

            var portraitGo = new GameObject("HeroPortrait", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            portraitGo.transform.SetParent(borderGo.transform, false);
            var pRt = portraitGo.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.5f, 1f);
            pRt.anchorMax = new Vector2(0.5f, 1f);
            pRt.pivot = new Vector2(0.5f, 1f);
            pRt.anchoredPosition = new Vector2(0f, -12f);
            pRt.sizeDelta = new Vector2(92f, 92f);
            _showcasePortrait = portraitGo.GetComponent<UnityEngine.UI.Image>();
            _showcasePortrait.preserveAspect = true;
            _showcasePortrait.raycastTarget = false;

            _showcaseNameText = CreateShowcaseText(borderGo.transform, "HeroName", new Vector2(0f, -114f), 20f, HomeGold, TextAlignmentOptions.Center);
            _showcaseStatsText = CreateShowcaseText(borderGo.transform, "HeroStats", new Vector2(0f, -148f), 15f, HomePaper, TextAlignmentOptions.Top);
            _showcaseStatsText.rectTransform.sizeDelta = new Vector2(-20f, 64f);
            _showcaseEquipText = CreateShowcaseText(borderGo.transform, "HeroEquip", new Vector2(0f, -214f), 14f, new Color32(182, 212, 242, 255), TextAlignmentOptions.TopLeft);
            _showcaseEquipText.rectTransform.sizeDelta = new Vector2(-24f, 110f);

            RefreshHeroShowcaseCard();
        }

        private static TextMeshProUGUI CreateShowcaseText(Transform parent, string name, Vector2 pos, float size, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(-16f, 32f);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.overflowMode = TextOverflowModes.Truncate;
            tmp.raycastTarget = false;
            return tmp;
        }

        private void RefreshHeroShowcaseCard()
        {
            if (_heroShowcaseCard == null) return;
            PlayerSaveData d = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            bool hasSave = GameManager.Instance != null && GameManager.Instance.HasExistingSave() && d != null && d.HasAnyCreatedCharacter();

            if (!hasSave)
            {
                if (_showcasePortrait != null)
                {
                    _showcasePortrait.sprite = vanguardSprite;
                    _showcasePortrait.enabled = vanguardSprite != null;
                }
                if (_showcaseNameText != null) _showcaseNameText.text = "Nuevo Aventurero";
                if (_showcaseStatsText != null) _showcaseStatsText.text = "Vanguardia / Místico\nNv. 1 · 0 Oro";
                if (_showcaseEquipText != null) _showcaseEquipText.text = "Equipo:\n• Arma inicial\n• Sin armadura";
                return;
            }

            bool isMystic = string.Equals(d.heroArchetype, "Mystic", System.StringComparison.OrdinalIgnoreCase);
            if (_showcasePortrait != null)
            {
                Sprite sp = isMystic && mysticSprite != null ? mysticSprite : vanguardSprite;
                _showcasePortrait.sprite = sp;
                _showcasePortrait.enabled = sp != null;
            }

            string arch = UIPlatformHints.FormatArchetypeNameEs(d.heroArchetype);
            string heroName = string.IsNullOrWhiteSpace(d.heroName) ? arch : d.heroName;
            int questsDone = d.completedQuestIds != null ? d.completedQuestIds.Count : 0;

            if (_showcaseNameText != null) _showcaseNameText.text = $"{heroName}";
            if (_showcaseStatsText != null)
            {
                _showcaseStatsText.text = $"{arch} · Nv.{Mathf.Max(1, d.level)}\n" +
                                          $"Oro: {d.gold} · Misiones: {questsDone}/5";
            }

            if (_showcaseEquipText != null)
            {
                _showcaseEquipText.text = FormatEquippedSummary(d);
            }
        }

        private string FormatEquippedSummary(PlayerSaveData save)
        {
            if (save == null || save.equippedItems == null || save.equippedItems.Count == 0)
            {
                return "<b>Equipo actual:</b>\n• Sin equipamiento";
            }

            ItemDatabaseSO db = itemDatabase != null
                ? itemDatabase
                : (InventoryManager.Instance != null ? InventoryManager.Instance.ItemDatabase : null);

            string weapon = "Sin arma";
            string armor = "Sin armadura";
            for (int i = 0; i < save.equippedItems.Count; i++)
            {
                var eq = save.equippedItems[i];
                if (string.IsNullOrEmpty(eq.itemId)) continue;
                ItemDataSO item = db != null ? db.GetItemById(eq.itemId) : null;
                string nice = (item != null && !string.IsNullOrWhiteSpace(item.displayName))
                    ? item.displayName
                    : eq.itemId.Replace('_', ' ');
                if (eq.slotIndex == (int)EquipmentSlot.Weapon || eq.slotIndex == (int)EquipmentSlot.Tool)
                {
                    if (weapon == "Sin arma") weapon = nice;
                }
                else if (eq.slotIndex == (int)EquipmentSlot.Armor || eq.slotIndex == (int)EquipmentSlot.Helmet)
                {
                    if (armor == "Sin armadura") armor = nice;
                }
            }
            return $"<b>Equipo actual:</b>\n• Arma: {weapon}\n• Defensa: {armor}";
        }

        private void EnsureAccessibilitySettingsUI()
        {
            if (settingsPanel == null || _accessibilitySectionRoot != null) return;
            var area = settingsPanel.transform.Find("AccessibilitySection");
            if (area == null) return;
            _accessibilitySectionRoot = area.gameObject;
            var grid = area.GetComponent<GridLayoutGroup>();
            if (grid == null) grid = area.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(216f, 50f);
            grid.spacing = new Vector2(8f, 8f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.childAlignment = TextAnchor.MiddleCenter;

            _uiScaleValueText = CreateAccButton(_accessibilitySectionRoot.transform, "UiScaleBtn", () =>
            {
                float next = UIAccessibilitySettings.UiScale >= 1.20f ? 0.85f : UIAccessibilitySettings.UiScale + 0.15f;
                UIAccessibilitySettings.UiScale = next;
            });
            _textScaleValueText = CreateAccButton(_accessibilitySectionRoot.transform, "TextScaleBtn", () =>
            {
                float next = UIAccessibilitySettings.TextScale >= 1.30f ? 0.90f : UIAccessibilitySettings.TextScale + 0.15f;
                UIAccessibilitySettings.TextScale = next;
            });
            _opacityValueText = CreateAccButton(_accessibilitySectionRoot.transform, "OpacityBtn", () =>
            {
                float next = UIAccessibilitySettings.ControlsOpacity <= 0.45f ? 1.0f : UIAccessibilitySettings.ControlsOpacity - 0.20f;
                UIAccessibilitySettings.ControlsOpacity = next;
            });
            _leftHandedLabel = CreateAccButton(_accessibilitySectionRoot.transform, "LeftHandBtn", () =>
            {
                UIAccessibilitySettings.LeftHandedMode = !UIAccessibilitySettings.LeftHandedMode;
            });
            _hapticsLabel = CreateAccButton(_accessibilitySectionRoot.transform, "HapticsBtn", () =>
            {
                UIAccessibilitySettings.HapticsEnabled = !UIAccessibilitySettings.HapticsEnabled;
            });
            _shakeLabel = CreateAccButton(_accessibilitySectionRoot.transform, "ShakeBtn", () =>
            {
                UIAccessibilitySettings.ScreenShakeEnabled = !UIAccessibilitySettings.ScreenShakeEnabled;
            });
            _colorblindLabel = CreateAccButton(_accessibilitySectionRoot.transform, "SymbolsBtn", () =>
            {
                UIAccessibilitySettings.ColorblindSymbolsEnabled = !UIAccessibilitySettings.ColorblindSymbolsEnabled;
            });
            _offsetLabel = CreateAccButton(area, "OffsetYBtn", UIAccessibilitySettings.CycleControlsOffset);
            CreateAccButton(_accessibilitySectionRoot.transform, "ResetAccBtn", UIAccessibilitySettings.ResetToDefaults, "Restablecer");
            UIStyleToolkit.ApplyModalTheme(_accessibilitySectionRoot.transform);
            UIStyleToolkit.AttachClickFeedback(_accessibilitySectionRoot.transform);
        }

        private static TextMeshProUGUI CreateAccButton(Transform parent, string name, UnityEngine.Events.UnityAction onClick, string initial = "")
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.color = HomeSlate;
            var btn = go.GetComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            var lblGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblGo.transform.SetParent(go.transform, false);
            var lrt = lblGo.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(4f, 2f);
            lrt.offsetMax = new Vector2(-4f, -2f);
            var tmp = lblGo.GetComponent<TextMeshProUGUI>();
            tmp.text = initial;
            tmp.fontSize = 13f;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 10f;
            tmp.fontSizeMax = 14f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = HomePaper;
            tmp.raycastTarget = false;
            return tmp;
        }

        private void RefreshAccessibilityLabels()
        {
            if (_uiScaleValueText != null) _uiScaleValueText.text = $"Escala UI: {Mathf.RoundToInt(UIAccessibilitySettings.UiScale * 100f)}%";
            if (_textScaleValueText != null) _textScaleValueText.text = $"Texto: {Mathf.RoundToInt(UIAccessibilitySettings.TextScale * 100f)}%";
            if (_opacityValueText != null) _opacityValueText.text = $"Opacidad: {Mathf.RoundToInt(UIAccessibilitySettings.ControlsOpacity * 100f)}%";
            if (_leftHandedLabel != null) _leftHandedLabel.text = UIAccessibilitySettings.LeftHandedMode ? "Zurdo: SÍ" : "Zurdo: NO";
            if (_hapticsLabel != null) _hapticsLabel.text = UIAccessibilitySettings.HapticsEnabled ? "Vibración: SÍ" : "Vibración: NO";
            if (_shakeLabel != null) _shakeLabel.text = UIAccessibilitySettings.ScreenShakeEnabled ? "Sacudida: SÍ" : "Sacudida: NO";
            if (_offsetLabel != null) _offsetLabel.text = $"Altura táctil: {UIAccessibilitySettings.ControlsOffsetY:+0;-0;0}";
            if (_colorblindLabel != null) _colorblindLabel.text = UIAccessibilitySettings.ColorblindSymbolsEnabled ? "Símbolos: SÍ" : "Símbolos: NO";
        }
    }
}
