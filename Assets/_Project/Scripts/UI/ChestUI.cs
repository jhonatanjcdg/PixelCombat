using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using TMPro;
using UnityEngine;

namespace PixelFrontier.UI
{
    public sealed class ChestUI : MonoBehaviour
    {
        [SerializeField] private TownChestLootConfigSO lootConfig;
        [SerializeField] private UnityEngine.UI.Button closeButton;
        [SerializeField] private UnityEngine.UI.Button openSilverButton;
        [SerializeField] private UnityEngine.UI.Button openGoldButton;
        [SerializeField] private UnityEngine.UI.Button openMasterButton;
        [SerializeField] private TextMeshProUGUI keyCountsText;
        [SerializeField] private TextMeshProUGUI resultText;
        [SerializeField] private UnityEngine.UI.Image lastRewardIcon;

        private TownChestSystem _system;

        private void Awake()
        {
            _system = new TownChestSystem(lootConfig);

            if (closeButton != null) closeButton.onClick.AddListener(() => gameObject.SetActive(false));
            if (openSilverButton != null) openSilverButton.onClick.AddListener(() => OpenChest(ChestTier.Silver));
            if (openGoldButton != null) openGoldButton.onClick.AddListener(() => OpenChest(ChestTier.Gold));
            if (openMasterButton != null) openMasterButton.onClick.AddListener(() => OpenChest(ChestTier.Master));
        }

        private void OnEnable()
        {
            if (_system == null && lootConfig != null) _system = new TownChestSystem(lootConfig);
            EventBus.Subscribe<InventoryChangedEvent>(OnInventoryChanged);
            RefreshKeyCounts();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<InventoryChangedEvent>(OnInventoryChanged);
        }

        private void OnInventoryChanged(InventoryChangedEvent evt) => RefreshKeyCounts();

        private void OpenChest(ChestTier tier)
        {
            if (_system == null && lootConfig != null) _system = new TownChestSystem(lootConfig);
            if (_system == null) return;

            _system.TryOpenChest(tier, InventoryManager.Instance, out ItemDataSO rewardItem, out _, out string msg);
            if (resultText != null) resultText.text = msg;
            if (lastRewardIcon != null)
            {
                lastRewardIcon.enabled = rewardItem != null && rewardItem.icon != null;
                lastRewardIcon.sprite = rewardItem != null ? rewardItem.icon : null;
                lastRewardIcon.preserveAspect = true;
            }
            RefreshKeyCounts();
        }

        public void RefreshKeyCounts()
        {
            if (keyCountsText == null) return;
            InventoryManager inv = InventoryManager.Instance;
            int silver = inv != null ? inv.GetItemCount("silver_key") : 0;
            int gold = inv != null ? inv.GetItemCount("gold_key") : 0;
            int master = inv != null ? inv.GetItemCount("master_key") : 0;
            keyCountsText.text = $"Llaves — Plata: {silver}  |  Oro: {gold}  |  Maestro: {master}";
        }
    }
}
