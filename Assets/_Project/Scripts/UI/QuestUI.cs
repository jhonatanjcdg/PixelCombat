using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.Quests;
using TMPro;
using UnityEngine;

namespace PixelFrontier.UI
{
    public sealed class QuestUI : MonoBehaviour
    {
        [SerializeField] private UnityEngine.UI.Button closeButton;
        [SerializeField] private UnityEngine.UI.Button claimButton;
        [SerializeField] private TextMeshProUGUI claimButtonLabel;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI descriptionText;
        [SerializeField] private TextMeshProUGUI progressText;
        [SerializeField] private TextMeshProUGUI rewardText;
        [SerializeField] private TextMeshProUGUI chainStatusText;

        private void Awake()
        {
            if (closeButton != null) closeButton.onClick.AddListener(() => gameObject.SetActive(false));
            if (claimButton != null) claimButton.onClick.AddListener(HandleClaimClicked);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<QuestsUpdatedEvent>(OnQuestsUpdated);
            EventBus.Subscribe<InventoryChangedEvent>(OnInventoryChanged);
            Refresh();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<QuestsUpdatedEvent>(OnQuestsUpdated);
            EventBus.Unsubscribe<InventoryChangedEvent>(OnInventoryChanged);
        }

        private void OnQuestsUpdated(QuestsUpdatedEvent evt) => Refresh();
        private void OnInventoryChanged(InventoryChangedEvent evt) => Refresh();

        public void Refresh()
        {
            QuestManager qm = QuestManager.Instance;
            InventoryManager inv = InventoryManager.Instance;

            if (qm == null)
            {
                if (titleText != null) titleText.text = "Misiones no disponibles";
                return;
            }

            if (chainStatusText != null && qm.QuestChain != null)
            {
                int doneCount = 0;
                for (int i = 0; i < qm.QuestChain.Length; i++)
                {
                    if (qm.QuestChain[i] != null && qm.IsQuestCompleted(qm.QuestChain[i].questId)) doneCount++;
                }
                chainStatusText.text = $"Progreso Tutorial: {doneCount}/{qm.QuestChain.Length}";
            }

            QuestDataSO current = qm.GetCurrentQuest();
            if (current == null)
            {
                if (titleText != null) titleText.text = "¡Tutorial Completado!";
                if (descriptionText != null) descriptionText.text = "Has dominado las bases de Pixel Frontier. Explora los 6 biomas, la Arena y Supervivencia.";
                if (progressText != null) progressText.text = "Todas las misiones completadas.";
                if (rewardText != null) rewardText.text = string.Empty;
                if (claimButton != null) claimButton.interactable = false;
                if (claimButtonLabel != null) claimButtonLabel.text = "COMPLETADO";
                return;
            }

            if (titleText != null) titleText.text = $"Misión {current.questNumber}: {current.title}";
            if (descriptionText != null) descriptionText.text = current.description;
            if (progressText != null) progressText.text = qm.GetProgressSummary(current, inv);
            if (rewardText != null) rewardText.text = BuildRewardSummary(current);

            bool ready = qm.AreObjectivesReady(current, inv);
            if (claimButton != null) claimButton.interactable = ready;
            if (claimButtonLabel != null) claimButtonLabel.text = ready ? "RECLAMAR RECOMPENSA" : "EN PROGRESO";
        }

        private void HandleClaimClicked()
        {
            if (QuestManager.Instance != null)
            {
                QuestManager.Instance.TryCompleteCurrentQuest(InventoryManager.Instance);
            }
        }

        private static string BuildRewardSummary(QuestDataSO q)
        {
            string s = "Recompensa: ";
            bool first = true;
            if (q.rewardItems != null)
            {
                for (int i = 0; i < q.rewardItems.Length; i++)
                {
                    if (q.rewardItems[i] == null) continue;
                    int qty = (q.rewardQuantities != null && i < q.rewardQuantities.Length) ? Mathf.Max(1, q.rewardQuantities[i]) : 1;
                    if (!first) s += " + ";
                    s += $"{qty}x {q.rewardItems[i].displayName}";
                    first = false;
                }
            }
            if (q.rewardGold > 0)
            {
                if (!first) s += " + ";
                s += $"{q.rewardGold} Oro";
                first = false;
            }
            if (q.rewardSurvivalTokens > 0)
            {
                if (!first) s += " + ";
                s += $"{q.rewardSurvivalTokens} Tokens";
                first = false;
            }
            if (q.unlocksSmelter)
            {
                if (!first) s += " + ";
                s += "Desbloquea Horno";
            }
            return s;
        }
    }
}
