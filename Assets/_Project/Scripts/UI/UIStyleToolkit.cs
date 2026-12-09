using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Reusable RPG UI toolkit for warm wood & parchment frames, 1:1 square item slots,
    /// [Icon + Count] chips, styled buttons, and progress bars.
    /// </summary>
    public static class UIStyleToolkit
    {
        public static readonly Color WoodOuterBg = new Color32(0xC8, 0x5A, 0x17, 0xFF);       // #C85A17 warm orange-brown outer frame
        public static readonly Color WoodInnerBg = new Color32(0x5A, 0x24, 0x08, 0xFA);       // #5A2408 dark warm wood inner frame
        public static readonly Color WoodCardBg = new Color32(0x74, 0x32, 0x0E, 0xFA);        // warm wood card fill
        public static readonly Color ParchmentBright = new Color32(0xFC, 0xD8, 0xAE, 0xFF);
        public static readonly Color ParchmentSlotBg = new Color32(0xF8, 0xB8, 0x78, 0xFF);   // #F8B878 square parchment slot
        public static readonly Color ParchmentReadyRowBg = new Color32(0x88, 0xDE, 0x86, 0xFF);
        public static readonly Color ParchmentMutedRowBg = new Color32(0xD8, 0xA8, 0x78, 0xFF);
        public static readonly Color GoldHeaderText = new Color32(0xFF, 0xF4, 0xD6, 0xFF);    // cream/white high contrast on dark wood
        public static readonly Color InkDarkText = new Color32(0x2B, 0x14, 0x06, 0xFF);       // very dark brown on parchment
        public static readonly Color InkSubtleText = new Color32(0x4A, 0x24, 0x0E, 0xFF);
        public static readonly Color ReadyGreenTint = new Color32(0x28, 0xA8, 0x44, 0xFF);    // active green tab / craft button
        public static readonly Color TabWoodInactiveTint = new Color32(0xB8, 0x5A, 0x1E, 0xFF); // inactive wood/orange tab
        public static readonly Color MutedBtnTint = new Color32(0x6E, 0x46, 0x28, 0xF0);
        public static readonly Color UpgradeAmberTint = new Color32(0xDC, 0x82, 0x24, 0xFF);

        /// <summary>
        /// Scales a content-fitted modal panel cleanly to fit comfortably inside SafeAreaRoot
        /// without stretching its RectTransform away from its child layout (zero empty brown voids).
        /// </summary>
        public static void ApplyMobileModalLayout(RectTransform panelRt, float maxFillRatio = 0.88f)
        {
            if (panelRt == null) return;
            panelRt.anchorMin = new Vector2(0.5f, 0.5f);
            panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            panelRt.pivot = new Vector2(0.5f, 0.5f);
            panelRt.anchoredPosition = Vector2.zero;

            var parentRt = panelRt.parent as RectTransform;
            if (parentRt != null && panelRt.sizeDelta.x > 10f && panelRt.sizeDelta.y > 10f)
            {
                float pw = parentRt.rect.width > 10f ? parentRt.rect.width : 1920f;
                float ph = parentRt.rect.height > 10f ? parentRt.rect.height : 1080f;
                float sx = (pw * maxFillRatio) / panelRt.sizeDelta.x;
                float sy = (ph * maxFillRatio) / panelRt.sizeDelta.y;
                float s = Mathf.Clamp(Mathf.Min(sx, sy), 0.75f, 1.35f);
                panelRt.localScale = new Vector3(s, s, 1f);
            }
            else
            {
                panelRt.localScale = Vector3.one;
            }
        }

        public static void ApplyUniformModalTheme(MonoBehaviour modal, float maxFillRatio = 0.88f)
        {
            if (modal == null) return;
            var rootRt = modal.GetComponent<RectTransform>();
            ApplyMobileModalLayout(rootRt, maxFillRatio);

            var bg = modal.GetComponent<Image>();
            if (bg != null) bg.color = WoodOuterBg;

            var innerPlate = modal.transform.Find("_SolidInnerPlate");
            if (innerPlate != null)
            {
                var innerImg = innerPlate.GetComponent<Image>();
                if (innerImg != null) innerImg.color = WoodInnerBg;
            }

            NormalizeTypography(modal.transform);
        }

        public static void NormalizeTypography(Transform root)
        {
            if (root == null) return;
            var texts = root.GetComponentsInChildren<TextMeshProUGUI>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                var t = texts[i];
                if (t == null) continue;
                string n = t.name.ToLowerInvariant();
                bool isShortBtn = t.transform.parent != null && t.transform.parent.GetComponent<Button>() != null && t.text != null && t.text.Length <= 22;

                if (n.Contains("title") || n.Contains("header"))
                {
                    t.fontSize = Mathf.Clamp(t.fontSize + 3f, 16f, 18f);
                    t.color = GoldHeaderText;
                    t.textWrappingMode = TextWrappingModes.NoWrap;
                    t.overflowMode = TextOverflowModes.Truncate;
                    TryApplyOutline(t, 0.16f, new Color32(28, 14, 6, 230));
                }
                else if (n.Contains("count") || n.Contains("qty") || n.Contains("badge"))
                {
                    t.fontSize = Mathf.Clamp(t.fontSize + 1.5f, 12f, 13f);
                    t.textWrappingMode = TextWrappingModes.NoWrap;
                    TryApplyOutline(t, 0.22f, new Color32(20, 10, 4, 240));
                }
                else
                {
                    t.fontSize = Mathf.Clamp(t.fontSize + 2f, 13f, 14f);
                    if (isShortBtn)
                    {
                        t.textWrappingMode = TextWrappingModes.NoWrap;
                        t.overflowMode = TextOverflowModes.Truncate;
                    }
                    float lum = 0.299f * t.color.r + 0.587f * t.color.g + 0.114f * t.color.b;
                    if (lum > 0.55f)
                    {
                        TryApplyOutline(t, 0.15f, new Color32(28, 14, 6, 225));
                    }
                }
            }
        }

        private static void TryApplyOutline(TextMeshProUGUI t, float width, Color32 color)
        {
            if (t == null) return;
            var shadow = t.GetComponent<Shadow>();
            if (shadow == null) shadow = t.gameObject.AddComponent<Shadow>();
            shadow.effectColor = color;
            shadow.effectDistance = new Vector2(1f, -1f);
        }

        public static void ApplySlicedSprite(Image img, Sprite sprite, Color tint, float ppuMultiplier = 1.25f)
        {
            if (img == null) return;
            img.color = tint;
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = sprite.border.sqrMagnitude > 0.01f ? Image.Type.Sliced : Image.Type.Simple;
                img.pixelsPerUnitMultiplier = ppuMultiplier;
            }
        }

        public static GameObject CreateSquareSlot(
            string name,
            Transform parent,
            float sizePx,
            Sprite slotSprite,
            TMP_FontAsset font,
            out Button btn,
            out Image iconImg,
            out TextMeshProUGUI countTmp,
            Color? slotTint = null)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(parent, false);

            var rt = go.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(sizePx, sizePx);

            var le = go.GetComponent<LayoutElement>();
            le.preferredWidth = sizePx;
            le.preferredHeight = sizePx;
            le.minWidth = sizePx;
            le.minHeight = sizePx;

            var bgImg = go.GetComponent<Image>();
            ApplySlicedSprite(bgImg, slotSprite, slotTint ?? ParchmentSlotBg, 1.15f);

            btn = go.GetComponent<Button>();
            btn.targetGraphic = bgImg;

            var icGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icGo.transform.SetParent(go.transform, false);
            var icRt = icGo.GetComponent<RectTransform>();
            icRt.anchorMin = Vector2.zero;
            icRt.anchorMax = Vector2.one;
            icRt.offsetMin = new Vector2(8f, 8f);
            icRt.offsetMax = new Vector2(-8f, -8f);
            iconImg = icGo.GetComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.enabled = false;
            iconImg.raycastTarget = false;

            var cntGo = new GameObject("Count", typeof(RectTransform), typeof(TextMeshProUGUI));
            cntGo.transform.SetParent(go.transform, false);
            var cntRt = cntGo.GetComponent<RectTransform>();
            cntRt.anchorMin = Vector2.zero;
            cntRt.anchorMax = Vector2.one;
            cntRt.offsetMin = new Vector2(3f, 2f);
            cntRt.offsetMax = new Vector2(-4f, -2f);
            countTmp = cntGo.GetComponent<TextMeshProUGUI>();
            if (font != null) countTmp.font = font;
            countTmp.fontSize = 13f;
            countTmp.fontStyle = FontStyles.Bold;
            countTmp.alignment = TextAlignmentOptions.BottomRight;
            countTmp.overflowMode = TextOverflowModes.Truncate;
            countTmp.color = Color.white;
            countTmp.outlineWidth = 0.25f;
            countTmp.outlineColor = new Color32(20, 12, 6, 235);
            countTmp.raycastTarget = false;

            return go;
        }

        public static GameObject CreateIconCountChip(
            string name,
            Transform parent,
            Sprite bgSprite,
            Sprite iconSprite,
            string text,
            TMP_FontAsset font,
            Color textColor,
            float width,
            float height,
            out TextMeshProUGUI valueTmp,
            Color? bgTint = null)
        {
            var chip = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            chip.transform.SetParent(parent, false);

            var rt = chip.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(width, height);

            var le = chip.GetComponent<LayoutElement>();
            le.preferredWidth = width;
            le.minWidth = width;
            le.preferredHeight = height;

            var bgImg = chip.GetComponent<Image>();
            ApplySlicedSprite(bgImg, bgSprite, bgTint ?? new Color(0.20f, 0.12f, 0.07f, 0.94f), 1.8f);

            var icGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icGo.transform.SetParent(chip.transform, false);
            var ir = icGo.GetComponent<RectTransform>();
            ir.anchorMin = new Vector2(0f, 0.5f);
            ir.anchorMax = new Vector2(0f, 0.5f);
            ir.pivot = new Vector2(0f, 0.5f);
            ir.anchoredPosition = new Vector2(5f, 0f);
            float iconSize = Mathf.Max(16f, height - 8f);
            ir.sizeDelta = new Vector2(iconSize, iconSize);
            var icImg = icGo.GetComponent<Image>();
            icImg.sprite = iconSprite;
            icImg.preserveAspect = true;
            icImg.enabled = iconSprite != null;
            icImg.raycastTarget = false;

            var cntGo = new GameObject("Value", typeof(RectTransform), typeof(TextMeshProUGUI));
            cntGo.transform.SetParent(chip.transform, false);
            var cr = cntGo.GetComponent<RectTransform>();
            cr.anchorMin = Vector2.zero;
            cr.anchorMax = Vector2.one;
            cr.offsetMin = new Vector2(iconSize + 8f, 0f);
            cr.offsetMax = new Vector2(-4f, 0f);
            valueTmp = cntGo.GetComponent<TextMeshProUGUI>();
            if (font != null) valueTmp.font = font;
            valueTmp.text = text;
            valueTmp.fontSize = 14f;
            valueTmp.fontStyle = FontStyles.Bold;
            valueTmp.alignment = TextAlignmentOptions.MidlineLeft;
            valueTmp.overflowMode = TextOverflowModes.Truncate;
            valueTmp.color = textColor;
            valueTmp.raycastTarget = false;

            return chip;
        }

        public static Button CreateStyledButton(
            string name,
            Transform parent,
            Sprite btnSprite,
            Color tint,
            string label,
            TMP_FontAsset font,
            float fontSize,
            out TextMeshProUGUI labelTmp)
        {
            var btnGo = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            btnGo.transform.SetParent(parent, false);

            var bgImg = btnGo.GetComponent<Image>();
            ApplySlicedSprite(bgImg, btnSprite, tint, 1.35f);

            var btn = btnGo.GetComponent<Button>();
            btn.targetGraphic = bgImg;

            var lblGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lblGo.transform.SetParent(btnGo.transform, false);
            var lrt = lblGo.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(6f, 2f);
            lrt.offsetMax = new Vector2(-6f, -2f);

            labelTmp = lblGo.GetComponent<TextMeshProUGUI>();
            if (font != null) labelTmp.font = font;
            labelTmp.text = label;
            labelTmp.fontSize = fontSize;
            labelTmp.fontStyle = FontStyles.Bold;
            labelTmp.alignment = TextAlignmentOptions.Center;
            labelTmp.overflowMode = TextOverflowModes.Truncate;
            labelTmp.color = Color.white;
            labelTmp.raycastTarget = false;

            return btn;
        }

        public static GameObject CreateProgressBar(
            string name,
            Transform parent,
            Color bgColor,
            Color fillColor,
            out Image fillImg,
            Sprite fillSprite = null)
        {
            var root = new GameObject(name, typeof(RectTransform), typeof(Image));
            root.transform.SetParent(parent, false);
            var bg = root.GetComponent<Image>();
            bg.color = bgColor;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(root.transform, false);
            var frt = fillGo.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.offsetMin = new Vector2(2f, 2f);
            frt.offsetMax = new Vector2(-2f, -2f);

            fillImg = fillGo.GetComponent<Image>();
            if (fillSprite != null) fillImg.sprite = fillSprite;
            fillImg.color = fillColor;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillAmount = 0f;
            fillImg.raycastTarget = false;

            return root;
        }
    }
}
