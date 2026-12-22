using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Crafting;
using PixelFrontier.Inventory;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    public sealed class SmeltingUI : MonoBehaviour
    {
        [Header("Data & Buttons")]
        [SerializeField] private RecipeDatabaseSO recipeDatabase;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button copperSmeltButton;
        [SerializeField] private Button ironSmeltButton;
        [SerializeField] private Button upgradeButton;

        [Header("Visuals & Flame Animation (v0.8.0)")]
        [SerializeField] private Image furnaceFlameImage;
        [SerializeField] private Sprite[] furnaceFlameFrames;

        [Header("Status & Resource Chips")]
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private TextMeshProUGUI queueText;
        [SerializeField] private Image activeProgressFill;
        [SerializeField] private TextMeshProUGUI resourcesText;
        [SerializeField] private TextMeshProUGUI copperCountText;
        [SerializeField] private TextMeshProUGUI ironCountText;
        [SerializeField] private TextMeshProUGUI coalCountText;

        [Header("Parallel Queue Rows (up to 5)")]
        [SerializeField] private GameObject[] queueSlotRoots;
        [SerializeField] private Image[] queueSlotIcons;
        [SerializeField] private Image[] queueSlotFills;
        [SerializeField] private TextMeshProUGUI[] queueSlotLabels;

        [Header("Furnace Upgrade Card (Level 1 -> 5)")]
        [SerializeField] private TextMeshProUGUI levelBadgeText;
        [SerializeField] private TextMeshProUGUI currentStatsText;
        [SerializeField] private TextMeshProUGUI upgradeCostText;
        [SerializeField] private TextMeshProUGUI upgradeButtonText;

        private SmeltingRecipeSO _copperRecipe;
        private SmeltingRecipeSO _ironRecipe;
        private float _flameTimer;
        private IconRow _costs;
        private int _flameFrameIndex;

        private void Awake()
        {
            if (statusText != null) statusText.text = string.Empty;
            if (queueSlotRoots != null)
                foreach (var row in queueSlotRoots)
                    if (row != null && row.TryGetComponent<Image>(out var image)) ModalVisualTheme.ApplyMaterialChip(image);
            UIStyleToolkit.ApplyUniformModalTheme(this);
            var kit = UIStyleToolkit.GetKit();
            IconUI.Action(upgradeButton, kit?.hammer);
            if (upgradeCostText != null) _costs = new IconRow(upgradeCostText.rectTransform, 26);
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(() =>
                {
                    if (UIModalManager.Instance != null) UIModalManager.Instance.CloseModal(gameObject);
                    else gameObject.SetActive(false);
                });
            }

            if (recipeDatabase != null)
            {
                _copperRecipe = recipeDatabase.GetSmeltingRecipeById("smelt_copper");
                _ironRecipe = recipeDatabase.GetSmeltingRecipeById("smelt_iron");
                IconUI.Action(copperSmeltButton, _copperRecipe?.resultItem?.icon);
                IconUI.Action(ironSmeltButton, _ironRecipe?.resultItem?.icon);
            }

            if (copperSmeltButton != null) copperSmeltButton.onClick.AddListener(() => TryStart(_copperRecipe));
            if (ironSmeltButton != null) ironSmeltButton.onClick.AddListener(() => TryStart(_ironRecipe));
            if (upgradeButton != null) upgradeButton.onClick.AddListener(HandleUpgradeClicked);
        }

        private void OnEnable()
        {
            UIModalManager.Instance?.NotifyModalEnabled(gameObject);
            EventBus.Subscribe<SmeltingUpdatedEvent>(OnSmeltingUpdated);
            EventBus.Subscribe<InventoryChangedEvent>(OnInventoryChanged);
            Refresh();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<SmeltingUpdatedEvent>(OnSmeltingUpdated);
            EventBus.Unsubscribe<InventoryChangedEvent>(OnInventoryChanged);
        }

        private int _lastJobCount = -1;
        private int _lastCapacity;
        private int[] _slotTenths;
        private int _summaryTenths;

        private void Update()
        {
            AnimateFurnaceFlame();
            RefreshQueueVisual(force: false);
        }

        private void AnimateFurnaceFlame()
        {
            if (furnaceFlameImage == null || furnaceFlameFrames == null || furnaceFlameFrames.Length == 0) return;
            SmeltingSystem sys = SmeltingSystem.Instance;
            bool isActive = sys != null && sys.Queue.Count > 0;
            float interval = isActive ? 0.14f : 0.30f;

            _flameTimer += Time.unscaledDeltaTime;
            if (_flameTimer >= interval)
            {
                _flameTimer = 0f;
                _flameFrameIndex = (_flameFrameIndex + 1) % furnaceFlameFrames.Length;
                if (furnaceFlameFrames[_flameFrameIndex] != null)
                {
                    furnaceFlameImage.sprite = furnaceFlameFrames[_flameFrameIndex];
                }
            }
            furnaceFlameImage.color = isActive ? Color.white : new Color(0.85f, 0.72f, 0.62f, 0.85f);
        }

        private void OnSmeltingUpdated(SmeltingUpdatedEvent evt)
        {
            if (!string.IsNullOrEmpty(evt.CompletedItemName) && statusText != null)
            {
                statusText.text = $"Lingote completado: {evt.CompletedItemName}";
            }
            Refresh();
        }

        private void OnInventoryChanged(InventoryChangedEvent evt) => Refresh();

        private void TryStart(SmeltingRecipeSO recipe)
        {
            SmeltingSystem sys = SmeltingSystem.Instance;
            InventoryManager inv = InventoryManager.Instance;
            if (sys == null || inv == null || recipe == null) return;

            if (sys.StartSmelt(recipe, inv))
            {
                if (statusText != null) statusText.text = $"Fundiendo {recipe.resultItem.displayName}...";
            }
            else
            {
                if (statusText != null) statusText.text = $"Faltan materiales ({recipe.oreQuantity} Mena + {recipe.coalQuantity} Carbón).";
            }
            Refresh();
        }

        private void HandleUpgradeClicked()
        {
            SmeltingSystem sys = SmeltingSystem.Instance;
            InventoryManager inv = InventoryManager.Instance;
            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            if (sys == null || inv == null || save == null) return;

            if (sys.TryUpgradeSmelter(save, inv, out string msg))
            {
                if (statusText != null) statusText.text = msg;
            }
            else if (statusText != null)
            {
                statusText.text = msg;
            }
            Refresh();
        }

        public void Refresh()
        {
            InventoryManager inv = InventoryManager.Instance;
            int copper = inv != null ? inv.GetItemCount("copper_ore") : 0;
            int iron = inv != null ? inv.GetItemCount("iron_ore") : 0;
            int coal = inv != null ? inv.GetItemCount("coal") : 0;

            if (copperCountText != null) copperCountText.text = copper.ToString();
            if (ironCountText != null) ironCountText.text = iron.ToString();
            if (coalCountText != null) coalCountText.text = coal.ToString();

            if (resourcesText != null)
            {
                resourcesText.text = $"Cobre: {copper}  |  Hierro: {iron}  |  Carbón: {coal}";
            }

            RefreshUpgradeCard(inv);
            RefreshQueueVisual();
        }

        private void RefreshUpgradeCard(InventoryManager inv)
        {
            SmeltingSystem sys = SmeltingSystem.Instance;
            int lvl = sys != null ? sys.SmelterLevel : 1;
            float spd = sys != null ? sys.SpeedMultiplier : 1f;
            int slots = sys != null ? sys.MaxParallelSlots : 1;
            int dblPct = sys != null ? Mathf.RoundToInt(sys.DoubleIngotChance * 100f) : 0;

            if (levelBadgeText != null)
            {
                levelBadgeText.text = $"HORNO NV. {lvl} / {SmeltingSystem.MaxSmelterLevel}";
            }

            if (currentStatsText != null)
            {
                currentStatsText.text = $"Vel: {spd:0.##}x  |  Colas: {slots}  |  Doble Lingote: {dblPct}%";
            }

            SmelterUpgradeCost? costOpt = sys != null ? sys.GetNextUpgradeCost() : SmeltingSystem.GetUpgradeCostForLevel(lvl + 1);
            if (!costOpt.HasValue)
            {
                if (upgradeCostText != null) upgradeCostText.text = "Horno Maestro al nivel máximo.";
                _costs?.Layout();
                if (upgradeButton != null) upgradeButton.interactable = false;
                if (upgradeButtonText != null) upgradeButtonText.text = "NIVEL MÁXIMO";
                return;
            }

            SmelterUpgradeCost cost = costOpt.Value;
            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            int haveGold = save != null ? save.gold : 0;
            int haveMat = inv != null ? inv.GetItemCount(cost.MaterialItemId) : 0;

            if (upgradeCostText != null)
            {
                upgradeCostText.text = string.Empty;
                var item = inv?.ItemDatabase?.GetItemById(cost.MaterialItemId);
                _costs.Add(UIStyleToolkit.GetKit()?.gold, $"Oro  {haveGold}/{cost.GoldCost}");
                _costs.Add(item?.icon, $"{cost.MaterialDisplayName}  {haveMat}/{cost.MaterialQuantity}");
                _costs.Layout();
            }

            bool canAfford = sys != null && save != null && inv != null && sys.CanUpgradeSmelter(save, inv, out _);
            if (upgradeButton != null) upgradeButton.interactable = canAfford;
            if (upgradeButtonText != null) upgradeButtonText.text = $"MEJORAR A NV.{cost.TargetLevel}";
        }

        private void RefreshQueueVisual(bool force = true)
        {
            SmeltingSystem sys = SmeltingSystem.Instance;
            int totalJobs = sys != null ? sys.Queue.Count : 0;
            int maxParallel = sys != null ? sys.MaxParallelSlots : 1;

            force |= totalJobs != _lastJobCount || maxParallel != _lastCapacity;
            if (!force && totalJobs == 0) return;
            _lastJobCount = totalJobs;
            _lastCapacity = maxParallel;

            if (totalJobs == 0)
            {
                if (activeProgressFill != null) activeProgressFill.fillAmount = 0f;
                if (queueText != null) queueText.text = $"Horno libre · Capacidad: {maxParallel}";
            }
            else
            {
                SmeltingJob active = sys.Queue[0];
                float effRemaining = active.RemainingSeconds / Mathf.Max(0.1f, sys.SpeedMultiplier);
                if (activeProgressFill != null) activeProgressFill.fillAmount = active.Progress;
                int tenths = Mathf.RoundToInt(effRemaining * 10f);
                if (queueText != null && (force || tenths != _summaryTenths))
                {
                    _summaryTenths = tenths;
                    string itemName = active.Recipe != null && active.Recipe.resultItem != null
                        ? active.Recipe.resultItem.displayName
                        : "Lingote";
                    queueText.text = $"{itemName} · {effRemaining:F1} s · Activas: {Mathf.Min(totalJobs, maxParallel)}/{maxParallel} · Total: {totalJobs}";
                }
            }

            if (queueSlotRoots == null) return;
            if (_slotTenths == null || _slotTenths.Length != queueSlotRoots.Length)
                _slotTenths = new int[queueSlotRoots.Length];
            for (int i = 0; i < queueSlotRoots.Length; i++)
            {
                bool unlocked = i < maxParallel;
                bool hasJob = sys != null && i < totalJobs;
                if (force && queueSlotIcons != null && i < queueSlotIcons.Length && queueSlotIcons[i] != null)
                {
                    Sprite sp = hasJob && sys.Queue[i].Recipe != null && sys.Queue[i].Recipe.resultItem != null
                        ? sys.Queue[i].Recipe.resultItem.icon
                        : !unlocked ? UIStyleToolkit.GetKit()?.lockIcon : null;
                    queueSlotIcons[i].enabled = sp != null;
                    queueSlotIcons[i].sprite = sp;
                    queueSlotIcons[i].preserveAspect = true;
                }

                if (queueSlotFills != null && i < queueSlotFills.Length && queueSlotFills[i] != null)
                {
                    queueSlotFills[i].fillAmount = hasJob ? sys.Queue[i].Progress : 0f;
                }

                if (queueSlotLabels != null && i < queueSlotLabels.Length && queueSlotLabels[i] != null)
                {
                    if (!force && (!unlocked || !hasJob)) continue;
                    queueSlotLabels[i].color = unlocked || hasJob
                        ? new Color32(248, 231, 205, 255)
                        : new Color32(166, 154, 181, 255);
                    if (!unlocked)
                    {
                        queueSlotLabels[i].text = $"Ranura {i + 1} (Bloqueada)";
                    }
                    else if (!hasJob)
                    {
                        queueSlotLabels[i].text = $"Ranura {i + 1}: Libre";
                    }
                    else
                    {
                        SmeltingJob job = sys.Queue[i];
                        float rem = job.RemainingSeconds / Mathf.Max(0.1f, sys.SpeedMultiplier);
                        int tenths = Mathf.RoundToInt(rem * 10f);
                        if (!force && tenths == _slotTenths[i]) continue;
                        _slotTenths[i] = tenths;
                        string rName = job.Recipe != null && job.Recipe.resultItem != null ? job.Recipe.resultItem.displayName : "Lingote";
                        queueSlotLabels[i].text = $"{rName} ({rem:F1}s)";
                    }
                }
            }
        }
    }
}
