using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.Quests;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    public sealed class QuestUI : MonoBehaviour
    {
        [SerializeField] private Button closeButton;
        [SerializeField] private Button claimButton;
        [SerializeField] private TextMeshProUGUI claimButtonLabel;
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI descriptionText;
        [SerializeField] private TextMeshProUGUI stepByStepText;
        [SerializeField] private TextMeshProUGUI whereToFindText;
        [SerializeField] private TextMeshProUGUI progressText;
        [SerializeField] private TextMeshProUGUI rewardText;
        [SerializeField] private TextMeshProUGUI chainStatusText;

        [Header("Icon + Number Currency Strip & Rewards (v0.6.3+)")]
        [SerializeField] private TextMeshProUGUI playerGoldCountText;
        [SerializeField] private TextMeshProUGUI playerTokenCountText;
        [SerializeField] private TextMeshProUGUI playerGemCountText;
        [SerializeField] private GameObject rewardGoldChip;
        [SerializeField] private TextMeshProUGUI rewardGoldCountText;
        [SerializeField] private GameObject rewardTokenChip;
        [SerializeField] private TextMeshProUGUI rewardTokenCountText;
        [SerializeField] private Image rewardItemIcon;

        private void Awake()
        {
            ApplyCompactWoodTheme();
            UIStyleToolkit.ApplyUniformModalTheme(this, 0.88f);
            if (closeButton != null) closeButton.onClick.AddListener(() => gameObject.SetActive(false));
            if (claimButton != null) claimButton.onClick.AddListener(HandleClaimClicked);
        }

        private void ApplyCompactWoodTheme()
        {
            var rootRt = GetComponent<RectTransform>();
            if (rootRt != null) rootRt.sizeDelta = new Vector2(820f, 500f);

            var stepBox = transform.Find("StepByStepBox");
            if (stepBox != null)
            {
                var img = stepBox.GetComponent<Image>();
                if (img != null) img.color = UIStyleToolkit.WoodCardBg;
                var rt = stepBox.GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.anchoredPosition = new Vector2(0f, -192f);
                    rt.sizeDelta = new Vector2(760f, 84f);
                }
            }

            var whereBox = transform.Find("WhereToFindBox");
            if (whereBox != null)
            {
                var img = whereBox.GetComponent<Image>();
                if (img != null) img.color = UIStyleToolkit.WoodCardBg;
                var rt = whereBox.GetComponent<RectTransform>();
                if (rt != null)
                {
                    rt.anchoredPosition = new Vector2(0f, -284f);
                    rt.sizeDelta = new Vector2(760f, 48f);
                }
            }

            var prog = transform.Find("QuestProgress") as RectTransform;
            if (prog != null) prog.anchoredPosition = new Vector2(0f, -338f);
            var rew = transform.Find("QuestReward") as RectTransform;
            if (rew != null) rew.anchoredPosition = new Vector2(0f, -366f);
            var chips = transform.Find("QuestRewardChips") as RectTransform;
            if (chips != null) chips.anchoredPosition = new Vector2(0f, 76f);
            var claim = transform.Find("ClaimButton") as RectTransform;
            if (claim != null) claim.anchoredPosition = new Vector2(0f, 22f);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<QuestsUpdatedEvent>(OnQuestsUpdated);
            EventBus.Subscribe<InventoryChangedEvent>(OnInventoryChanged);
            EventBus.Subscribe<EconomyChangedEvent>(OnEconomyChanged);
            Refresh();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<QuestsUpdatedEvent>(OnQuestsUpdated);
            EventBus.Unsubscribe<InventoryChangedEvent>(OnInventoryChanged);
            EventBus.Unsubscribe<EconomyChangedEvent>(OnEconomyChanged);
        }

        private void OnQuestsUpdated(QuestsUpdatedEvent evt) => Refresh();
        private void OnInventoryChanged(InventoryChangedEvent evt) => Refresh();
        private void OnEconomyChanged(EconomyChangedEvent evt) => Refresh();

        public void Refresh()
        {
            QuestManager qm = QuestManager.Instance;
            InventoryManager inv = InventoryManager.Instance;

            PlayerSaveData save = GameManager.Instance != null ? GameManager.Instance.CurrentSaveData : null;
            if (playerGoldCountText != null) playerGoldCountText.text = (save != null ? save.gold : 0).ToString();
            if (playerTokenCountText != null) playerTokenCountText.text = (save != null ? save.survivalTokens : 0).ToString();
            if (playerGemCountText != null) playerGemCountText.text = (save != null ? save.gems : 0).ToString();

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
                chainStatusText.text = $"Progreso de Misiones del Pueblo: {doneCount}/{qm.QuestChain.Length}";
            }

            QuestDataSO current = qm.GetCurrentQuest();
            if (current == null)
            {
                if (titleText != null) titleText.text = "¡Todas las Misiones Completadas!";
                if (descriptionText != null) descriptionText.text = "Dominas Pixel Frontier. Ahora conquista Profundidades Ígneas para desbloquear el Arma Secundaria.";
                if (stepByStepText != null) stepByStepText.text = "Paso siguiente: Mejora tus Picos hasta Obsidiana, sube tu DEF sobre 100/150 y vence al jefe de Profundidades Ígneas.";
                if (whereToFindText != null) whereToFindText.text = "Dónde: Entra por el Altar de Portales del Pueblo (Biomas 2-6, Arena y Supervivencia).";
                if (progressText != null) progressText.text = "Estado: 5/5 Misiones completadas.";
                if (rewardText != null) rewardText.text = string.Empty;
                if (rewardGoldChip != null) rewardGoldChip.SetActive(false);
                if (rewardTokenChip != null) rewardTokenChip.SetActive(false);
                if (rewardItemIcon != null) rewardItemIcon.enabled = false;
                if (claimButton != null) claimButton.interactable = false;
                if (claimButtonLabel != null) claimButtonLabel.text = "COMPLETADO";
                return;
            }

            if (titleText != null) titleText.text = $"Misión {current.questNumber}: {current.title}";
            if (descriptionText != null) descriptionText.text = current.description;

            string steps = !string.IsNullOrWhiteSpace(current.stepByStepGuide)
                ? current.stepByStepGuide
                : GetDefaultSteps(current.objectiveType);
            string where = !string.IsNullOrWhiteSpace(current.whereToFindHint)
                ? current.whereToFindHint
                : GetDefaultWhere(current.objectiveType);

            if (stepByStepText != null) stepByStepText.text = $"<color=#FFD84D><b>1. Qué hacer:</b></color> {steps}";
            if (whereToFindText != null) whereToFindText.text = $"<color=#7EDBFF><b>2. Dónde conseguirlo:</b></color> {where}";

            bool ready = qm.AreObjectivesReady(current, inv);
            if (progressText != null)
            {
                string col = ready ? "#6CF29B" : "#FFE082";
                progressText.text = $"<color={col}><b>3. Progreso:</b> {qm.GetProgressSummary(current, inv)}</color>";
            }

            if (rewardText != null) rewardText.text = BuildRewardSummary(current, rewardGoldChip != null || rewardTokenChip != null);

            if (rewardGoldChip != null) rewardGoldChip.SetActive(current.rewardGold > 0);
            if (rewardGoldCountText != null) rewardGoldCountText.text = $"+{current.rewardGold}";
            if (rewardTokenChip != null) rewardTokenChip.SetActive(current.rewardSurvivalTokens > 0);
            if (rewardTokenCountText != null) rewardTokenCountText.text = $"+{current.rewardSurvivalTokens}";
            if (rewardItemIcon != null)
            {
                Sprite firstIcon = (current.rewardItems != null && current.rewardItems.Length > 0 && current.rewardItems[0] != null)
                    ? current.rewardItems[0].icon
                    : null;
                rewardItemIcon.enabled = firstIcon != null;
                rewardItemIcon.sprite = firstIcon;
                rewardItemIcon.preserveAspect = true;
            }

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

        private static string GetDefaultSteps(QuestObjectiveType type)
        {
            return type switch
            {
                QuestObjectiveType.FirstShelter =>
                    "Equipa tu Hacha de Madera (Hotbar) y tala 1 Árbol; equipa tu Pico de Madera y pica 1 Roca; luego ve a la Mesa de Combinación y crea 1 Muro de Madera (Madera + Piedra).",
                QuestObjectiveType.GelatinHunt =>
                    "Derrota 10 Slimes y junta 10 Gelatinas en tu mochila. Vuelve aquí y pulsa Reclamar para recibir el Libro de Combinación I.",
                QuestObjectiveType.ArtOfFurnace =>
                    "1) Abre el Horno del Pueblo (libre desde el inicio) y funde 1 Lingote de Cobre (5 Mena Cobre + 1 Carbón). 2) Activa el Libro I en la Hotbar y combina 1 Pretzel en la Mesa.",
                QuestObjectiveType.ArenaBaptism =>
                    "Entra a la Arena desde el Altar de Portales, resiste las oleadas y derrota al Rey Slime de Praderas.",
                QuestObjectiveType.SurviveNightWithTraps =>
                    "Entra al modo Supervivencia, coloca al menos 2 trampas/muros desde la Hotbar durante el día y sobrevive la primera noche completa.",
                _ => "Completa los objetivos indicados y vuelve con el Guía del Pueblo."
            };
        }

        private static string GetDefaultWhere(QuestObjectiveType type)
        {
            return type switch
            {
                QuestObjectiveType.FirstShelter =>
                    "Portal 'Praderas Verdes' (Exploración): los Árboles dan Madera y las Rocas dan Piedra. La Mesa está en el Pueblo.",
                QuestObjectiveType.GelatinHunt =>
                    "Portal 'Praderas Verdes' (Exploración) o Arena: los Slimes verdes sueltan Gelatina al caer.",
                QuestObjectiveType.ArtOfFurnace =>
                    "Mena de Cobre y Carbón salen picando Rocas/Vetas en Praderas Verdes y Bosques/Cuevas. El Horno y la Mesa están en el centro del Pueblo.",
                QuestObjectiveType.ArenaBaptism =>
                    "Altar de Portales del Pueblo → pestaña 'Arena Praderas'. Lleva pociones en tu Fila 1 (Hotbar).",
                QuestObjectiveType.SurviveNightWithTraps =>
                    "Altar de Portales del Pueblo → 'Supervivencia'. Craftea Muros de Madera o Trampas de Púas en la Mesa antes de entrar.",
                _ => "Explora los biomas desde el Altar de Portales del Pueblo."
            };
        }

        private static string BuildRewardSummary(QuestDataSO q, bool hasCurrencyChips)
        {
            string s = "4. Recompensas: ";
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
            if (!hasCurrencyChips && q.rewardGold > 0)
            {
                if (!first) s += " + ";
                s += $"{q.rewardGold} Oro";
                first = false;
            }
            if (!hasCurrencyChips && q.rewardSurvivalTokens > 0)
            {
                if (!first) s += " + ";
                s += $"{q.rewardSurvivalTokens} Tokens";
                first = false;
            }
            return first ? "4. Recompensas:" : s;
        }
    }
}
