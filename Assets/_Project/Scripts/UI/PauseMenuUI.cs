using PixelFrontier.Core;
using PixelFrontier.Crafting;
using PixelFrontier.Inventory;
using PixelFrontier.Pets;
using PixelFrontier.Quests;
using TMPro;
using UnityEngine;

namespace PixelFrontier.UI
{
    public sealed class PauseMenuUI : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.Button saveButton;
        [SerializeField] private UnityEngine.UI.Button closeButton;
        [SerializeField] private TextMeshProUGUI statusText;

        private void Awake()
        {
            if (saveButton != null) saveButton.onClick.AddListener(HandleSaveClicked);
            if (closeButton != null) closeButton.onClick.AddListener(() => gameObject.SetActive(false));
        }

        private void OnEnable()
        {
            if (statusText != null) statusText.text = string.Empty;
        }

        private void HandleSaveClicked()
        {
            if (GameManager.Instance == null)
            {
                if (statusText != null) statusText.text = "GameManager no disponible.";
                return;
            }

            PlayerSaveData save = GameManager.Instance.CurrentSaveData;
            if (save != null)
            {
                InventoryManager.Instance?.SaveToPlayerData(save);
                EquipmentManager.Instance?.SaveToPlayerData(save);
                SmeltingSystem.Instance?.SaveToPlayerData(save);
                PetHatchery.Instance?.SaveToPlayerData(save);
                QuestManager.Instance?.SaveToPlayerData(save);
            }

            SaveOperationResult res = GameManager.Instance.SaveGame();
            if (statusText != null)
            {
                statusText.text = res.Success ? "Partida guardada correctamente." : $"Error: {res.ErrorMessage}";
            }
        }
    }
}
