using System.Collections.Generic;
using PixelFrontier.Core;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.Multiplayer
{
    /// <summary>
    /// Compact Co-op party overlay anchored on the left side directly below the local player's HP/MP/SP bars.
    /// Lists connected remote teammates with live HP bars, Alive/Downed status, and 1-click "+Amigo" buttons.
    /// Hidden automatically in Solo offline mode.
    /// </summary>
    public sealed class CoopPartyHUD : MonoBehaviour
    {
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private GameObject[] memberRowRoots;
        [SerializeField] private TextMeshProUGUI[] memberNameTexts;
        [SerializeField] private Image[] memberHpFills;
        [SerializeField] private TextMeshProUGUI[] memberStatusTexts;
        [SerializeField] private Button[] addFriendButtons;
        [SerializeField] private TextMeshProUGUI[] addFriendLabels;

        private readonly string[] _rowMemberIds = new string[3];
        private readonly string[] _rowMemberTags = new string[3];
        private float _refreshTimer;

        private static readonly Color AliveStatusColor = new(0.36f, 0.92f, 0.52f, 1f);
        private static readonly Color DownedStatusColor = new(1.0f, 0.45f, 0.32f, 1f);

        private void Awake()
        {
            if (addFriendButtons != null)
            {
                for (int i = 0; i < addFriendButtons.Length; i++)
                {
                    int idx = i;
                    if (addFriendButtons[i] != null)
                    {
                        addFriendButtons[i].onClick.AddListener(() => HandleAddFriendClicked(idx));
                    }
                }
            }
            if (panelRoot != null) panelRoot.SetActive(false);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<CoopSessionStateChangedEvent>(HandleSessionChanged);
            EventBus.Subscribe<FriendsChangedEvent>(HandleFriendsChanged);
            RefreshPartyUI();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<CoopSessionStateChangedEvent>(HandleSessionChanged);
            EventBus.Unsubscribe<FriendsChangedEvent>(HandleFriendsChanged);
        }

        private void Update()
        {
            if (!CoopRuntimeBridge.IsCoopSessionActive)
            {
                if (panelRoot != null && panelRoot.activeSelf) panelRoot.SetActive(false);
                return;
            }

            _refreshTimer -= Time.unscaledDeltaTime;
            if (_refreshTimer <= 0f)
            {
                _refreshTimer = 0.25f;
                RefreshPartyUI();
            }
        }

        private void HandleSessionChanged(CoopSessionStateChangedEvent evt) => RefreshPartyUI();
        private void HandleFriendsChanged(FriendsChangedEvent evt) => RefreshPartyUI();

        public void RefreshPartyUI()
        {
            if (panelRoot == null) return;

            if (!CoopRuntimeBridge.IsCoopSessionActive)
            {
                panelRoot.SetActive(false);
                return;
            }

            IReadOnlyList<NetworkPlayerSync> remotes = NetworkPlayerSync.ActiveRemotePlayers;
            CoopSessionManager mgr = CoopSessionManager.Instance;
            int maxRows = memberRowRoots != null ? Mathf.Min(memberRowRoots.Length, 3) : 0;

            int populated = 0;

            // Primary source: live NGO NetworkPlayerSync avatars (real-time HP & Downed state)
            for (int i = 0; i < remotes.Count && populated < maxRows; i++)
            {
                NetworkPlayerSync rp = remotes[i];
                if (rp == null || !rp.IsSpawned) continue;

                BindRow(
                    populated,
                    rp.SyncedDisplayName,
                    rp.SyncedCurrentHp,
                    rp.SyncedMaxHp,
                    rp.SyncedIsDowned,
                    rp.SyncedUgsPlayerId,
                    rp.SyncedUgsPlayerTag,
                    rp.SyncedSceneName);
                populated++;
            }

            // Fallback while Lobby slots exist before avatars finish spawning
            if (populated == 0 && mgr != null && mgr.PlayerSlots != null)
            {
                for (int i = 0; i < mgr.PlayerSlots.Count && populated < maxRows; i++)
                {
                    CoopPlayerSlotInfo slot = mgr.PlayerSlots[i];
                    if (slot.IsLocal) continue;
                    BindRow(populated, slot.DisplayName, 100, 100, false, slot.PlayerId, slot.PlayerTag, "02_TownHub");
                    populated++;
                }
            }

            for (int i = populated; i < maxRows; i++)
            {
                if (memberRowRoots[i] != null) memberRowRoots[i].SetActive(false);
            }

            panelRoot.SetActive(populated > 0);
        }

        private void BindRow(int rowIdx, string displayName, int hp, int maxHp, bool isDowned, string ugsId, string ugsTag, string sceneName)
        {
            if (memberRowRoots != null && rowIdx < memberRowRoots.Length && memberRowRoots[rowIdx] != null)
            {
                memberRowRoots[rowIdx].SetActive(true);
            }

            _rowMemberIds[rowIdx] = ugsId ?? string.Empty;
            _rowMemberTags[rowIdx] = !string.IsNullOrWhiteSpace(ugsTag) ? ugsTag : displayName;

            if (memberNameTexts != null && rowIdx < memberNameTexts.Length && memberNameTexts[rowIdx] != null)
            {
                string shortZone = sceneName switch
                {
                    "02_TownHub" => "Pueblo",
                    "03_Exploration" => "Expl.",
                    "04_Arena" => "Arena",
                    "05_Survival" => "Superv.",
                    _ => string.Empty
                };
                string baseName = string.IsNullOrWhiteSpace(displayName) ? $"Aliado {rowIdx + 1}" : displayName;
                memberNameTexts[rowIdx].text = string.IsNullOrEmpty(shortZone) ? baseName : $"{baseName} [{shortZone}]";
            }

            if (memberHpFills != null && rowIdx < memberHpFills.Length && memberHpFills[rowIdx] != null)
            {
                float ratio = maxHp > 0 ? Mathf.Clamp01((float)hp / maxHp) : 0f;
                memberHpFills[rowIdx].fillAmount = ratio;
                memberHpFills[rowIdx].color = isDowned ? DownedStatusColor : AliveStatusColor;
            }

            if (memberStatusTexts != null && rowIdx < memberStatusTexts.Length && memberStatusTexts[rowIdx] != null)
            {
                memberStatusTexts[rowIdx].text = isDowned ? "CAÍDO" : "Vivo";
                memberStatusTexts[rowIdx].color = isDowned ? DownedStatusColor : AliveStatusColor;
            }

            if (addFriendButtons != null && rowIdx < addFriendButtons.Length && addFriendButtons[rowIdx] != null)
            {
                bool hasIdentity = !string.IsNullOrWhiteSpace(ugsId) || (!string.IsNullOrWhiteSpace(ugsTag) && ugsTag.Contains("#"));
                bool alreadyKnown = FriendsManager.Instance != null &&
                                    FriendsManager.Instance.IsAlreadyFriendOrPending(ugsId, ugsTag);
                addFriendButtons[rowIdx].gameObject.SetActive(hasIdentity && !alreadyKnown);
                addFriendButtons[rowIdx].interactable = true;
                if (addFriendLabels != null && rowIdx < addFriendLabels.Length && addFriendLabels[rowIdx] != null)
                {
                    addFriendLabels[rowIdx].text = "+Amigo";
                }
            }
        }

        private async void HandleAddFriendClicked(int rowIdx)
        {
            if (rowIdx < 0 || rowIdx >= _rowMemberIds.Length) return;
            string memberId = _rowMemberIds[rowIdx];
            string tag = _rowMemberTags[rowIdx];

            if (addFriendButtons != null && rowIdx < addFriendButtons.Length && addFriendButtons[rowIdx] != null)
            {
                addFriendButtons[rowIdx].interactable = false;
            }
            if (addFriendLabels != null && rowIdx < addFriendLabels.Length && addFriendLabels[rowIdx] != null)
            {
                addFriendLabels[rowIdx].text = "...";
            }

            FriendsOperationResult res = await FriendsManager.EnsureInstance().SendFriendRequestFromRoomAsync(memberId, tag);
            if (!res.Success && addFriendLabels != null && rowIdx < addFriendLabels.Length && addFriendLabels[rowIdx] != null)
            {
                addFriendLabels[rowIdx].text = "+Amigo";
                if (addFriendButtons != null && rowIdx < addFriendButtons.Length && addFriendButtons[rowIdx] != null)
                {
                    addFriendButtons[rowIdx].interactable = true;
                }
            }
            else
            {
                RefreshPartyUI();
            }
        }
    }
}
