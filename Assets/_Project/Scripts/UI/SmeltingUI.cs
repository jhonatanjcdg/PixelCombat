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
        private int _flameFrameIndex;

        private void Awake()
        {
            UIStyleToolkit.ApplyUniformModalTheme(this, 0.88f);
            RelocateStatusTextToHeader();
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
            }

            if (copperSmeltButton != null) copperSmeltButton.onClick.AddListener(() => TryStart(_copperRecipe));
            if (ironSmeltButton != null) ironSmeltButton.onClick.AddListener(() => TryStart(_ironRecipe));
            if (upgradeButton != null) upgradeButton.onClick.AddListener(HandleUpgradeClicked);
        }

        private void RelocateStatusTextToHeader()
        {
            if (statusText == null) return;
            statusText.transform.SetParent(transform, false);
            var rt = statusText.GetComponent<RectTransform>();
            if (rt != null)
            {
                rt.anchorMin = new Vector2(0.46f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(1f, 1f);
                rt.anchoredPosition = new Vector2(-68f, -14f);
                rt.sizeDelta = new Vector2(-10f, 30f);
            }
            statusText.alignment = TextAlignmentOptions.MidlineRight;
            statusText.textWrappingMode = TextWrappingModes.NoWrap;
            statusText.overflowMode = TextOverflowModes.Truncate;
            statusText.text = string.Empty;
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

        private void Update()
        {
            AnimateFurnaceFlame();
            RefreshQueueVisual();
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
                upgradeCostText.text = $"Nv.{cost.TargetLevel}: {cost.GoldCost} Oro ({haveGold}) + {cost.MaterialQuantity}x {cost.MaterialDisplayName} ({haveMat})";
            }

            bool canAfford = sys != null && save != null && inv != null && sys.CanUpgradeSmelter(save, inv, out _);
            if (upgradeButton != null) upgradeButton.interactable = canAfford;
            if (upgradeButtonText != null) upgradeButtonText.text = $"MEJORAR A NV.{cost.TargetLevel}";
        }

        private void RefreshQueueVisual()
        {
            SmeltingSystem sys = SmeltingSystem.Instance;
            int totalJobs = sys != null ? sys.Queue.Count : 0;
            int maxParallel = sys != null ? sys.MaxParallelSlots : 1;

            if (totalJobs == 0)
            {
                if (activeProgressFill != null) activeProgressFill.fillAmount = 0f;
                if (queueText != null) queueText.text = $"Sin fundición activa (Capacidad paralela: {maxParallel}).";
            }
            else
            {
                SmeltingJob active = sys.Queue[0];
                float effRemaining = active.RemainingSeconds / Mathf.Max(0.1f, sys.SpeedMultiplier);
                if (activeProgressFill != null) activeProgressFill.fillAmount = active.Progress;
                if (queueText != null)
                {
                    string itemName = active.Recipe != null && active.Recipe.resultItem != null
                        ? active.Recipe.resultItem.displayName
                        : "Lingote";
                    queueText.text = $"Fundiendo: {itemName} ({effRemaining:F1} s) | Activas: {Mathf.Min(totalJobs, maxParallel)}/{maxParallel} (Total: {totalJobs})";
                }
            }

            if (queueSlotRoots == null) return;
            for (int i = 0; i < queueSlotRoots.Length; i++)
            {
                bool unlocked = i < maxParallel;
                bool hasJob = sys != null && i < totalJobs;
                if (queueSlotRoots[i] != null) queueSlotRoots[i].SetActive(unlocked || hasJob);

                if (queueSlotIcons != null && i < queueSlotIcons.Length && queueSlotIcons[i] != null)
                {
                    Sprite sp = hasJob && sys.Queue[i].Recipe != null && sys.Queue[i].Recipe.resultItem != null
                        ? sys.Queue[i].Recipe.resultItem.icon
                        : null;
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
                        string rName = job.Recipe != null && job.Recipe.resultItem != null ? job.Recipe.resultItem.displayName : "Lingote";
                        queueSlotLabels[i].text = $"{rName} ({rem:F1}s)";
                    }
                }
            }
        }
    }
}
