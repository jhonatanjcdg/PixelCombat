using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Crafting;
using PixelFrontier.Inventory;
using TMPro;
using UnityEngine;

namespace PixelFrontier.UI
{
    public sealed class SmeltingUI : MonoBehaviour
    {
        [SerializeField] private RecipeDatabaseSO recipeDatabase;
        [SerializeField] private UnityEngine.UI.Button closeButton;
        [SerializeField] private UnityEngine.UI.Button copperSmeltButton;
        [SerializeField] private UnityEngine.UI.Button ironSmeltButton;
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private TextMeshProUGUI queueText;
        [SerializeField] private UnityEngine.UI.Image activeProgressFill;
        [SerializeField] private TextMeshProUGUI resourcesText;

        private SmeltingRecipeSO _copperRecipe;
        private SmeltingRecipeSO _ironRecipe;

        private void Awake()
        {
            if (closeButton != null) closeButton.onClick.AddListener(() => gameObject.SetActive(false));

            if (recipeDatabase != null)
            {
                _copperRecipe = recipeDatabase.GetSmeltingRecipeById("smelt_copper");
                _ironRecipe = recipeDatabase.GetSmeltingRecipeById("smelt_iron");
            }

            if (copperSmeltButton != null) copperSmeltButton.onClick.AddListener(() => TryStart(_copperRecipe));
            if (ironSmeltButton != null) ironSmeltButton.onClick.AddListener(() => TryStart(_ironRecipe));
        }

        private void OnEnable()
        {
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
            RefreshQueueVisual();
        }

        private void OnSmeltingUpdated(SmeltingUpdatedEvent evt)
        {
            if (!string.IsNullOrEmpty(evt.CompletedItemName) && statusText != null)
            {
                statusText.text = $"¡Lingote completado: {evt.CompletedItemName}!";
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

        private void Refresh()
        {
            InventoryManager inv = InventoryManager.Instance;
            if (resourcesText != null && inv != null)
            {
                int copper = inv.GetItemCount("copper_ore");
                int iron = inv.GetItemCount("iron_ore");
                int coal = inv.GetItemCount("coal");
                resourcesText.text = $"Mena Cobre: {copper}  |  Mena Hierro: {iron}  |  Carbón: {coal}";
            }
            RefreshQueueVisual();
        }

        private void RefreshQueueVisual()
        {
            SmeltingSystem sys = SmeltingSystem.Instance;
            if (sys == null || sys.Queue.Count == 0)
            {
                if (activeProgressFill != null) activeProgressFill.fillAmount = 0f;
                if (queueText != null) queueText.text = "Cola de fundición vacía.";
                return;
            }

            SmeltingJob active = sys.Queue[0];
            if (activeProgressFill != null) activeProgressFill.fillAmount = active.Progress;
            if (queueText != null)
            {
                string itemName = active.Recipe != null && active.Recipe.resultItem != null
                    ? active.Recipe.resultItem.displayName
                    : "Lingote";
                queueText.text = $"Fundiendo: {itemName} ({active.RemainingSeconds:F1} s)  |  En cola: {sys.Queue.Count}";
            }
        }
    }
}
