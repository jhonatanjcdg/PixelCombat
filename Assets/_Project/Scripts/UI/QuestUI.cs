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

        [SerializeField] private Button _quickAccessButton;
        [SerializeField] private TextMeshProUGUI _quickAccessLabel;
        [SerializeField] private Button _tutorialTabBtn;
        [SerializeField] private Button _extendedTabBtn;
        [SerializeField] private Button _prevExtBtn;
        [SerializeField] private Button _nextExtBtn;
        private bool _showingExtended;
        private int _extendedIndex;
        private IconRow _rewards;

        private void Awake()
        {
            if (_tutorialTabBtn != null) _tutorialTabBtn.onClick.AddListener(() => { _showingExtended = false; Refresh(); });
            if (_extendedTabBtn != null) _extendedTabBtn.onClick.AddListener(() => { _showingExtended = true; Refresh(); });
            if (_prevExtBtn != null) _prevExtBtn.onClick.AddListener(() => { _extendedIndex--; Refresh(); });
            if (_nextExtBtn != null) _nextExtBtn.onClick.AddListener(() => { _extendedIndex++; Refresh(); });
            if (_quickAccessButton != null) _quickAccessButton.onClick.AddListener(HandleQuickAccessClicked);
            UIStyleToolkit.ApplyUniformModalTheme(this);
            var kit = UIStyleToolkit.GetKit();
            IconUI.Action(claimButton, kit?.chest);
            IconUI.Action(_tutorialTabBtn, kit?.scroll);
            IconUI.Action(_extendedTabBtn, kit?.star);
            IconUI.Leading(whereToFindText, kit?.map, 32);
            if (rewardText != null) _rewards = new IconRow(rewardText.rectTransform, 30);
            if (rewardItemIcon != null) rewardItemIcon.gameObject.SetActive(false);
            if (closeButton != null) closeButton.onClick.AddListener(() => gameObject.SetActive(false));
            if (claimButton != null) claimButton.onClick.AddListener(HandleClaimClicked);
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

            if (_quickAccessButton != null) _quickAccessButton.gameObject.SetActive(false);
            if (_showingExtended)
            {
                RefreshExtendedView(save, inv);
                return;
            }
            SetExtendedNavVisible(false);

            if (qm == null)
            {
                ClearIcons();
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
                ClearIcons();
                if (claimButton != null) claimButton.interactable = false;
                if (claimButtonLabel != null) claimButtonLabel.text = "COMPLETADO";
                return;
            }

            if (titleText != null) titleText.text = $"Misión {current.questNumber}: {current.title}";
            if (descriptionText != null) descriptionText.text = current.description;

            string steps = Guide(current);
            string where = LocationHint(current);

            if (stepByStepText != null) stepByStepText.text = $"<color=#FFD84D><b>1. Objetivo:</b></color> {steps}";
            if (whereToFindText != null) whereToFindText.text = $"<color=#7EDBFF><b>2. Dónde:</b></color> {where}";

            bool ready = qm.AreObjectivesReady(current, inv);
            if (progressText != null)
            {
                string col = ready ? "#6CF29B" : "#FFE082";
                string status = ready ? "Objetivo cumplido" : "Progreso";
                progressText.text = $"<color={col}><b>3. {status}:</b> {qm.GetProgressSummary(current, inv)}</color>";
            }

            if (_quickAccessButton != null)
            {
                _quickAccessButton.gameObject.SetActive(true);
                if (_quickAccessLabel != null)
                {
                    _quickAccessLabel.text = current.objectiveType switch
                    {
                        QuestObjectiveType.ArtOfFurnace => "ABRIR HORNO",
                        QuestObjectiveType.FirstShelter => "IR A MESA",
                        _ => "VER PORTAL"
                    };
                }
            }

            ShowQuestIcons(current, inv);
            if (claimButton != null) claimButton.interactable = ready;
            if (claimButtonLabel != null) claimButtonLabel.text = ready ? "RECLAMAR RECOMPENSA" : "EN PROGRESO";
        }

        private void HandleClaimClicked()
        {
            if (_showingExtended)
            {
                var tracker = ExtendedQuestTracker.Instance;
                if (tracker != null && tracker.ExtendedQuests.Count > 0)
                {
                    int idx = Mathf.Clamp(_extendedIndex, 0, tracker.ExtendedQuests.Count - 1);
                    QuestDataSO q = tracker.ExtendedQuests[idx];
                    tracker.TryClaimReward(q, GameManager.Instance?.CurrentSaveData, InventoryManager.Instance);
                    Refresh();
                }
                return;
            }
            if (QuestManager.Instance != null)
            {
                QuestManager.Instance.TryCompleteCurrentQuest(InventoryManager.Instance);
            }
        }

        private static string CategoryName(QuestCategory category) => category switch
        {
            QuestCategory.Tutorial => "Tutorial",
            QuestCategory.Main => "Principal",
            QuestCategory.Side => "Secundaria",
            QuestCategory.HuntingContract => "Cacería",
            QuestCategory.Gathering => "Recolección",
            QuestCategory.Exploration => "Exploración",
            QuestCategory.Coop => "Cooperativo",
            QuestCategory.WeeklyChallenge => "Desafío semanal",
            _ => "Contrato"
        };

        private void RefreshExtendedView(PlayerSaveData save, InventoryManager inv)
        {
            SetExtendedNavVisible(true);
            var tracker = ExtendedQuestTracker.Instance;
            if (tracker == null || tracker.ExtendedQuests.Count == 0)
            {
                if (chainStatusText != null) chainStatusText.text = "Contratos";
                if (stepByStepText != null) stepByStepText.text = "Vuelve más tarde para consultar nuevos objetivos.";
                if (whereToFindText != null) whereToFindText.text = string.Empty;
                if (progressText != null) progressText.text = string.Empty;
                if (rewardText != null) rewardText.text = string.Empty;
                ClearIcons();
                if (claimButtonLabel != null) claimButtonLabel.text = "SIN CONTRATOS";
                if (titleText != null) titleText.text = "Contratos extendidos";
                if (descriptionText != null) descriptionText.text = "No hay misiones extendidas cargadas.";
                if (claimButton != null) claimButton.interactable = false;
                return;
            }

            _extendedIndex = ((_extendedIndex % tracker.ExtendedQuests.Count) + tracker.ExtendedQuests.Count) % tracker.ExtendedQuests.Count;
            QuestDataSO q = tracker.ExtendedQuests[_extendedIndex];
            ExtendedQuestProgressData prog = tracker.GetProgress(q.questId);

            int claimedCount = 0;
            for (int i = 0; i < tracker.ExtendedQuests.Count; i++)
            {
                if (tracker.GetProgress(tracker.ExtendedQuests[i].questId).claimed) claimedCount++;
            }
            if (chainStatusText != null) chainStatusText.text = $"Contratos Extendidos: {claimedCount}/{tracker.ExtendedQuests.Count} · ({_extendedIndex + 1}/{tracker.ExtendedQuests.Count})";
            if (titleText != null) titleText.text = $"{CategoryName(q.category)} · {q.title}";
            if (descriptionText != null) descriptionText.text = q.description;
            if (stepByStepText != null) stepByStepText.text = $"<color=#FFD84D><b>1. Objetivo:</b></color> {Guide(q)}";
            if (whereToFindText != null) whereToFindText.text = $"<color=#7EDBFF><b>2. Dónde:</b></color> {LocationHint(q)}";

            bool canClaim = tracker.CanClaim(q, inv);
            if (progressText != null)
            {
                string col = prog.claimed ? "#7EDBFF" : (canClaim ? "#6CF29B" : "#FFE082");
                string status = prog.claimed ? "Reclamada" : canClaim ? "Objetivo cumplido" : "Progreso";
                progressText.text = $"<color={col}><b>3. {status}:</b> {prog.currentCount}/{Mathf.Max(1, q.targetCount)}</color>";
            }
            ShowQuestIcons(q, inv);
            if (_quickAccessButton != null) _quickAccessButton.gameObject.SetActive(false);

            if (claimButton != null) claimButton.interactable = canClaim;
            if (claimButtonLabel != null) claimButtonLabel.text = prog.claimed ? "RECLAMADA" : (canClaim ? "RECLAMAR RECOMPENSA" : "EN PROGRESO");
        }

        private void SetExtendedNavVisible(bool visible)
        {
            if (_prevExtBtn != null) _prevExtBtn.gameObject.SetActive(visible);
            if (_nextExtBtn != null) _nextExtBtn.gameObject.SetActive(visible);
            if (_tutorialTabBtn != null && _tutorialTabBtn.TryGetComponent<Image>(out var tImg))
                tImg.color = !_showingExtended ? UIStyleToolkit.ReadyGreenTint : UIStyleToolkit.TabWoodInactiveTint;
            if (_extendedTabBtn != null && _extendedTabBtn.TryGetComponent<Image>(out var eImg))
                eImg.color = _showingExtended ? UIStyleToolkit.ReadyGreenTint : UIStyleToolkit.TabWoodInactiveTint;
        }

        private static string Guide(QuestDataSO quest)
        {
            if (quest == null) return string.Empty;
            string raw = !string.IsNullOrWhiteSpace(quest.stepByStepGuide)
                ? quest.stepByStepGuide
                : GetDefaultSteps(quest.objectiveType);
            raw = UIPlatformHints.FormatInteractPrompt(raw).Replace("Hotbar", "barra rápida").Replace("Tokens", "fichas").Replace('\n', ' ');
            return raw;
        }

        public static string GetConciseSteps(QuestDataSO quest)
        {
            string raw = Guide(quest);
            return raw.Length > 135 ? raw.Substring(0, 132).TrimEnd() + "..." : raw;
        }

        private static string LocationHint(QuestDataSO quest)
        {
            if (quest == null) return string.Empty;
            string raw = !string.IsNullOrWhiteSpace(quest.whereToFindHint)
                ? quest.whereToFindHint
                : GetDefaultWhere(quest.objectiveType);
            raw = UIPlatformHints.FormatInteractPrompt(raw).Replace("Hotbar", "barra rápida").Replace("Tokens", "fichas").Replace('\n', ' ');
            return raw;
        }

        public static string GetConciseWhere(QuestDataSO quest)
        {
            string raw = LocationHint(quest);
            return raw.Length > 110 ? raw.Substring(0, 107).TrimEnd() + "..." : raw;
        }

        private void HandleQuickAccessClicked()
        {
            QuestDataSO current = QuestManager.Instance != null ? QuestManager.Instance.GetCurrentQuest() : null;
            if (current == null) return;

            GameObject targetModal = null;
            if (current.objectiveType == QuestObjectiveType.ArtOfFurnace)
            {
                var smelt = FindAnyObjectByType<SmeltingUI>(FindObjectsInactive.Include);
                if (smelt != null) targetModal = smelt.gameObject;
            }
            else if (current.objectiveType == QuestObjectiveType.FirstShelter)
            {
                var combo = FindAnyObjectByType<CombinationUI>(FindObjectsInactive.Include);
                if (combo != null) targetModal = combo.gameObject;
            }
            if (targetModal == null)
            {
                var portal = FindAnyObjectByType<PortalSelectorUI>(FindObjectsInactive.Include);
                if (portal != null) targetModal = portal.gameObject;
            }

            if (targetModal != null)
            {
                if (UIModalManager.Instance != null) UIModalManager.Instance.OpenModal(targetModal);
                else { gameObject.SetActive(false); targetModal.SetActive(true); }
            }
            else
            {
                EventBus.Publish(new CoopToastMessageEvent(GetConciseWhere(current)));
            }
        }

        private static string GetDefaultSteps(QuestObjectiveType type)
        {
            return type switch
            {
                QuestObjectiveType.FirstShelter =>
                    "Equipa tu Hacha de Madera (barra rápida) y tala 1 Árbol; equipa tu Pico de Madera y pica 1 Roca; luego ve a la Mesa de Combinación y crea 1 Muro de Madera (Madera + Piedra).",
                QuestObjectiveType.GelatinHunt =>
                    "Derrota 10 Slimes y junta 10 Gelatinas en tu mochila. Vuelve aquí y pulsa Reclamar para recibir el Libro de Combinación I.",
                QuestObjectiveType.ArtOfFurnace =>
                    "1) Abre el Horno del Pueblo (libre desde el inicio) y funde 1 Lingote de Cobre (5 Mena Cobre + 1 Carbón). 2) Activa el Libro I en la barra rápida y combina 1 Pretzel en la Mesa.",
                QuestObjectiveType.ArenaBaptism =>
                    "Entra a la Arena desde el Altar de Portales, resiste las oleadas y derrota al Rey Slime de Praderas.",
                QuestObjectiveType.SurviveNightWithTraps =>
                    "Entra al modo Supervivencia, coloca al menos 2 trampas/muros desde la barra rápida durante el día y sobrevive la primera noche completa.",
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
                    "Altar de Portales del Pueblo -> pestaña 'Arena Praderas'. Lleva pociones en tu Fila 1 (barra rápida).",
                QuestObjectiveType.SurviveNightWithTraps =>
                    "Altar de Portales del Pueblo -> 'Supervivencia'. Craftea Muros de Madera o Trampas de Púas en la Mesa antes de entrar.",
                _ => "Explora los biomas desde el Altar de Portales del Pueblo."
            };
        }

        private void ClearIcons()
        {
            IconUI.Leading(stepByStepText, null);
            _rewards?.Layout();
            if (rewardGoldChip != null) rewardGoldChip.SetActive(false);
            if (rewardTokenChip != null) rewardTokenChip.SetActive(false);
        }

        private void ShowQuestIcons(QuestDataSO q, InventoryManager inventory)
        {
            var kit = UIStyleToolkit.GetKit();
            var target = q.requiredTurnInItem != null ? q.requiredTurnInItem : inventory?.ItemDatabase?.GetItemById(q.targetId);
            Sprite objective = target != null ? target.icon : q.targetId switch
            {
                "bat" => kit?.bat,
                "arctic_wolf" => kit?.wolf,
                "beetle" => kit?.beetle,
                "mushroom" => kit?.mushroom,
                "skeleton" => kit?.skeleton,
                "lava_elemental" => kit?.elemental,
                "inferno" => kit?.inferno,
                _ => q.objectiveType switch
                {
                    QuestObjectiveType.FirstShelter or QuestObjectiveType.UpgradeBuilding => kit?.hammer,
                    QuestObjectiveType.ArtOfFurnace => kit?.ingot,
                    QuestObjectiveType.GelatinHunt => kit?.slime,
                    QuestObjectiveType.DefeatBoss => kit?.boss,
                    QuestObjectiveType.ArenaBaptism or QuestObjectiveType.DefeatEnemies => kit?.sword,
                    QuestObjectiveType.SurviveNightWithTraps => kit?.trap,
                    QuestObjectiveType.ExploreBiome => kit?.map,
                    QuestObjectiveType.CoopSessionActivity => kit?.coop,
                    QuestObjectiveType.FeedOrLevelPet => kit?.food,
                    QuestObjectiveType.HarvestCrops => kit?.herb,
                    _ => kit?.scroll
                }
            };
            IconUI.Leading(stepByStepText, objective, 42);
            IconUI.Action(_quickAccessButton, q.objectiveType switch
            {
                QuestObjectiveType.ArtOfFurnace => kit?.furnace,
                QuestObjectiveType.FirstShelter => kit?.hammer,
                _ => kit?.map
            });

            if (rewardGoldChip != null) rewardGoldChip.SetActive(q.rewardGold > 0);
            if (rewardTokenChip != null) rewardTokenChip.SetActive(q.rewardSurvivalTokens > 0);
            if (rewardGoldCountText != null) rewardGoldCountText.text = $"+{q.rewardGold}";
            if (rewardTokenCountText != null) rewardTokenCountText.text = $"+{q.rewardSurvivalTokens}";
            if (_rewards == null) return;
            rewardText.text = string.Empty;
            _rewards.Add(kit?.chest, "<b>Recompensas</b>", UIStyleToolkit.GoldHeaderText);
            if (q.rewardItems != null)
            {
                for (int i = 0; i < q.rewardItems.Length; i++)
                {
                    var item = q.rewardItems[i];
                    if (item == null) continue;
                    int qty = q.rewardQuantities != null && i < q.rewardQuantities.Length ? Mathf.Max(1, q.rewardQuantities[i]) : 1;
                    _rewards.Add(item.icon, $"<b>x{qty}</b> {item.displayName}");
                }
            }
            if (q.rewardGems > 0) _rewards.Add(kit?.gem, $"+{q.rewardGems} gemas");
            if (rewardGoldChip == null && q.rewardGold > 0) _rewards.Add(kit?.gold, $"+{q.rewardGold} oro");
            if (rewardTokenChip == null && q.rewardSurvivalTokens > 0) _rewards.Add(kit?.token, $"+{q.rewardSurvivalTokens} fichas");
            _rewards.Layout();
        }
    }
}
