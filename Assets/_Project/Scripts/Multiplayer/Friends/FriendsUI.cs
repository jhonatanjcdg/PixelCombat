using System.Collections.Generic;
using PixelFrontier.Core;
using PixelFrontier.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.Multiplayer
{
    /// <summary>
    /// 3-tab Friends Panel inside SafeAreaFitter:
    /// 1) AMIGOS: Green (Co-op + Biome + X/4 + 1-click UNIRSE), Blue (Online Solo), Gray (Offline), plus Remove.
    /// 2) SOLICITUDES (N): Incoming (Accept / Reject) & Outgoing (Cancel).
    /// 3) AGREGAR: Own copyable Tag (Name#1234), Edit Name, and Send Request by Tag.
    /// Accessible from 01_MainMenu, CoopLobbyUI, and 02_TownHub.
    /// </summary>
    public sealed class FriendsUI : MonoBehaviour
    {
        public enum FriendsTab
        {
            Friends = 0,
            Requests = 1,
            Add = 2
        }

        [Header("Header & Tabs")]
        [SerializeField] private TextMeshProUGUI statusBannerText;
        [SerializeField] private Button closeButton;
        [SerializeField] private Button refreshButton;
        [SerializeField] private Button tabFriendsButton;
        [SerializeField] private Button tabRequestsButton;
        [SerializeField] private TextMeshProUGUI tabRequestsLabel;
        [SerializeField] private Button tabAddButton;

        [Header("Tab Content Roots")]
        [SerializeField] private GameObject friendsTabRoot;
        [SerializeField] private Transform friendsListContainer;
        [SerializeField] private TextMeshProUGUI emptyFriendsText;

        [SerializeField] private GameObject requestsTabRoot;
        [SerializeField] private Transform requestsListContainer;
        [SerializeField] private TextMeshProUGUI emptyRequestsText;

        [SerializeField] private GameObject addTabRoot;
        [SerializeField] private TextMeshProUGUI ownTagDisplayText;
        [SerializeField] private Button copyOwnTagButton;
        [SerializeField] private TMP_InputField editNameInput;
        [SerializeField] private Button saveNameButton;
        [SerializeField] private TMP_InputField addFriendTagInput;
        [SerializeField] private Button sendRequestButton;

        [Header("External Notification Badge (Optional)")]
        [SerializeField] private TextMeshProUGUI[] externalFriendsButtonLabels;

        private FriendsTab _activeTab = FriendsTab.Friends;
        private readonly List<GameObject> _spawnedRows = new();

        private static readonly Color TabActiveColor = new(0.24f, 0.45f, 0.72f, 1f);
        private static readonly Color TabInactiveColor = new(0.16f, 0.20f, 0.28f, 1f);
        private static readonly Color GreenCoopColor = new(0.24f, 0.85f, 0.45f, 1f);
        private static readonly Color BlueSoloColor = new(0.32f, 0.66f, 1.0f, 1f);
        private static readonly Color GrayOfflineColor = new(0.54f, 0.58f, 0.65f, 1f);

        private void Awake()
        {
            var kit = UIStyleToolkit.GetKit();
            IconUI.Action(refreshButton, kit?.search);
            IconUI.Action(tabFriendsButton, kit?.friends);
            IconUI.Action(tabRequestsButton, kit?.scroll);
            IconUI.Action(tabAddButton, kit?.coop);
            IconUI.Action(copyOwnTagButton, kit?.scroll);
            IconUI.Action(saveNameButton, kit?.star);
            IconUI.Action(sendRequestButton, kit?.friends);
            if (closeButton != null) closeButton.onClick.AddListener(ClosePanel);
            if (refreshButton != null) refreshButton.onClick.AddListener(HandleRefreshClicked);
            if (tabFriendsButton != null) tabFriendsButton.onClick.AddListener(() => SwitchTab(FriendsTab.Friends));
            if (tabRequestsButton != null) tabRequestsButton.onClick.AddListener(() => SwitchTab(FriendsTab.Requests));
            if (tabAddButton != null) tabAddButton.onClick.AddListener(() => SwitchTab(FriendsTab.Add));
            if (copyOwnTagButton != null) copyOwnTagButton.onClick.AddListener(HandleCopyOwnTagClicked);
            if (saveNameButton != null) saveNameButton.onClick.AddListener(HandleSaveNameClicked);
            if (sendRequestButton != null) sendRequestButton.onClick.AddListener(HandleSendRequestClicked);
        }

        private async void OnEnable()
        {
            UIStyleToolkit.ApplyUniformModalTheme(this);
            EventBus.Subscribe<FriendsChangedEvent>(HandleFriendsChanged);
            SwitchTab(_activeTab);
            FriendsManager mgr = FriendsManager.EnsureInstance();
            RefreshAllUI();
            await mgr.EnsureInitializedAsync();
            RefreshAllUI();
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<FriendsChangedEvent>(HandleFriendsChanged);
        }

        public void OpenPanel(FriendsTab initialTab = FriendsTab.Friends)
        {
            _activeTab = initialTab;
            gameObject.SetActive(true);
            SwitchTab(initialTab);
            RefreshAllUI();
        }

        public void ClosePanel()
        {
            gameObject.SetActive(false);
        }

        public void SwitchTab(FriendsTab tab)
        {
            _activeTab = tab;
            if (friendsTabRoot != null) friendsTabRoot.SetActive(tab == FriendsTab.Friends);
            if (requestsTabRoot != null) requestsTabRoot.SetActive(tab == FriendsTab.Requests);
            if (addTabRoot != null) addTabRoot.SetActive(tab == FriendsTab.Add);

            SetTabColor(tabFriendsButton, tab == FriendsTab.Friends);
            SetTabColor(tabRequestsButton, tab == FriendsTab.Requests);
            SetTabColor(tabAddButton, tab == FriendsTab.Add);
            RefreshAllUI();
        }

        private async void HandleRefreshClicked()
        {
            SetBanner("Actualizando lista de amigos...");
            FriendsManager mgr = FriendsManager.EnsureInstance();
            FriendsOperationResult res = await mgr.RefreshAsync();
            SetBanner(res.Message);
            RefreshAllUI();
        }

        private void HandleCopyOwnTagClicked()
        {
            FriendsManager mgr = FriendsManager.EnsureInstance();
            if (string.IsNullOrEmpty(mgr.LocalPlayerTag) || mgr.LocalPlayerTag == "Sin conectar")
            {
                SetBanner("Conéctate primero para obtener tu código (Nombre#1234).");
                return;
            }
            GUIUtility.systemCopyBuffer = mgr.LocalPlayerTag;
            SetBanner($"Tu código '{mgr.LocalPlayerTag}' se copió al portapapeles.");
        }

        private async void HandleSaveNameClicked()
        {
            if (editNameInput == null) return;
            SetBanner("Actualizando tu nombre...");
            FriendsManager mgr = FriendsManager.EnsureInstance();
            FriendsOperationResult res = await mgr.UpdatePlayerNameAsync(editNameInput.text);
            SetBanner(res.Message);
            RefreshAllUI();
        }

        private async void HandleSendRequestClicked()
        {
            if (addFriendTagInput == null) return;
            string targetTag = addFriendTagInput.text;
            SetBanner($"Enviando solicitud a {targetTag}...");
            FriendsManager mgr = FriendsManager.EnsureInstance();
            FriendsOperationResult res = await mgr.AddFriendByNameAsync(targetTag);
            if (res.Success) addFriendTagInput.text = string.Empty;
            SetBanner(res.Message);
            RefreshAllUI();
        }

        private void HandleFriendsChanged(FriendsChangedEvent evt)
        {
            RefreshAllUI();
        }

        public void RefreshAllUI()
        {
            FriendsManager mgr = FriendsManager.EnsureInstance();
            int incomingCount = mgr.IncomingRequests.Count;

            if (statusBannerText != null)
            {
                statusBannerText.text = PlayerMessage(mgr.LastStatusMessage);
            }

            if (tabRequestsLabel != null)
            {
                tabRequestsLabel.text = incomingCount > 0 ? $"SOLICITUDES ({incomingCount})" : "SOLICITUDES";
            }

            if (externalFriendsButtonLabels != null)
            {
                for (int i = 0; i < externalFriendsButtonLabels.Length; i++)
                {
                    if (externalFriendsButtonLabels[i] != null)
                    {
                        externalFriendsButtonLabels[i].text = incomingCount > 0 ? $"AMIGOS ({incomingCount})" : "AMIGOS";
                    }
                }
            }

            if (ownTagDisplayText != null)
            {
                ownTagDisplayText.text = $"TU CÓDIGO: {mgr.LocalPlayerTag}";
            }

            if (editNameInput != null && string.IsNullOrWhiteSpace(editNameInput.text) && mgr.LocalPlayerTag.Contains("#"))
            {
                editNameInput.text = FriendsManager.ExtractBaseName(mgr.LocalPlayerTag);
            }

            ClearDynamicRows();

            if (_activeTab == FriendsTab.Friends)
            {
                PopulateFriendsList(mgr);
            }
            else if (_activeTab == FriendsTab.Requests)
            {
                PopulateRequestsList(mgr);
            }
        }

        internal static string PlayerMessage(string message)
        {
            if (string.IsNullOrEmpty(message)) return string.Empty;
            if (message.Contains("Unity Project ID") || message.Contains("UGS") || message.Contains("Friends"))
                return "El servicio de amigos no está disponible.";
            if (message.StartsWith("Error enviando solicitud"))
                return "No se pudo enviar la solicitud. Comprueba el código e inténtalo de nuevo.";
            int detail = message.IndexOf(':');
            if (detail > 0 && message.StartsWith("No se pudo")) return message.Substring(0, detail) + ".";
            return message.Replace("Co-op", "cooperativo");
        }

        private static string Presence(FriendEntryInfo friend)
        {
            string status = friend.StatusSummary.Replace("Co-op", "cooperativo");
            string world = friend.Activity?.worldName;
            if (string.IsNullOrEmpty(world) || !world.StartsWith("world_")) return status;
            string destination = world.EndsWith("_arena") ? "Arena" : FriendsManager.ResolveFriendlySceneName(null, world);
            return status.Replace(world, destination == world ? "Exploración" : destination);
        }

        private void PopulateFriendsList(FriendsManager mgr)
        {
            IReadOnlyList<FriendEntryInfo> friends = mgr.Friends;
            if (emptyFriendsText != null)
            {
                emptyFriendsText.gameObject.SetActive(friends.Count == 0);
                if (friends.Count == 0)
                {
                    emptyFriendsText.text = mgr.IsAvailable
                        ? "Aún no tienes amigos agregados.\nVe a la pestaña AGREGAR y comparte tu código (#1234)."
                        : "No se pudo conectar con tus amigos.\nConéctate a internet para ver tus amigos y unirte en 1 clic.";
                }
            }

            if (friendsListContainer == null) return;

            for (int i = 0; i < friends.Count; i++)
            {
                FriendEntryInfo friend = friends[i];
                GameObject row = CreateRowObject($"FriendRow_{i}", friendsListContainer, new Color(0.12f, 0.16f, 0.23f, 0.96f), 64f);

                // Status dot
                Color dotColor = friend.Status switch
                {
                    FriendPresenceStatus.OnlineCoop => GreenCoopColor,
                    FriendPresenceStatus.OnlineSolo => BlueSoloColor,
                    _ => GrayOfflineColor
                };
                CreateDot(row.transform, dotColor);

                // Info text
                string colorHex = ColorUtility.ToHtmlStringRGB(dotColor);
                CreateLabel(row.transform,
                    $"<b>{friend.PlayerTag}</b>\n<size=14><color=#{colorHex}>{Presence(friend)}</color></size>",
                    17f, TextAlignmentOptions.MidlineLeft, flexibleWidth: 1f);

                // 1-click Join button (when in Co-op with open slot)
                if (friend.CanJoinCoop)
                {
                    FriendEntryInfo captured = friend;
                    CreateActionButton(row.transform, "UNIRSE", new Color(0.18f, 0.62f, 0.34f, 1f), 116f, async () =>
                    {
                        SetBanner($"Uniéndose a {captured.PlayerTag}...");
                        FriendsOperationResult res = await FriendsManager.EnsureInstance().JoinFriendCoopAsync(captured);
                        SetBanner(res.Message);
                        if (res.Success) ClosePanel();
                    });
                }

                // Remove button
                string memberId = friend.MemberId;
                CreateActionButton(row.transform, "X", new Color(0.55f, 0.22f, 0.22f, 1f), 46f, async () =>
                {
                    FriendsOperationResult res = await FriendsManager.EnsureInstance().RemoveFriendAsync(memberId);
                    SetBanner(res.Message);
                    RefreshAllUI();
                });
            }
        }

        private void PopulateRequestsList(FriendsManager mgr)
        {
            IReadOnlyList<FriendRequestInfo> incoming = mgr.IncomingRequests;
            IReadOnlyList<FriendRequestInfo> outgoing = mgr.OutgoingRequests;
            bool isEmpty = incoming.Count == 0 && outgoing.Count == 0;

            if (emptyRequestsText != null)
            {
                emptyRequestsText.gameObject.SetActive(isEmpty);
            }

            if (requestsListContainer == null) return;

            for (int i = 0; i < incoming.Count; i++)
            {
                FriendRequestInfo req = incoming[i];
                GameObject row = CreateRowObject($"IncomingReq_{i}", requestsListContainer, new Color(0.14f, 0.20f, 0.28f, 0.96f), 58f);
                CreateLabel(row.transform, $"<b>{req.PlayerTag}</b>  <size=14><color=#7CE0A0>(Solicitud recibida)</color></size>", 16f, TextAlignmentOptions.MidlineLeft, flexibleWidth: 1f);

                string memberId = req.MemberId;
                CreateActionButton(row.transform, "ACEPTAR", new Color(0.18f, 0.60f, 0.34f, 1f), 110f, async () =>
                {
                    FriendsOperationResult res = await FriendsManager.EnsureInstance().AcceptIncomingRequestAsync(memberId);
                    SetBanner(res.Message);
                    RefreshAllUI();
                });
                CreateActionButton(row.transform, "RECHAZAR", new Color(0.58f, 0.24f, 0.24f, 1f), 110f, async () =>
                {
                    FriendsOperationResult res = await FriendsManager.EnsureInstance().RejectIncomingRequestAsync(memberId);
                    SetBanner(res.Message);
                    RefreshAllUI();
                });
            }

            for (int i = 0; i < outgoing.Count; i++)
            {
                FriendRequestInfo req = outgoing[i];
                GameObject row = CreateRowObject($"OutgoingReq_{i}", requestsListContainer, new Color(0.12f, 0.14f, 0.20f, 0.94f), 54f);
                CreateLabel(row.transform, $"<b>{req.PlayerTag}</b>  <size=14><color=#A5B4CC>(Enviada · Pendiente)</color></size>", 16f, TextAlignmentOptions.MidlineLeft, flexibleWidth: 1f);

                string memberId = req.MemberId;
                CreateActionButton(row.transform, "CANCELAR", new Color(0.45f, 0.32f, 0.22f, 1f), 115f, async () =>
                {
                    FriendsOperationResult res = await FriendsManager.EnsureInstance().CancelOutgoingRequestAsync(memberId);
                    SetBanner(res.Message);
                    RefreshAllUI();
                });
            }
        }

        private void ClearDynamicRows()
        {
            for (int i = 0; i < _spawnedRows.Count; i++)
            {
                if (_spawnedRows[i] != null) Destroy(_spawnedRows[i]);
            }
            _spawnedRows.Clear();
        }

        private GameObject CreateRowObject(string rowName, Transform parent, Color bg, float height)
        {
            var go = new GameObject(rowName, typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            if (!UIStyleToolkit.ApplyPanelSurface(img, UIStyleToolkit.PanelSurface.CardWood))
            {
                img.color = bg;
            }

            var le = go.GetComponent<LayoutElement>();
            le.preferredHeight = height;
            le.minHeight = height;

            var hlg = go.GetComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(14, 14, 6, 6);
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            _spawnedRows.Add(go);
            var kit = UIStyleToolkit.GetKit();
            var icon = rowName.StartsWith("FriendRow_") ? kit?.friends : kit?.scroll;
            if (icon != null)
            {
                var badge = new GameObject("SocialIcon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
                badge.transform.SetParent(go.transform, false);
                var picture = badge.GetComponent<Image>();
                picture.sprite = icon;
                picture.preserveAspect = true;
                picture.raycastTarget = false;
                var size = badge.GetComponent<LayoutElement>();
                size.minWidth = size.preferredWidth = size.preferredHeight = 32;
            }
            return go;
        }

        private static void CreateDot(Transform parent, Color color)
        {
            var dot = new GameObject("StatusDot", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            dot.transform.SetParent(parent, false);
            dot.GetComponent<Image>().color = color;
            var le = dot.GetComponent<LayoutElement>();
            le.preferredWidth = 16f;
            le.preferredHeight = 16f;
            le.minWidth = 16f;
            le.minHeight = 16f;
        }

        private static void CreateLabel(Transform parent, string text, float fontSize, TextAlignmentOptions align, float flexibleWidth)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = align;
            tmp.color = Color.white;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 12f;
            tmp.fontSizeMax = fontSize;
            var le = go.GetComponent<LayoutElement>();
            le.preferredWidth = 0f;
            le.flexibleWidth = flexibleWidth;
            le.preferredHeight = 46f;
        }

        private static void CreateActionButton(Transform parent, string label, Color bg, float width, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject($"Btn_{label}", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = bg;
            var le = go.GetComponent<LayoutElement>();
            le.preferredWidth = width;
            le.minWidth = width;
            le.preferredHeight = 42f;

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = go.GetComponent<Image>();
            btn.onClick.AddListener(onClick);

            var txtGo = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtGo.transform.SetParent(go.transform, false);
            var rt = txtGo.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var tmp = txtGo.GetComponent<TextMeshProUGUI>();
            tmp.text = label;
            tmp.fontSize = 15f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;

            if (!UIStyleToolkit.ApplyKitButton(btn, UIStyleToolkit.ClassifyButtonRole(go.name, label)))
            {
                go.GetComponent<Image>().color = bg;
            }
            if (label != "X")
            {
                var kit = UIStyleToolkit.GetKit();
                IconUI.Leading(tmp, label switch
                {
                    "UNIRSE" => kit?.play,
                    "ACEPTAR" => kit?.friends,
                    _ => kit?.exit
                }, 18);
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 11;
                tmp.fontSizeMax = 15;
            }
        }

        private static void SetTabColor(Button btn, bool active)
        {
            if (btn != null && btn.TryGetComponent(out Image img))
            {
                if (UIStyleToolkit.GetKit()?.IsComplete == true)
                {
                    img.color = active ? Color.white : new Color(0.72f, 0.66f, 0.62f, 0.95f);
                }
                else
                {
                    img.color = active ? TabActiveColor : TabInactiveColor;
                }
            }
        }

        private void SetBanner(string message)
        {
            if (statusBannerText != null) statusBannerText.text = PlayerMessage(message);
        }
    }
}
