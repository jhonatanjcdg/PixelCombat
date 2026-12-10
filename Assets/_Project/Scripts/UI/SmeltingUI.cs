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
            ApplyCompactLayout();
            RelocateStatusTextToHeader();
            UIStyleToolkit.ApplyUniformModalTheme(this);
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

        private void ApplyCompactLayout()
        {
            if (transform is not RectTransform root) return;
            root.sizeDelta = new Vector2(960f, 500f);
            var left = transform.Find("LeftColumn") as RectTransform;
            var right = transform.Find("RightColumn") as RectTransform;
            if (left != null)
            {
                SetRegion(left, Vector2.zero, new Vector2(0.46f, 1f), new Vector2(16f, 16f), new Vector2(-4f, -56f));
                var resources = left.Find("ResourceChips");
                PlaceTop(resources, 15f, 38f, 66f, 12f);
                if (resources != null)
                {
                    if (resources.TryGetComponent<LayoutGroup>(out var resourceLayout)) resourceLayout.enabled = false;
                    for (int i = 0; i < resources.childCount; i++)
                    {
                        float start = (float)i / resources.childCount;
                        float end = (float)(i + 1) / resources.childCount;
                        SetRegion(resources.GetChild(i) as RectTransform, new Vector2(start, 0f),
                            new Vector2(end, 1f), new Vector2(3f, 1f), new Vector2(-3f, -1f));
                    }
                }
                PlaceTop(left.Find("CopperCard"), 68f, 165f, 12f, 12f);
                PlaceTop(left.Find("IronCard"), 245f, 165f, 12f, 12f);
                foreach (var label in left.GetComponentsInChildren<TextMeshProUGUI>(true))
                {
                    if (label.text is "+" or "->" or ">" or "→") SetTextSize(label, 12f, 17f);
                }
                if (furnaceFlameImage != null)
                {
                    SetRegion(furnaceFlameImage.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(14f, -57f), new Vector2(60f, -11f));
                    furnaceFlameImage.preserveAspect = true;
                }
            }

            if (right == null) return;
            SetRegion(right, new Vector2(0.46f, 0f), Vector2.one, new Vector2(4f, 16f), new Vector2(-16f, -56f));
            PlaceTop(right.Find("QueueSummary"), 8f, 28f, 12f, 12f);
            PlaceTop(right.Find("MainProgress"), 38f, 7f, 12f, 12f);
            SetTextSize(queueText, 13f, 18f);

            var queues = right.Find("ParallelQueues");
            PlaceTop(queues, 53f, 224f, 12f, 12f);
            if (queues != null && queues.TryGetComponent<LayoutGroup>(out var group)) group.enabled = false;
            if (queueSlotRoots != null)
            {
                for (int i = 0; i < queueSlotRoots.Length; i++)
                {
                    if (queueSlotRoots[i] == null) continue;
                    queueSlotRoots[i].SetActive(true);
                    var row = queueSlotRoots[i].transform;
                    PlaceTop(row, i * 45f, 41f, 0f, 0f);
                    if (row.TryGetComponent<Image>(out var rowImage)) ModalVisualTheme.ApplyMaterialChip(rowImage);
                    if (row.Find("Icon") is RectTransform icon)
                        SetRegion(icon, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                            new Vector2(8f, -12f), new Vector2(32f, 12f));
                    PlaceTop(row.Find("Label"), 2f, 25f, 42f, 8f);
                    PlaceTop(row.Find("Bar"), 31f, 5f, 42f, 8f);
                    if (queueSlotLabels != null && i < queueSlotLabels.Length)
                        SetTextSize(queueSlotLabels[i], 13f, 17f);
                }
            }

            var upgrade = right.Find("UpgradeCard") as RectTransform;
            if (upgrade != null)
            {
                SetRegion(upgrade, Vector2.zero, Vector2.right, new Vector2(12f, 12f), new Vector2(-12f, 140f));
                PlaceTop(levelBadgeText != null ? levelBadgeText.rectTransform : null, 6f, 24f, 10f, 10f);
                PlaceTop(currentStatsText != null ? currentStatsText.rectTransform : null, 32f, 24f, 10f, 10f);
                PlaceTop(upgradeCostText != null ? upgradeCostText.rectTransform : null, 57f, 28f, 10f, 10f);
                if (upgradeButton != null)
                    SetRegion(upgradeButton.transform as RectTransform, Vector2.zero, Vector2.right,
                        new Vector2(10f, 7f), new Vector2(-10f, 39f));
                SetTextSize(currentStatsText, 13f, 17f);
                SetTextSize(upgradeCostText, 13f, 17f);
            }
        }

        private static void PlaceTop(Transform target, float top, float height, float left, float right)
        {
            SetRegion(target as RectTransform, Vector2.up, Vector2.one,
                new Vector2(left, -top - height), new Vector2(-right, -top));
        }

        private static void SetRegion(RectTransform rect, Vector2 min, Vector2 max, Vector2 offsetMin, Vector2 offsetMax)
        {
            if (rect == null) return;
            rect.anchorMin = min;
            rect.anchorMax = max;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        private static void SetTextSize(TextMeshProUGUI text, float min, float max)
        {
            if (text == null) return;
            text.color = new Color32(248, 231, 205, 255);
            text.enableAutoSizing = true;
            text.fontSizeMin = min;
            text.fontSizeMax = max;
            text.overflowMode = TextOverflowModes.Truncate;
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
            SetTextSize(statusText, 13f, 17f);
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
                        string rName = job.Recipe != null && job.Recipe.resultItem != null ? job.Recipe.resultItem.displayName : "Lingote";
                        queueSlotLabels[i].text = $"{rName} ({rem:F1}s)";
                    }
                }
            }
        }
    }
}
