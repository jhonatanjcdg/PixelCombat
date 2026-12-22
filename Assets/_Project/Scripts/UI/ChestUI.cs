using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    public sealed class ChestUI : MonoBehaviour
    {
        [SerializeField] private TownChestLootConfigSO lootConfig;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button openSilverButton;
        [SerializeField] private Button openGoldButton;
        [SerializeField] private Button openMasterButton;

        [Header("Key Icon + Number Counters (v0.6.3)")]
        [SerializeField] private TextMeshProUGUI silverKeyCountText;
        [SerializeField] private TextMeshProUGUI goldKeyCountText;
        [SerializeField] private TextMeshProUGUI masterKeyCountText;
        [SerializeField] private TextMeshProUGUI keyCountsText; // Legacy fallback if assigned

        [Header("Chest Opening Flash & Reward Reveal")]
        [SerializeField] private TextMeshProUGUI resultText;
        [SerializeField] private Image lastRewardIcon;
        [SerializeField] private Image rewardCardBorder;
        [SerializeField] private Image openFlashOverlay;
        [SerializeField] private RectTransform[] chestCardRects;

        private TownChestSystem _system;
        private float _flashAlpha;
        private Color _flashColor = new(1f, 0.90f, 0.42f, 1f);
        private int _bouncingCardIndex = -1;
        private float _bounceTimer;

        private void Awake()
        {
            UIStyleToolkit.ApplyUniformModalTheme(this);
            _system = new TownChestSystem(lootConfig);
            BindKey(openSilverButton, ChestTier.Silver);
            BindKey(openGoldButton, ChestTier.Gold);
            BindKey(openMasterButton, ChestTier.Master);

            if (closeButton != null) closeButton.onClick.AddListener(() => gameObject.SetActive(false));
            if (openSilverButton != null) openSilverButton.onClick.AddListener(() => OpenChest(ChestTier.Silver));
            if (openGoldButton != null) openGoldButton.onClick.AddListener(() => OpenChest(ChestTier.Gold));
            if (openMasterButton != null) openMasterButton.onClick.AddListener(() => OpenChest(ChestTier.Master));
        }

        private void BindKey(Button card, ChestTier tier)
        {
            var icon = card != null ? card.transform.Find("OpenPill/CostKeyIcon")?.GetComponent<Image>() : null;
            var key = _system.GetRequiredKey(tier);
            if (icon == null || key == null || key.icon == null) return;
            icon.sprite = key.icon;
            icon.enabled = icon.preserveAspect = true;
        }

        private void OnEnable()
        {
            if (_system == null && lootConfig != null) _system = new TownChestSystem(lootConfig);
            EventBus.Subscribe<InventoryChangedEvent>(OnInventoryChanged);
            if (openFlashOverlay != null)
            {
                Color c = openFlashOverlay.color;
                c.a = 0f;
                openFlashOverlay.color = c;
                openFlashOverlay.raycastTarget = false;
            }
            RefreshKeyCounts();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<InventoryChangedEvent>(OnInventoryChanged);
            ResetCardScales();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;

            if (_flashAlpha > 0f && openFlashOverlay != null)
            {
                _flashAlpha = Mathf.MoveTowards(_flashAlpha, 0f, dt * 1.9f);
                Color c = _flashColor;
                c.a = _flashAlpha * 0.55f;
                openFlashOverlay.color = c;
            }

            if (_bounceTimer > 0f && chestCardRects != null &&
                _bouncingCardIndex >= 0 && _bouncingCardIndex < chestCardRects.Length &&
                chestCardRects[_bouncingCardIndex] != null)
            {
                _bounceTimer = Mathf.Max(0f, _bounceTimer - dt);
                float t = _bounceTimer / 0.35f;
                float scale = 1f + Mathf.Sin(t * Mathf.PI) * 0.04f;
                chestCardRects[_bouncingCardIndex].localScale = new Vector3(scale, scale, 1f);
                if (_bounceTimer <= 0f)
                {
                    chestCardRects[_bouncingCardIndex].localScale = Vector3.one;
                }
            }
        }

        private void OnInventoryChanged(InventoryChangedEvent evt) => RefreshKeyCounts();

        private void OpenChest(ChestTier tier)
        {
            if (_system == null && lootConfig != null) _system = new TownChestSystem(lootConfig);
            if (_system == null) return;

            bool opened = _system.TryOpenChest(tier, InventoryManager.Instance, out ItemDataSO rewardItem, out int quantity, out string msg);
            ItemDataSO key = _system.GetRequiredKey(tier);
            bool missingKey = !opened && key != null && InventoryManager.Instance != null
                && InventoryManager.Instance.GetItemCount(key) < 1;
            if (resultText != null)
                resultText.text = opened && rewardItem != null ? $"<b>x{quantity}</b>  {rewardItem.displayName}" : msg;

            if (lastRewardIcon != null)
            {
                lastRewardIcon.sprite = missingKey ? key.icon : rewardItem?.icon;
                lastRewardIcon.enabled = lastRewardIcon.sprite != null;
                lastRewardIcon.preserveAspect = true;
            }

            if (rewardCardBorder != null)
            {
                rewardCardBorder.color = rewardItem != null
                    ? UIStylePalette.GetRarityColor(rewardItem.rarity)
                    : UIStylePalette.EmptySlotBorder;
            }

            if (opened)
            {
                TriggerCelebration(tier);
            }

            RefreshKeyCounts();
        }

        private void TriggerCelebration(ChestTier tier)
        {
            _flashColor = tier switch
            {
                ChestTier.Silver => new Color(0.76f, 0.86f, 1.0f, 1f),
                ChestTier.Gold => new Color(1.0f, 0.86f, 0.30f, 1f),
                _ => new Color(0.82f, 0.44f, 1.0f, 1f)
            };
            _flashAlpha = 1f;
            _bouncingCardIndex = (int)tier;
            _bounceTimer = 0.35f;
            AudioManager.Instance?.PlaySFX(SfxId.ChestOpen, 1.0f);
            GameObject p = GameObject.FindWithTag("Player");
            if (p != null)
            {
                VFXManager.Instance?.SpawnChestOpen(p.transform.position, _flashColor);
            }
        }

        private void ResetCardScales()
        {
            _bounceTimer = 0f;
            _bouncingCardIndex = -1;
            if (chestCardRects == null) return;
            for (int i = 0; i < chestCardRects.Length; i++)
            {
                if (chestCardRects[i] != null) chestCardRects[i].localScale = Vector3.one;
            }
        }

        public void RefreshKeyCounts()
        {
            InventoryManager inv = InventoryManager.Instance;
            int silver = inv != null ? inv.GetItemCount("silver_key") : 0;
            int gold = inv != null ? inv.GetItemCount("gold_key") : 0;
            int master = inv != null ? inv.GetItemCount("master_key") : 0;

            if (silverKeyCountText != null) silverKeyCountText.text = silver.ToString();
            if (goldKeyCountText != null) goldKeyCountText.text = gold.ToString();
            if (masterKeyCountText != null) masterKeyCountText.text = master.ToString();

            if (keyCountsText != null)
            {
                keyCountsText.text = $"Plata: {silver}  |  Oro: {gold}  |  Maestro: {master}";
            }
        }
    }
}
