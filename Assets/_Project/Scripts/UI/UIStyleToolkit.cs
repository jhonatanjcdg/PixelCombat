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
        public enum ButtonRole { Primary, Secondary, Danger }
        public enum PanelSurface { WindowMain, CardWood, CardParchment, InputField, TitleBanner }

        private static UIStyleKitSO _cachedKit;
        private static bool _kitSearched;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetKitCache()
        {
            _cachedKit = null;
            _kitSearched = false;
        }

        public static void SetKitOverride(UIStyleKitSO kit)
        {
            _cachedKit = kit;
            _kitSearched = kit != null;
        }

        public static UIStyleKitSO GetKit()
        {
            if (!_kitSearched)
            {
                _kitSearched = true;
                _cachedKit = Resources.Load<UIStyleKitSO>("UIStyleKit");
            }
            return _cachedKit;
        }

        public static bool ApplyPanelSurface(Image img, PanelSurface surface, Color? tint = null)
        {
            if (img == null) return false;
            UIStyleKitSO kit = GetKit();
            if (kit == null || !kit.IsComplete) return false;

            Sprite sp = surface switch
            {
                PanelSurface.WindowMain => kit.windowMain,
                PanelSurface.CardWood => kit.cardWood,
                PanelSurface.CardParchment => kit.cardParchment != null ? kit.cardParchment : kit.cardWood,
                PanelSurface.InputField => kit.inputField != null ? kit.inputField : kit.cardWood,
                PanelSurface.TitleBanner => kit.titleBanner != null ? kit.titleBanner : kit.windowMain,
                _ => kit.cardWood
            };
            if (sp == null) return false;

            float ppu = surface switch
            {
                PanelSurface.WindowMain or PanelSurface.TitleBanner => 2.083333f,
                PanelSurface.InputField => 3.125f,
                _ => 2.5f
            };
            img.enabled = true;
            img.sprite = sp;
            img.overrideSprite = null;
            img.type = sp.border.sqrMagnitude > 0.01f ? Image.Type.Sliced : Image.Type.Simple;
            img.pixelsPerUnitMultiplier = ppu;
            img.color = tint ?? Color.white;
            return true;
        }

        public static bool ApplyKitButton(Button btn, ButtonRole role, bool keepColorTint = false)
        {
            if (btn == null) return false;
            UIStyleKitSO kit = GetKit();
            if (kit == null || !kit.IsComplete) return false;

            Sprite normal = role switch
            {
                ButtonRole.Primary => kit.btnPrimaryNormal,
                ButtonRole.Danger => kit.btnDangerNormal,
                _ => kit.btnSecondaryNormal
            };
            Sprite pressed = role switch
            {
                ButtonRole.Primary => kit.btnPrimaryPressed,
                ButtonRole.Danger => kit.btnDangerPressed,
                _ => kit.btnSecondaryPressed
            };

            if (btn.targetGraphic is not Image img || normal == null) return false;
            img.enabled = true;
            img.sprite = normal;
            img.overrideSprite = null;
            img.type = normal.border.sqrMagnitude > 0.01f ? Image.Type.Sliced : Image.Type.Simple;
            img.pixelsPerUnitMultiplier = 2.5f;
            img.color = Color.white;

            Transform innerFill = btn.transform.Find("InnerFill");
            if (innerFill != null && innerFill.TryGetComponent<Image>(out var innerImg))
            {
                innerImg.enabled = false;
            }

            if (!keepColorTint && pressed != null)
            {
                btn.transition = Selectable.Transition.SpriteSwap;
                btn.spriteState = new SpriteState
                {
                    highlightedSprite = normal,
                    selectedSprite = normal,
                    pressedSprite = pressed,
                    disabledSprite = normal
                };
            }
            else
            {
                btn.transition = Selectable.Transition.ColorTint;
                var cb = btn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = new Color(1.06f, 1.06f, 1.06f, 1f);
                cb.selectedColor = cb.highlightedColor;
                cb.pressedColor = new Color(0.80f, 0.78f, 0.84f, 1f);
                cb.disabledColor = new Color(0.55f, 0.53f, 0.58f, 0.85f);
                cb.colorMultiplier = 1f;
                cb.fadeDuration = 0.08f;
                btn.colors = cb;
            }

            TMP_Text label = btn.transform.Find("Label")?.GetComponent<TMP_Text>() ?? btn.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.color = new Color32(255, 248, 231, 255);
                label.fontStyle |= FontStyles.Bold;
                label.raycastTarget = false;
                var shadow = label.GetComponent<Shadow>() ?? label.gameObject.AddComponent<Shadow>();
                shadow.effectColor = new Color32(22, 12, 16, 235);
                shadow.effectDistance = new Vector2(1f, -1f);
            }
            return true;
        }

        public static ButtonRole ClassifyButtonRole(string objectName, string labelText)
        {
            string n = (objectName ?? string.Empty).ToUpperInvariant();
            string t = (labelText ?? string.Empty).Trim().ToUpperInvariant();

            if (n.Contains("CLOSE") || n.Contains("CANCEL") || n.Contains("QUIT") || n.Contains("DELETE")
                || n.Contains("DROP") || n.Contains("SELL") || n.Contains("TRASH") || n.Contains("LEAVE")
                || n.Contains("REMOVE") || n.Contains("REJECT") || t == "X"
                || t.Contains("SALIR") || t.Contains("BORRAR") || t.Contains("ELIMINAR")
                || t.Contains("VENDER") || t.Contains("BASURA") || t.Contains("CANCELAR")
                || t.Contains("RECHAZAR") || t.Contains("CERRAR") || t.Contains("TIRAR"))
            {
                return ButtonRole.Danger;
            }

            if (n == "EQUIPPETBTN" || n.Contains("CONTINUE") || n.Contains("PLAY") || n.Contains("CREATE") || n.Contains("START")
                || n.Contains("JOIN") || n.Contains("BUY") || n.Contains("PURCHASE") || n.Contains("SAVE")
                || n.Contains("RESUME") || n.Contains("SMELT") || n.Contains("COMBINE") || n.Contains("CRAFT")
                || n.Contains("ACTIVATE") || n.Contains("CLAIM") || n.Contains("HATCH") || n.Contains("ACCEPT")
                || n.Contains("SEND") || n.Contains("UPGRADE") || n.Contains("PRIMARY") || n.Contains("CONFIRM")
                || n.Contains("KEEPLOCAL") || n.Contains("USECLOUD") || n.Contains("BOOSTCURRENCY") || n.Contains("ACTIONBTN")
                || t.Contains("JUGAR") || t.Contains("CONTINUAR") || t.Contains("CREAR") || t.Contains("COMPRAR")
                || t.Contains("GUARDAR") || t.Contains("REANUDAR") || t.Contains("COMBINAR") || t.Contains("FUNDIR")
                || t.Contains("RECLAMAR") || t.Contains("ACTIVAR") || t.Contains("INICIAR") || t.Contains("UNIRSE")
                || t.Contains("ECLOSIONAR") || t.Contains("MEJORAR") || t.Contains("ENVIAR") || t.Contains("ACEPTAR"))
            {
                return ButtonRole.Primary;
            }

            return ButtonRole.Secondary;
        }

        public static readonly Color WoodOuterBg = new Color32(156, 83, 46, 255);
        public static readonly Color WoodInnerBg = new Color32(49, 26, 27, 255);
        public static readonly Color WoodCardBg = new Color32(78, 40, 34, 255);
        public static readonly Color ParchmentBright = new Color32(0xFC, 0xD8, 0xAE, 0xFF);
        public static readonly Color ParchmentSlotBg = new Color32(0xF8, 0xB8, 0x78, 0xFF);   // #F8B878 square parchment slot
        public static readonly Color ParchmentReadyRowBg = new Color32(0x88, 0xDE, 0x86, 0xFF);
        public static readonly Color ParchmentMutedRowBg = new Color32(0xD8, 0xA8, 0x78, 0xFF);
        public static readonly Color GoldHeaderText = new Color32(255, 229, 163, 255);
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
        public static void ApplyMobileModalLayout(RectTransform panelRt)
        {
            if (panelRt == null || panelRt.parent is not RectTransform parent) return;
            Vector2 panelSize = panelRt.rect.size;
            Vector2 parentSize = parent.rect.size;
            if (panelSize.x <= 1f || panelSize.y <= 1f || parentSize.x <= 1f || parentSize.y <= 1f) return;

            // Keep stretched overlays responsive to their authored anchors and offsets.
            if (panelRt.anchorMin != panelRt.anchorMax) return;

            Vector2 center = new Vector2(0.5f, 0.5f);
            panelRt.anchorMin = center;
            panelRt.anchorMax = center;
            panelRt.pivot = center;
            panelRt.anchoredPosition = Vector2.zero;

            float fit = Mathf.Min(parentSize.x * 0.96f / panelSize.x, parentSize.y * 0.94f / panelSize.y);
            float scale = Mathf.Min(fit, Mathf.Min(2f, fit * UIAccessibilitySettings.UiScale));
            panelRt.localScale = new Vector3(scale, scale, 1f);
        }

        public static void AlignAudioSlider(Slider slider)
        {
            if (slider == null || slider.handleRect == null) return;
            // Slider drives the anchors. A stretched handle needs zero extra height.
            var handle = slider.handleRect;
            handle.pivot = new Vector2(0.5f, 0.5f);
            handle.anchoredPosition = Vector2.zero;
            handle.sizeDelta = new Vector2(24f, 0f);
            if (handle.parent is RectTransform track)
            {
                track.offsetMin = new Vector2(12f, 0f);
                track.offsetMax = new Vector2(-12f, 0f);
            }
            if (slider.fillRect != null && slider.fillRect.parent is RectTransform fill)
            {
                fill.offsetMin = new Vector2(12f, 6f);
                fill.offsetMax = new Vector2(-12f, -6f);
            }
        }

        public static void ApplyUniformModalTheme(MonoBehaviour modal)
        {
            if (modal == null) return;
            ApplyMobileModalLayout(modal.transform as RectTransform);
            ApplyModalTheme(modal.transform);
        }

        public static void ApplyModalTheme(Transform root)
        {
            NormalizeTypography(root);
            ModalVisualTheme.Apply(root);
            AttachClickFeedback(root);
        }

        public static void AttachClickFeedback(Transform root)
        {
            if (root == null) return;
            var buttons = root.GetComponentsInChildren<Button>(true);
            for (int i = 0; i < buttons.Length; i++)
            {
                if (buttons[i] != null && buttons[i].GetComponent<UIClickFeedback>() == null)
                {
                    buttons[i].gameObject.AddComponent<UIClickFeedback>();
                }
            }
        }

        public static void NormalizeTypography(Transform root)
        {
            if (root == null) return;
            float textMult = UIAccessibilitySettings.TextScale;
            var texts = root.GetComponentsInChildren<TextMeshProUGUI>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                var t = texts[i];
                if (t == null) continue;
                string n = t.name.ToLowerInvariant();
                bool isTitle = n.Contains("title") || n.Contains("header");
                bool isValue = n.Contains("count") || n.Contains("qty") || n.Contains("badge")
                    || n.Contains("price") || n.Contains("amount") || n.Contains("gold");
                bool isButton = t.transform.parent != null && t.transform.parent.TryGetComponent<Button>(out _);
                UIAccessibilitySettings.RestoreTextMetrics(t);
                float currentMax = t.enableAutoSizing ? t.fontSizeMax : t.fontSize;
                float target = (isTitle ? 24f : isValue || isButton ? 18f : 17f);

                var rect = t.rectTransform;
                if ((isValue || n == "resulttext") && rect.rect.height <= 1f
                    && rect.parent is RectTransform container && container.rect.height >= 20f
                    && rect.anchorMin == new Vector2(0f, 0.5f) && rect.anchorMax == new Vector2(1f, 0.5f))
                {
                    // These chips and result trays reserve the left side for an icon.
                    float iconInset = rect.anchoredPosition.x;
                    rect.anchorMin = Vector2.zero;
                    rect.anchorMax = Vector2.one;
                    rect.offsetMin = new Vector2(iconInset, 3f);
                    rect.offsetMax = new Vector2(-6f, -3f);
                    t.textWrappingMode = isValue ? TextWrappingModes.NoWrap : TextWrappingModes.Normal;
                    t.enableAutoSizing = true;
                    t.fontSizeMin = isValue ? 11f : 15f;
                    t.fontSizeMax = isValue ? 18f : 21f;
                    t.overflowMode = TextOverflowModes.Truncate;
                }

                if (isTitle)
                {
                    t.color = GoldHeaderText;
                }
                if (isTitle || isValue || isButton)
                {
                    t.fontStyle |= FontStyles.Bold;
                }

                // Layout-driven descriptions keep their font metrics so scroll extents stay stable.
                if ((isTitle || isValue || isButton || t.textWrappingMode == TextWrappingModes.NoWrap)
                    && t.GetComponent<ContentSizeFitter>() == null)
                {
                    if (!t.enableAutoSizing)
                    {
                        t.fontSizeMin = Mathf.Min(t.fontSize, target * 0.75f);
                    }
                    t.fontSizeMax = Mathf.Max(currentMax, target);
                    t.enableAutoSizing = true;
                }

                if ((isTitle || isValue) && t.color.grayscale > 0.55f)
                {
                    var shadow = t.GetComponent<Shadow>();
                    if (shadow == null) shadow = t.gameObject.AddComponent<Shadow>();
                    shadow.effectColor = new Color32(27, 15, 20, 225);
                    shadow.effectDistance = new Vector2(1f, -1f);
                }
                UIAccessibilitySettings.ApplyTextScale(t, textMult);
            }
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

            if (btnSprite == null && GetKit()?.IsComplete == true)
            {
                ApplyKitButton(btn, ClassifyButtonRole(name, label));
            }
            else
            {
                ApplySlicedSprite(bgImg, btnSprite, tint, 1.35f);
            }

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
