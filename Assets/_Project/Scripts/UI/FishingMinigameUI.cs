using PixelFrontier.Core;
using PixelFrontier.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Mobile-friendly 1-tap timing bar modal for Fishing (Phase 8).
    /// </summary>
    public sealed class FishingMinigameUI : MonoBehaviour
    {
        [SerializeField] private FishingSystem fishingSystem;
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private RectTransform cursorRect;
        [SerializeField] private RectTransform sweetSpotRect;
        [SerializeField] private UnityEngine.UI.Button actionButton;
        [SerializeField] private TextMeshProUGUI actionButtonLabel;
        [SerializeField] private UnityEngine.UI.Button closeButton;

        private void Awake()
        {
            BuildUiIfNeeded();
            UIStyleToolkit.ApplyUniformModalTheme(this);
            if (actionButton != null) actionButton.onClick.AddListener(HandleActionClicked);
            if (closeButton != null) closeButton.onClick.AddListener(HandleCloseClicked);
        }

        private void OnDestroy()
        {
            if (actionButton != null) actionButton.onClick.RemoveListener(HandleActionClicked);
            if (closeButton != null) closeButton.onClick.RemoveListener(HandleCloseClicked);
        }

        private void OnEnable()
        {
            BuildUiIfNeeded();
            ResolveFishingSystem();
            fishingSystem?.CancelCast();
            if (actionButtonLabel != null) actionButtonLabel.text = "LANZAR CAÑA";
            if (statusText != null) statusText.text = "Pulsa LANZAR CAÑA para empezar a pescar.";
            ResetBarVisuals();
        }

        private void OnDisable()
        {
            fishingSystem?.CancelCast();
        }

        private void Update()
        {
            if (fishingSystem == null || !fishingSystem.IsCasting) return;
            UpdateSweetSpotRect();
            if (cursorRect != null && cursorRect.parent is RectTransform bar)
            {
                float x = (fishingSystem.CursorPosition - 0.5f) * bar.rect.width;
                cursorRect.anchoredPosition = new Vector2(x, 0f);
            }
        }

        private void HandleActionClicked()
        {
            ResolveFishingSystem();
            if (fishingSystem == null) return;
            if (!fishingSystem.IsCasting)
            {
                BiomeIdentityType biome = WorldSelectionState.SelectedWorld != null
                    ? WorldSelectionState.SelectedWorld.biomeIdentity
                    : BiomeIdentityType.Grasslands;
                fishingSystem.StartCast(biome, Random.Range(1, 99999));
                UpdateSweetSpotRect();
                if (actionButtonLabel != null) actionButtonLabel.text = "¡PESCAR!";
                if (statusText != null) statusText.text = "¡Toca cuando el cursor esté en la zona verde!";
                return;
            }

            if (fishingSystem.AttemptCatch(out FishDefinition fish))
            {
                if (statusText != null) statusText.text = $"¡Capturaste {fish.DisplayName} (+{fish.GoldValue} Oro)!";
            }
            else
            {
                if (statusText != null) statusText.text = "Se escapó el pez. ¡Intenta de nuevo!";
            }
            if (actionButtonLabel != null) actionButtonLabel.text = "LANZAR CAÑA";
        }

        private void HandleCloseClicked()
        {
            if (UIModalManager.Instance != null) UIModalManager.Instance.CloseModal(gameObject);
            else gameObject.SetActive(false);
        }

        private void ResolveFishingSystem()
        {
            if (fishingSystem == null)
            {
                fishingSystem = FishingSystem.Instance != null ? FishingSystem.Instance : FindAnyObjectByType<FishingSystem>();
            }
        }

        private void UpdateSweetSpotRect()
        {
            if (sweetSpotRect == null || fishingSystem == null) return;
            sweetSpotRect.anchorMin = new Vector2(Mathf.Clamp01(fishingSystem.SweetSpotMin), 0f);
            sweetSpotRect.anchorMax = new Vector2(Mathf.Clamp01(fishingSystem.SweetSpotMax), 1f);
            sweetSpotRect.offsetMin = Vector2.zero;
            sweetSpotRect.offsetMax = Vector2.zero;
        }

        private void ResetBarVisuals()
        {
            if (sweetSpotRect != null)
            {
                sweetSpotRect.anchorMin = new Vector2(0.35f, 0f);
                sweetSpotRect.anchorMax = new Vector2(0.65f, 1f);
                sweetSpotRect.offsetMin = Vector2.zero;
                sweetSpotRect.offsetMax = Vector2.zero;
            }
            if (cursorRect != null)
            {
                cursorRect.anchoredPosition = Vector2.zero;
            }
        }

        private void BuildUiIfNeeded()
        {
            if (statusText != null && actionButton != null && cursorRect != null && sweetSpotRect != null) return;

            var rt = GetComponent<RectTransform>();
            if (rt == null) rt = gameObject.AddComponent<RectTransform>();
            if (rt.sizeDelta.sqrMagnitude < 1f) rt.sizeDelta = new Vector2(680f, 390f);

            var bg = GetComponent<Image>();
            if (bg == null) bg = gameObject.AddComponent<Image>();
            bg.color = UIStyleToolkit.WoodInnerBg;

            var titleGo = new GameObject("TitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleGo.transform.SetParent(transform, false);
            var tRt = titleGo.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f);
            tRt.anchoredPosition = new Vector2(0f, -16f);
            tRt.sizeDelta = new Vector2(-120f, 40f);
            var titleTmp = titleGo.GetComponent<TextMeshProUGUI>();
            titleTmp.text = "PESCA DEL PUEBLO";
            titleTmp.fontSize = 24f;
            titleTmp.alignment = TextAlignmentOptions.Center;
            titleTmp.color = UIStyleToolkit.GoldHeaderText;
            titleTmp.raycastTarget = false;

            closeButton = UIStyleToolkit.CreateStyledButton("CloseBtn", transform, null, UIStyleToolkit.TabWoodInactiveTint, "X", null, 16f, out _);
            var cRt = closeButton.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(1f, 1f);
            cRt.anchoredPosition = new Vector2(-16f, -14f);
            cRt.sizeDelta = new Vector2(44f, 38f);

            var statusGo = new GameObject("StatusText", typeof(RectTransform), typeof(TextMeshProUGUI));
            statusGo.transform.SetParent(transform, false);
            var sRt = statusGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 1f);
            sRt.anchorMax = new Vector2(1f, 1f);
            sRt.pivot = new Vector2(0.5f, 1f);
            sRt.anchoredPosition = new Vector2(0f, -84f);
            sRt.sizeDelta = new Vector2(-48f, 64f);
            statusText = statusGo.GetComponent<TextMeshProUGUI>();
            statusText.fontSize = 18f;
            statusText.alignment = TextAlignmentOptions.Center;
            statusText.color = UIStyleToolkit.ParchmentBright;
            statusText.raycastTarget = false;

            var barGo = new GameObject("FishingBar", typeof(RectTransform), typeof(Image));
            barGo.transform.SetParent(transform, false);
            var barRt = barGo.GetComponent<RectTransform>();
            barRt.anchorMin = new Vector2(0.5f, 0.5f);
            barRt.anchorMax = new Vector2(0.5f, 0.5f);
            barRt.pivot = new Vector2(0.5f, 0.5f);
            barRt.anchoredPosition = new Vector2(0f, -10f);
            barRt.sizeDelta = new Vector2(540f, 36f);
            barGo.GetComponent<Image>().color = new Color32(24, 20, 34, 255);

            var sweetGo = new GameObject("SweetSpot", typeof(RectTransform), typeof(Image));
            sweetGo.transform.SetParent(barGo.transform, false);
            sweetSpotRect = sweetGo.GetComponent<RectTransform>();
            sweetGo.GetComponent<Image>().color = UIStyleToolkit.ReadyGreenTint;

            var curGo = new GameObject("Cursor", typeof(RectTransform), typeof(Image));
            curGo.transform.SetParent(barGo.transform, false);
            cursorRect = curGo.GetComponent<RectTransform>();
            cursorRect.anchorMin = new Vector2(0.5f, 0f);
            cursorRect.anchorMax = new Vector2(0.5f, 1f);
            cursorRect.pivot = new Vector2(0.5f, 0.5f);
            cursorRect.sizeDelta = new Vector2(10f, 8f);
            curGo.GetComponent<Image>().color = UIStyleToolkit.GoldHeaderText;

            actionButton = UIStyleToolkit.CreateStyledButton("ActionBtn", transform, null, UIStyleToolkit.ReadyGreenTint, "LANZAR CAÑA", null, 18f, out actionButtonLabel);
            var aRt = actionButton.GetComponent<RectTransform>();
            aRt.anchorMin = new Vector2(0.5f, 0f);
            aRt.anchorMax = new Vector2(0.5f, 0f);
            aRt.pivot = new Vector2(0.5f, 0f);
            aRt.anchoredPosition = new Vector2(0f, 26f);
            aRt.sizeDelta = new Vector2(240f, 46f);
        }
    }
}
