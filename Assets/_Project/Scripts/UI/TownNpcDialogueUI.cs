using PixelFrontier.Core;
using PixelFrontier.Quests;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Contextual dialogue modal for TownHub NPCs (Phase 8).
    /// </summary>
    public sealed class TownNpcDialogueUI : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI nameRoleText;
        [SerializeField] private TextMeshProUGUI activityText;
        [SerializeField] private TextMeshProUGUI dialogueText;
        [SerializeField] private UnityEngine.UI.Button closeButton;

        private string _currentNpcId = "npc_aldric";

        private void Awake()
        {
            BuildUiIfNeeded();
            UIStyleToolkit.ApplyUniformModalTheme(this);
            if (closeButton != null) closeButton.onClick.AddListener(HandleCloseClicked);
        }

        private void OnDestroy()
        {
            if (closeButton != null) closeButton.onClick.RemoveListener(HandleCloseClicked);
        }

        private void OnEnable()
        {
            BuildUiIfNeeded();
            if (dialogueText != null && string.IsNullOrEmpty(dialogueText.text))
            {
                PopulateDialogue(_currentNpcId);
            }
        }

        public void ShowNpcDialogue(string npcId)
        {
            BuildUiIfNeeded();
            PopulateDialogue(npcId);

            if (UIModalManager.Instance != null) UIModalManager.Instance.OpenModal(gameObject);
            else gameObject.SetActive(true);
        }

        private void PopulateDialogue(string npcId)
        {
            _currentNpcId = string.IsNullOrEmpty(npcId) ? "npc_aldric" : npcId;
            TownNpcProfile profile = TownNpcCatalog.GetProfile(_currentNpcId);
            if (nameRoleText != null) nameRoleText.text = $"{profile.DisplayName} · {profile.RoleTitle}";
            if (activityText != null) activityText.text = profile.DailyActivity;
            if (dialogueText != null) dialogueText.text = TownNpcCatalog.ResolveContextualDialogue(_currentNpcId, GameManager.Instance?.CurrentSaveData);
        }

        private void HandleCloseClicked()
        {
            if (UIModalManager.Instance != null) UIModalManager.Instance.CloseModal(gameObject);
            else gameObject.SetActive(false);
        }

        private void BuildUiIfNeeded()
        {
            if (nameRoleText != null && dialogueText != null && closeButton != null) return;

            var rt = GetComponent<RectTransform>();
            if (rt == null) rt = gameObject.AddComponent<RectTransform>();
            if (rt.sizeDelta.sqrMagnitude < 1f) rt.sizeDelta = new Vector2(680f, 380f);

            var bg = GetComponent<Image>();
            if (bg == null) bg = gameObject.AddComponent<Image>();
            bg.color = UIStyleToolkit.WoodInnerBg;

            nameRoleText = CreateText("TitleText", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -18f), new Vector2(-48f, 38f), string.Empty, 22f, TextAlignmentOptions.Center, UIStyleToolkit.GoldHeaderText);

            activityText = CreateText("ActivityText", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -58f), new Vector2(-48f, 28f), string.Empty, 15f, TextAlignmentOptions.Center, UIStyleToolkit.ParchmentSlotBg);

            dialogueText = CreateText("DialogueText", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                Vector2.zero, Vector2.zero, string.Empty, 18f, TextAlignmentOptions.TopLeft, UIStyleToolkit.ParchmentBright);
            var dRt = dialogueText.rectTransform;
            dRt.offsetMin = new Vector2(32f, 84f);
            dRt.offsetMax = new Vector2(-32f, -100f);

            closeButton = UIStyleToolkit.CreateStyledButton("CloseBtn", transform, null, UIStyleToolkit.ReadyGreenTint, "CERRAR", null, 16f, out _);
            var cRt = closeButton.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0.5f, 0f);
            cRt.anchorMax = new Vector2(0.5f, 0f);
            cRt.pivot = new Vector2(0.5f, 0f);
            cRt.anchoredPosition = new Vector2(0f, 22f);
            cRt.sizeDelta = new Vector2(180f, 40f);
        }

        private TextMeshProUGUI CreateText(string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, string text, float fontSize, TextAlignmentOptions align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = align;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
