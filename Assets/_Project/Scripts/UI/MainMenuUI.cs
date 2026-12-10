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
        }

        private void OnDestroy()
        {
            if (musicVolumeSlider != null) musicVolumeSlider.onValueChanged.RemoveListener(HandleMusicVolumeChanged);
            if (sfxVolumeSlider != null) sfxVolumeSlider.onValueChanged.RemoveListener(HandleSfxVolumeChanged);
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

            SetFlatImage(card.GetComponent<Image>(), new Color32(166, 128, 76, 255));
            if (card.Find("Inner") is RectTransform inner)
            {
                inner.sizeDelta = new Vector2(-6f, -6f);
                SetFlatImage(inner.GetComponent<Image>(), HomeInk);
            }
            if (_titleBanner != null)
            {
                var bannerImage = _titleBanner.GetComponent<Image>();
                if (bannerImage != null)
                    bannerImage.enabled = false;
                var shadow = _titleBanner.Find("TitleShadow");
                if (shadow != null)
                    shadow.gameObject.SetActive(false);

                var title = _titleBanner.Find("TitleMain")?.GetComponent<TMP_Text>();
                if (title != null)
                {
                    title.color = HomeGold;
                    title.enableAutoSizing = false;
                    title.fontSize = 74f;
                    title.overflowMode = TextOverflowModes.Overflow;
                    title.characterSpacing = 5f;
                    title.fontStyle |= FontStyles.Bold;
                    title.rectTransform.anchoredPosition += Vector2.down * 22f;
                }

                var subtitle = _titleBanner.Find("TitleSub")?.GetComponent<TMP_Text>();
                if (subtitle != null)
                {
                    subtitle.color = HomePaper;
                    subtitle.characterSpacing = 9f;
                    subtitle.rectTransform.anchoredPosition += Vector2.down * 22f;
                }
            }

            SetFlatImage(_cloudBar != null ? _cloudBar.GetComponent<Image>() : null, HomeInk);
            if (_cloudBar != null)
                StyleHomeButton(_cloudBar.Find("CloudSyncBtn")?.GetComponent<Button>(), HomePaper);

            if (continueInfoText != null)
            {
                continueInfoText.color = HomePaper;
                continueInfoText.enableAutoSizing = true;
                continueInfoText.fontSizeMin = 16f;
                continueInfoText.fontSizeMax = 25f;
                continueInfoText.textWrappingMode = TextWrappingModes.NoWrap;
                continueInfoText.overflowMode = TextOverflowModes.Truncate;
            }
            if (continueCurrencyStrip != null)
            {
                foreach (Transform badge in continueCurrencyStrip.transform)
                    SetFlatImage(badge.GetComponent<Image>(), HomeSlate);
            }

            var footer = card.Find("VersionFooter")?.GetComponent<TMP_Text>();
            if (footer != null)
            {
                footer.text = $"v{Application.version}";
                footer.color = new Color32(174, 185, 201, 255);
                footer.characterSpacing = 3f;
            }

            StyleHomeButton(coopButton, HomePaper, labelText: "COOPERATIVO");
            StyleHomeButton(friendsButton, HomePaper);
            StyleHomeButton(settingsButton, HomePaper);
            StyleHomeButton(quitButton, new Color32(231, 198, 192, 255));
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
        }

        private static void SetFlatImage(Image image, Color color)
        {
            if (image == null)
                return;

            image.sprite = null;
            image.color = color;
        }

        private static void StyleHomeButton(Button button, Color labelColor, bool primary = false, string labelText = null)
        {
            if (button == null)
                return;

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
                continueButton.interactable = hasSave;
            }
            StyleHomeButton(continueButton, new Color32(171, 184, 204, 255), hasSave, "CONTINUAR");
            StyleHomeButton(newGameButton, HomePaper, !hasSave, hasSave ? "PERSONAJES" : "CREAR PERSONAJE");
            if (continueInfoText != null)
            {
                if (hasSave && GameManager.Instance.CurrentSaveData != null)
                {
                    PlayerSaveData d = GameManager.Instance.CurrentSaveData;
                    string arch = d.heroArchetype == "Mystic" ? "Mística" : "Vanguardia";
                    string name = string.IsNullOrWhiteSpace(d.heroName) ? arch : d.heroName;
                    if (continueGoldText != null || continueTokenText != null)
                    {
                        continueInfoText.text = $"{name} (Nv.{Mathf.Max(1, d.level)})";
                        if (continueCurrencyStrip != null) continueCurrencyStrip.SetActive(true);
                        if (continueGoldText != null) continueGoldText.text = d.gold.ToString();
                        if (continueTokenText != null) continueTokenText.text = d.survivalTokens.ToString();
                    }
                    else
                    {
                        continueInfoText.text = $"Partida: {name} · {arch} (Nv.{Mathf.Max(1, d.level)})";
                    }
                }
                else
                {
                    continueInfoText.text = "Crea tu primer personaje";
                    if (continueCurrencyStrip != null) continueCurrencyStrip.SetActive(false);
                }
            }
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

            if (sharedTownBannerText != null)
            {
                int gold = save != null ? save.gold : 0;
                int tokens = save != null ? save.survivalTokens : 0;
                int gems = save != null ? save.gems : 0;
                int pets = save?.ownedPets != null ? save.ownedPets.Count : 0;
                int storage = save != null ? save.unlockedStorageSlots : 24;
                sharedTownBannerText.text = $"Villa 100% Compartida · Oro: {gold} · Tokens: {tokens} · Gemas: {gems} · Mascotas: {pets} · Baúl: {storage}/48";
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
        }

        private void HandleContinueClicked()
        {
            if (GameManager.Instance == null || !GameManager.Instance.HasExistingSave()) return;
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
            if (newGamePanel != null) newGamePanel.SetActive(true);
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
            if (settingsPanel != null) settingsPanel.SetActive(true);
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
    }
}
