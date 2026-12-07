using System.Collections.Generic;
using PixelFrontier.Core;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PixelFrontier.Multiplayer
{
    /// <summary>
    /// Co-op Multiplayer Lobby panel inside SafeAreaFitter for 01_MainMenu and 02_TownHub.
    /// Allows creating Public/Private rooms (up to 4 players), joining by 6-char code or public list,
    /// viewing all 4 player slots, copying room code, starting/leaving, and displaying clean offline messages.
    /// </summary>
    public sealed class CoopLobbyUI : MonoBehaviour
    {
        [Header("Header & Status")]
        [SerializeField] private TextMeshProUGUI statusBannerText;
        [SerializeField] private TextMeshProUGUI roomCodeDisplayText;
        [SerializeField] private TextMeshProUGUI difficultyInfoText;
        [SerializeField] private Button closeButton;

        [Header("Create & Join Controls")]
        [SerializeField] private TMP_InputField playerNameInput;
        [SerializeField] private TMP_InputField roomCodeInput;
        [SerializeField] private Button privacyToggleButton;
        [SerializeField] private TextMeshProUGUI privacyToggleLabel;
        [SerializeField] private Button createRoomButton;
        [SerializeField] private Button joinByCodeButton;
        [SerializeField] private Button refreshRoomsButton;

        [Header("Active Room Actions")]
        [SerializeField] private Button copyCodeButton;
        [SerializeField] private Button startOrPlayButton;
        [SerializeField] private TextMeshProUGUI startOrPlayLabel;
        [SerializeField] private Button leaveRoomButton;
        [SerializeField] private Button openFriendsButton;
        [SerializeField] private GameObject friendsPanel;

        [Header("4 Player Slots")]
        [SerializeField] private TextMeshProUGUI[] playerSlotLabels;
        [SerializeField] private Button[] playerSlotAddFriendButtons;
        [SerializeField] private TextMeshProUGUI[] playerSlotAddFriendLabels;

        [Header("Public Room List (Up to 4 Quick Rows)")]
        [SerializeField] private Button[] publicRoomButtons;
        [SerializeField] private TextMeshProUGUI[] publicRoomLabels;

        private bool _createPrivate = true;
        private readonly List<string> _visiblePublicLobbyIds = new(4);

        private void Awake()
        {
            if (closeButton != null) closeButton.onClick.AddListener(ClosePanel);
            if (privacyToggleButton != null) privacyToggleButton.onClick.AddListener(TogglePrivacy);
            if (createRoomButton != null) createRoomButton.onClick.AddListener(HandleCreateRoomClicked);
            if (joinByCodeButton != null) joinByCodeButton.onClick.AddListener(HandleJoinByCodeClicked);
            if (refreshRoomsButton != null) refreshRoomsButton.onClick.AddListener(HandleRefreshPublicRoomsClicked);
            if (copyCodeButton != null) copyCodeButton.onClick.AddListener(HandleCopyCodeClicked);
            if (startOrPlayButton != null) startOrPlayButton.onClick.AddListener(HandleStartOrPlayClicked);
            if (leaveRoomButton != null) leaveRoomButton.onClick.AddListener(HandleLeaveClicked);
            if (openFriendsButton != null) openFriendsButton.onClick.AddListener(HandleOpenFriendsClicked);

            if (publicRoomButtons != null)
            {
                for (int i = 0; i < publicRoomButtons.Length; i++)
                {
                    int idx = i;
                    if (publicRoomButtons[i] != null)
                    {
                        publicRoomButtons[i].onClick.AddListener(() => HandleJoinPublicRoomRow(idx));
                    }
                }
            }

            if (playerSlotAddFriendButtons != null)
            {
                for (int i = 0; i < playerSlotAddFriendButtons.Length; i++)
                {
                    int idx = i;
                    if (playerSlotAddFriendButtons[i] != null)
                    {
                        playerSlotAddFriendButtons[i].onClick.AddListener(() => HandleAddFriendFromSlotClicked(idx));
                    }
                }
            }
        }

        private void OnEnable()
        {
            EventBus.Subscribe<CoopSessionStateChangedEvent>(HandleSessionChanged);
            EventBus.Subscribe<CoopDifficultyScaleChangedEvent>(HandleDifficultyChanged);
            EventBus.Subscribe<FriendsChangedEvent>(HandleFriendsChanged);

            if (playerNameInput != null && string.IsNullOrWhiteSpace(playerNameInput.text))
            {
                string defaultName = GameManager.Instance?.CurrentSaveData != null &&
                                     !string.IsNullOrWhiteSpace(GameManager.Instance.CurrentSaveData.heroName)
                    ? GameManager.Instance.CurrentSaveData.heroName
                    : "Aventurero";
                playerNameInput.text = defaultName;
            }

            RefreshAllUI();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<CoopSessionStateChangedEvent>(HandleSessionChanged);
            EventBus.Unsubscribe<CoopDifficultyScaleChangedEvent>(HandleDifficultyChanged);
            EventBus.Unsubscribe<FriendsChangedEvent>(HandleFriendsChanged);
        }

        public void OpenPanel()
        {
            gameObject.SetActive(true);
            RefreshAllUI();
        }

        public void ClosePanel()
        {
            gameObject.SetActive(false);
        }

        private void TogglePrivacy()
        {
            _createPrivate = !_createPrivate;
            RefreshPrivacyLabel();
        }

        private async void HandleCreateRoomClicked()
        {
            CoopSessionManager mgr = CoopSessionManager.EnsureInstance();
            string pName = playerNameInput != null ? playerNameInput.text : "Aventurero";
            SaveHeroName(pName);
            await mgr.CreateRoomAsync($"Sala de {pName}", _createPrivate, pName);
            RefreshAllUI();
        }

        private async void HandleJoinByCodeClicked()
        {
            CoopSessionManager mgr = CoopSessionManager.EnsureInstance();
            string code = roomCodeInput != null ? roomCodeInput.text : string.Empty;
            string pName = playerNameInput != null ? playerNameInput.text : "Aventurero";
            SaveHeroName(pName);
            await mgr.JoinRoomByCodeAsync(code, pName);
            RefreshAllUI();
        }

        private async void HandleRefreshPublicRoomsClicked()
        {
            CoopSessionManager mgr = CoopSessionManager.EnsureInstance();
            await mgr.RefreshPublicRoomsAsync();
            RefreshAllUI();
        }

        private async void HandleJoinPublicRoomRow(int index)
        {
            if (index < 0 || index >= _visiblePublicLobbyIds.Count) return;
            CoopSessionManager mgr = CoopSessionManager.EnsureInstance();
            string pName = playerNameInput != null ? playerNameInput.text : "Aventurero";
            SaveHeroName(pName);
            await mgr.JoinPublicRoomAsync(_visiblePublicLobbyIds[index], pName);
            RefreshAllUI();
        }

        private void HandleCopyCodeClicked()
        {
            CoopSessionManager mgr = CoopSessionManager.Instance;
            if (mgr == null || string.IsNullOrEmpty(mgr.ActiveRoomCode)) return;
            GUIUtility.systemCopyBuffer = mgr.ActiveRoomCode;
            if (statusBannerText != null)
            {
                statusBannerText.text = $"Código '{mgr.ActiveRoomCode}' copiado al portapapeles.";
            }
        }

        private void HandleStartOrPlayClicked()
        {
            CoopSessionManager mgr = CoopSessionManager.Instance;
            if (mgr == null || !mgr.IsInSession) return;

            if (mgr.IsHost)
            {
                string activeScene = SceneManager.GetActiveScene().name;
                if (activeScene == "01_MainMenu")
                {
                    mgr.StartCoopAdventureFromMenu();
                }
                else
                {
                    ClosePanel();
                }
            }
            else
            {
                ClosePanel();
            }
        }

        private async void HandleLeaveClicked()
        {
            CoopSessionManager mgr = CoopSessionManager.Instance;
            if (mgr != null)
            {
                await mgr.LeaveSessionAsync();
            }
            RefreshAllUI();
        }

        private void HandleOpenFriendsClicked()
        {
            if (friendsPanel != null)
            {
                friendsPanel.SetActive(true);
            }
        }

        private void HandleSessionChanged(CoopSessionStateChangedEvent evt)
        {
            RefreshAllUI();
        }

        private void HandleDifficultyChanged(CoopDifficultyScaleChangedEvent evt)
        {
            RefreshDifficultyLabel();
        }

        private void HandleFriendsChanged(FriendsChangedEvent evt)
        {
            RefreshAllUI();
        }

        private async void HandleAddFriendFromSlotClicked(int slotIndex)
        {
            CoopSessionManager mgr = CoopSessionManager.Instance;
            if (mgr == null || slotIndex < 0 || slotIndex >= mgr.PlayerSlots.Count) return;

            CoopPlayerSlotInfo slot = mgr.PlayerSlots[slotIndex];
            if (slot.IsLocal) return;

            if (playerSlotAddFriendButtons != null && slotIndex < playerSlotAddFriendButtons.Length && playerSlotAddFriendButtons[slotIndex] != null)
            {
                playerSlotAddFriendButtons[slotIndex].interactable = false;
            }
            FriendsOperationResult res = await FriendsManager.EnsureInstance().SendFriendRequestFromRoomAsync(slot.PlayerId, slot.PlayerTag);
            if (statusBannerText != null) statusBannerText.text = res.Message;
            RefreshAllUI();
        }

        public void RefreshAllUI()
        {
            CoopSessionManager mgr = CoopSessionManager.EnsureInstance();
            bool inSession = mgr.IsInSession;
            bool busy = mgr.State == CoopSessionState.Connecting;

            if (statusBannerText != null)
            {
                statusBannerText.text = mgr.StatusMessage;
            }

            if (roomCodeDisplayText != null)
            {
                roomCodeDisplayText.text = inSession && !string.IsNullOrEmpty(mgr.ActiveRoomCode)
                    ? $"CÓDIGO DE SALA: {mgr.ActiveRoomCode}"
                    : "SIN SALA ACTIVA (MODO SOLO)";
            }

            if (createRoomButton != null) createRoomButton.interactable = !inSession && !busy;
            if (joinByCodeButton != null) joinByCodeButton.interactable = !inSession && !busy;
            if (refreshRoomsButton != null) refreshRoomsButton.interactable = !inSession && !busy;
            if (copyCodeButton != null) copyCodeButton.interactable = inSession && !string.IsNullOrEmpty(mgr.ActiveRoomCode);
            if (leaveRoomButton != null) leaveRoomButton.interactable = inSession && !busy;

            if (startOrPlayButton != null)
            {
                startOrPlayButton.interactable = inSession && !busy;
            }
            if (startOrPlayLabel != null)
            {
                bool inMenu = SceneManager.GetActiveScene().name == "01_MainMenu";
                startOrPlayLabel.text = inSession
                    ? (mgr.IsHost ? (inMenu ? "INICIAR CO-OP (PUEBLO)" : "VOLVER AL PUEBLO") : "LISTO EN SALA")
                    : "INICIAR";
            }

            RefreshPrivacyLabel();
            RefreshDifficultyLabel();
            RefreshPlayerSlots(mgr);
            RefreshPublicRooms(mgr);
        }

        private void RefreshPrivacyLabel()
        {
            if (privacyToggleLabel != null)
            {
                privacyToggleLabel.text = _createPrivate ? "Sala: PRIVADA (Código)" : "Sala: PÚBLICA";
            }
        }

        private void RefreshDifficultyLabel()
        {
            if (difficultyInfoText == null) return;
            int count = CoopDifficultyScaler.ActivePlayerCount;
            float mult = CoopDifficultyScaler.CurrentEnemyHealthMultiplier;
            difficultyInfoText.text = $"Jugadores activos: {count}/4  |  HP Enemigos/Jefes: {mult:0.0}x";
        }

        private void RefreshPlayerSlots(CoopSessionManager mgr)
        {
            if (playerSlotLabels == null) return;
            IReadOnlyList<CoopPlayerSlotInfo> slots = mgr.PlayerSlots;

            for (int i = 0; i < playerSlotLabels.Length; i++)
            {
                if (playerSlotLabels[i] == null) continue;
                if (mgr.IsInSession && i < slots.Count)
                {
                    CoopPlayerSlotInfo info = slots[i];
                    string role = info.IsHost ? "HOST" : "ALIADO";
                    string you = info.IsLocal ? " (Tú)" : string.Empty;
                    string arch = info.Archetype == "Mystic" ? "Mística" : "Vanguardia";
                    playerSlotLabels[i].text = $"{i + 1}. {info.DisplayName}{you} · [{role}] · {arch}";

                    if (playerSlotAddFriendButtons != null && i < playerSlotAddFriendButtons.Length && playerSlotAddFriendButtons[i] != null)
                    {
                        bool canAdd = !info.IsLocal &&
                                      (!string.IsNullOrEmpty(info.PlayerId) || !string.IsNullOrEmpty(info.PlayerTag)) &&
                                      (FriendsManager.Instance == null || !FriendsManager.Instance.IsAlreadyFriendOrPending(info.PlayerId, info.PlayerTag));
                        playerSlotAddFriendButtons[i].gameObject.SetActive(canAdd);
                        playerSlotAddFriendButtons[i].interactable = canAdd;
                        if (playerSlotAddFriendLabels != null && i < playerSlotAddFriendLabels.Length && playerSlotAddFriendLabels[i] != null)
                        {
                            playerSlotAddFriendLabels[i].text = "+Amigo";
                        }
                    }
                }
                else
                {
                    playerSlotLabels[i].text = $"{i + 1}. [Ranura vacía]";
                    if (playerSlotAddFriendButtons != null && i < playerSlotAddFriendButtons.Length && playerSlotAddFriendButtons[i] != null)
                    {
                        playerSlotAddFriendButtons[i].gameObject.SetActive(false);
                    }
                }
            }
        }

        private void RefreshPublicRooms(CoopSessionManager mgr)
        {
            _visiblePublicLobbyIds.Clear();
            if (publicRoomButtons == null) return;

            IReadOnlyList<CoopPublicRoomInfo> rooms = mgr.PublicRooms;
            for (int i = 0; i < publicRoomButtons.Length; i++)
            {
                if (publicRoomButtons[i] == null) continue;
                bool hasRoom = !mgr.IsInSession && i < rooms.Count;
                publicRoomButtons[i].gameObject.SetActive(hasRoom);
                if (hasRoom)
                {
                    CoopPublicRoomInfo r = rooms[i];
                    _visiblePublicLobbyIds.Add(r.LobbyId);
                    if (publicRoomLabels != null && i < publicRoomLabels.Length && publicRoomLabels[i] != null)
                    {
                        publicRoomLabels[i].text = $"{r.RoomName} ({r.HostName}) · {r.PlayerCount}/{r.MaxPlayers}  [UNIRSE]";
                    }
                }
            }
        }

        private static void SaveHeroName(string rawName)
        {
            if (string.IsNullOrWhiteSpace(rawName)) return;
            if (GameManager.Instance?.CurrentSaveData != null)
            {
                string trimmed = rawName.Trim();
                GameManager.Instance.CurrentSaveData.heroName = trimmed.Length > 20 ? trimmed.Substring(0, 20) : trimmed;
            }
        }
    }
}
