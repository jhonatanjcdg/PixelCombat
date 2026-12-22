using PixelFrontier.Core;
using PixelFrontier.Core.CloudSave;
using PixelFrontier.Crafting;
using PixelFrontier.Inventory;
using PixelFrontier.Pets;
using PixelFrontier.Quests;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Reusable Cloud Sync button, status indicator, and manual conflict dialog
    /// displayed in 01_MainMenu and inside PauseMenuUI (Phase 5B).
    /// </summary>
    public sealed class CloudSyncStatusUI : MonoBehaviour
    {
        [Header("Status Bar & Sync Button")]
        [SerializeField] private Button syncButton;
        [SerializeField] private TextMeshProUGUI syncButtonLabel;
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private Image statusDot;

        [Header("Manual Conflict Dialog")]
        [SerializeField] private GameObject conflictDialogRoot;
        [SerializeField] private TextMeshProUGUI conflictReasonText;
        [SerializeField] private TextMeshProUGUI localSummaryText;
        [SerializeField] private TextMeshProUGUI cloudSummaryText;
        [SerializeField] private Button keepLocalButton;
        [SerializeField] private Button useCloudButton;
        [SerializeField] private Button cancelConflictButton;

        [Header("Optional Refresh Targets")]
        [SerializeField] private MainMenuUI mainMenuUI;

        private bool _hooksRegistered;

        private void Awake()
        {
            var kit = UIStyleToolkit.GetKit();
            IconUI.Action(syncButton, kit?.coop);
            IconUI.Action(keepLocalButton, kit?.scroll);
            IconUI.Action(useCloudButton, kit?.coop);
            IconUI.Action(cancelConflictButton, kit?.exit);
            if (syncButton != null) syncButton.onClick.AddListener(HandleSyncClicked);
            if (keepLocalButton != null) keepLocalButton.onClick.AddListener(() => ResolveConflict(true));
            if (useCloudButton != null) useCloudButton.onClick.AddListener(() => ResolveConflict(false));
            if (cancelConflictButton != null) cancelConflictButton.onClick.AddListener(HideConflictDialog);

            if (conflictDialogRoot != null) conflictDialogRoot.SetActive(false);
            RegisterGameplaySaveHooks();
        }

        private void OnDestroy()
        {
            if (syncButton != null) syncButton.onClick.RemoveListener(HandleSyncClicked);
            if (cancelConflictButton != null) cancelConflictButton.onClick.RemoveListener(HideConflictDialog);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<CloudSyncStatusChangedEvent>(HandleStatusChanged);
            EventBus.Subscribe<CloudSyncConflictEvent>(HandleConflictDetected);

            CloudSaveManager mgr = CloudSaveManager.EnsureInstance();
            ApplyVisualState(mgr.CurrentState, mgr.StatusMessage);

            if (mgr.HasPendingConflict)
            {
                ShowConflictDialog(mgr.PendingLocalSave, mgr.PendingCloudSave, mgr.PendingConflictReport);
            }
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<CloudSyncStatusChangedEvent>(HandleStatusChanged);
            EventBus.Unsubscribe<CloudSyncConflictEvent>(HandleConflictDetected);
        }

        private void RegisterGameplaySaveHooks()
        {
            if (_hooksRegistered) return;
            _hooksRegistered = true;

            CloudSaveManager.OnCaptureLiveManagersToSave = save =>
            {
                if (save == null) return;
                InventoryManager.Instance?.SaveToPlayerData(save);
                EquipmentManager.Instance?.SaveToPlayerData(save);
                SmeltingSystem.Instance?.SaveToPlayerData(save);
                PetHatchery.Instance?.SaveToPlayerData(save);
                QuestManager.Instance?.SaveToPlayerData(save);
                PixelFrontier.World.FarmingSystem.Instance?.SaveToPlayerData(save);
                PixelFrontier.World.TownProgressionSystem.Instance?.SaveToPlayerData(save);
                PixelFrontier.Quests.ExtendedQuestTracker.Instance?.SaveToPlayerData(save);
            };

            CloudSaveManager.OnApplyDownloadedSaveToManagers = save =>
            {
                if (save == null) return;
                InventoryManager.Instance?.LoadFromPlayerData(save);
                if (EquipmentManager.Instance != null && InventoryManager.Instance != null)
                {
                    EquipmentManager.Instance.LoadFromPlayerData(save, InventoryManager.Instance.ItemDatabase);
                }
                SmeltingSystem.Instance?.LoadFromPlayerData(save);
                PetHatchery.Instance?.LoadFromPlayerData(save);
                QuestManager.Instance?.LoadFromPlayerData(save);
                PixelFrontier.World.FarmingSystem.Instance?.LoadFromPlayerData(save);
                PixelFrontier.World.TownProgressionSystem.Instance?.LoadFromPlayerData(save);
                PixelFrontier.World.CodexAchievementSystem.Instance?.LoadFromPlayerData(save);
                PixelFrontier.Quests.ExtendedQuestTracker.Instance?.LoadFromPlayerData(save);
                if (mainMenuUI != null)
                {
                    mainMenuUI.RefreshContinueButton();
                }
            };
        }

        private async void HandleSyncClicked()
        {
            CloudSaveManager mgr = CloudSaveManager.EnsureInstance();
            await mgr.SyncNowAsync();
            if (this == null) return;
            if (mainMenuUI != null)
            {
                mainMenuUI.RefreshContinueButton();
            }
        }

        private async void ResolveConflict(bool keepLocal)
        {
            HideConflictDialog();
            CloudSaveManager mgr = CloudSaveManager.EnsureInstance();
            await mgr.ResolvePendingConflictAsync(keepLocal);
            if (this == null) return;
            if (mainMenuUI != null)
            {
                mainMenuUI.RefreshContinueButton();
            }
        }

        private void HandleStatusChanged(CloudSyncStatusChangedEvent evt)
        {
            ApplyVisualState(evt.State, evt.Message);
        }

        private void HandleConflictDetected(CloudSyncConflictEvent evt)
        {
            ShowConflictDialog(evt.LocalSave, evt.CloudSave, evt.Report);
        }

        private void ShowConflictDialog(PlayerSaveData local, PlayerSaveData cloud, CloudConflictReport report)
        {
            if (conflictDialogRoot == null) return;
            var root = conflictDialogRoot.transform;
            ModalVisualTheme.ApplyOverlay(root, root.Find("ConflictCard") ?? root);
            UIModalManager.OpenPanel(conflictDialogRoot);
            if (conflictReasonText != null) conflictReasonText.text = report.Reason;
            if (localSummaryText != null) localSummaryText.text = $"LOCAL\n{CloudSaveConflictResolver.FormatSummary(local)}";
            if (cloudSummaryText != null) cloudSummaryText.text = $"NUBE\n{CloudSaveConflictResolver.FormatSummary(cloud)}";
        }

        public void HideConflictDialog()
        {
            if (UIModalManager.Instance != null) UIModalManager.Instance.CloseModal(conflictDialogRoot);
            else if (conflictDialogRoot != null) conflictDialogRoot.SetActive(false);
        }

        private void ApplyVisualState(CloudSyncState state, string message)
        {
            if (statusText != null)
            {
                statusText.text = string.IsNullOrEmpty(message) ? "Nube: Lista" : message;
            }
            if (syncButton != null)
            {
                syncButton.interactable = state != CloudSyncState.Syncing;
            }
            if (syncButtonLabel != null)
            {
                syncButtonLabel.text = state == CloudSyncState.Syncing ? "SYNC..." : (mainMenuUI != null ? "SINCRONIZAR NUBE" : "SYNC NUBE");
            }
            if (statusDot != null)
            {
                statusDot.color = state switch
                {
                    CloudSyncState.Synced => new Color(0.24f, 0.85f, 0.42f, 1f),
                    CloudSyncState.Syncing => new Color(0.35f, 0.72f, 1f, 1f),
                    CloudSyncState.ConflictPending => new Color(1f, 0.78f, 0.22f, 1f),
                    CloudSyncState.Error => new Color(0.95f, 0.34f, 0.34f, 1f),
                    CloudSyncState.OfflineUnavailable => new Color(0.62f, 0.66f, 0.74f, 1f),
                    _ => new Color(0.45f, 0.78f, 0.95f, 1f)
                };
            }
        }
    }
}
