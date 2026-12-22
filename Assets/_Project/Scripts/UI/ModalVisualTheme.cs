using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    /// <summary>Shared pixel-art frames and control treatments for the existing uGUI panels.</summary>
    internal static class ModalVisualTheme
    {
        internal enum Trim { Brass, Jade, Amethyst, Azure, Ember }
        private enum Surface { Window, Inset, Button }

        private static readonly Dictionary<(Trim, Surface), Sprite> Frames = new();
        private static readonly Color32[] Accents =
        {
            new(230, 177, 99, 255),  // equipment, trade and guide
            new(125, 210, 164, 255), // worlds, quests and companions
            new(181, 157, 238, 255), // settings and main menu
            new(121, 194, 242, 255), // co-op and cloud
            new(246, 145, 131, 255)  // danger and defeat
        };

        public static void Apply(Transform root)
        {
            if (root == null) return;
            UIStyleKitSO kit = UIStyleToolkit.GetKit();
            if (kit != null && kit.IsComplete)
            {
                ApplyProductionKit(root);
                return;
            }

            Trim trim = GetTrim(root.name);
            if (root.TryGetComponent<Image>(out var background))
                SetFrame(background, trim, Surface.Window);

            foreach (var image in root.GetComponentsInChildren<Image>(true))
            {
                if (image.transform == root || image.type == Image.Type.Filled) continue;
                switch (image.name)
                {
                    case "_SolidInnerPlate":
                    case "InnerWoodPlate":
                        SetFlatSurface(image, new Color32(29, 26, 42, 255));
                        break;
                    case "BagWoodFrame":
                    case "StorageWoodFrame":
                    case "EquipmentColumn":
                    case "DetailBar":
                    case "LeftBlock":
                    case "RightCreationBlock":
                    case "CraftDetailBar":
                    case "RecipePreview":
                    case "LeftColumn" when root.name == "SmeltingPanel":
                    case "RightColumn" when root.name == "SmeltingPanel":
                    case "StatsBox":
                    case "ActivePetBox":
                    case "RewardTray":
                    case "IdentityCard":
                    case "AddFriendCard":
                    case "CopperCard":
                    case "IronCard":
                    case "UpgradeCard":
                        SetFrame(image, trim, Surface.Inset);
                        break;
                    case "ParchmentBg" when image.transform.parent.name is "BagWoodFrame" or "StorageWoodFrame":
                    case "Inner" when image.transform.parent.name is "EquipmentColumn" or "DetailBar"
                                      || image.transform.parent.name.StartsWith("OfferCard_", StringComparison.Ordinal):
                        SetFlatSurface(image, new Color32(43, 37, 54, 255));
                        break;
                    default:
                        if (image.name.EndsWith("Chip", StringComparison.Ordinal) && !image.TryGetComponent<Selectable>(out _))
                            SetFrame(image, trim, Surface.Inset);
                        break;
                }
            }

            foreach (var button in root.GetComponentsInChildren<Button>(true))
            {
                // Slots, portrait buttons and animated/custom graphic controls retain their feedback.
                if (button.targetGraphic is not Image graphic || graphic.gameObject != button.gameObject
                    || graphic.type == Image.Type.Filled || graphic.color.a < 0.6f
                    || button.transition == Selectable.Transition.SpriteSwap
                    || button.transition == Selectable.Transition.Animation) continue;

                var caption = button.transform.Find("Label")?.GetComponent<TextMeshProUGUI>();
                if (caption == null || button.name.StartsWith("Tab", StringComparison.Ordinal)) continue;

                Trim role = GetButtonTrim(button.name, trim);
                if (!SetFrame(graphic, role, Surface.Button)) continue;
                caption.color = new Color32(255, 246, 232, 255);
                caption.raycastTarget = false;

                if (button.transition != Selectable.Transition.ColorTint) continue;
                var colors = button.colors;
                colors.highlightedColor = Color.white;
                colors.selectedColor = Color.white;
                colors.pressedColor = new Color(0.72f, 0.72f, 0.76f, 1f);
                colors.disabledColor = new Color(0.55f, 0.53f, 0.59f, 0.8f);
                // uGUI's color multiplier lets the border brighten on pointer and keyboard focus.
                colors.colorMultiplier = 1.25f;
                colors.normalColor = new Color(0.8f, 0.8f, 0.8f, 1f);
                colors.fadeDuration = 0.12f;
                button.colors = colors;
            }

            foreach (Transform child in root)
            {
                if (child.name.EndsWith("Title", StringComparison.OrdinalIgnoreCase)
                    && child.TryGetComponent<TextMeshProUGUI>(out var title))
                    title.color = Color.Lerp(Accents[(int)trim], Color.white, 0.35f);
            }
        }

        private static void ApplyProductionKit(Transform root)
        {
            if (root.TryGetComponent<Image>(out var background))
            {
                UIStyleToolkit.ApplyPanelSurface(background, UIStyleToolkit.PanelSurface.WindowMain);
            }

            foreach (var image in root.GetComponentsInChildren<Image>(true))
            {
                if (image == null || image.transform == root || image.type == Image.Type.Filled) continue;
                string n = image.name;

                if (n is "_SolidInnerPlate" or "InnerWoodPlate" or "InnerFill")
                {
                    image.enabled = false;
                    continue;
                }
                if (n == "Inner" && image.transform.parent != null &&
                    (image.transform.parent.name is "MenuCard" or "EquipmentColumn" or "DetailBar"
                     || image.transform.parent.name.StartsWith("CharSlotCard_", StringComparison.Ordinal)
                     || image.transform.parent.name.StartsWith("OfferCard_", StringComparison.Ordinal)
                     || image.transform.parent.name.StartsWith("ChestCard_", StringComparison.Ordinal)))
                {
                    image.enabled = false;
                    continue;
                }
                if (n == "ParchmentBg")
                {
                    UIStyleToolkit.ApplyPanelSurface(image, UIStyleToolkit.PanelSurface.CardParchment);
                    continue;
                }
                if (image.GetComponent<TMP_InputField>() != null)
                {
                    UIStyleToolkit.ApplyPanelSurface(image, UIStyleToolkit.PanelSurface.InputField);
                    continue;
                }
                if (image.GetComponent<Selectable>() != null || IsSlotName(n)) continue;
                if (n.Contains("Icon") || n.Contains("Portrait") && n != "PortraitFrame"
                    || n.Contains("Star") || n.Contains("Dot") || n.Contains("Flame")
                    || n.Contains("Fill") || n.Contains("Handle") || n.Contains("Sheen")
                    || n.Contains("Arrow") || n.Contains("Badge") || n.Contains("Silhouette"))
                {
                    continue;
                }

                if (IsSubpanelSurfaceName(n))
                {
                    UIStyleToolkit.ApplyPanelSurface(image, UIStyleToolkit.PanelSurface.CardWood);
                }
            }

            foreach (var button in root.GetComponentsInChildren<Button>(true))
            {
                if (button == null || button.name == "ModalBackdrop" || button.name.StartsWith("TabMode_", StringComparison.Ordinal) || IsSlotName(button.name)) continue;
                if (button.targetGraphic is not Image graphic || graphic.gameObject != button.gameObject
                    || graphic.type == Image.Type.Filled) continue;

                if (IsCardButtonName(button.name))
                {
                    UIStyleToolkit.ApplyPanelSurface(graphic, UIStyleToolkit.PanelSurface.CardWood);
                    continue;
                }

                TMP_Text caption = button.transform.Find("Label")?.GetComponent<TMP_Text>()
                    ?? button.GetComponentInChildren<TMP_Text>(true);
                if (caption == null && !button.name.Contains("Close", StringComparison.OrdinalIgnoreCase)) continue;

                bool isTabOrToggle = button.name.StartsWith("Tab", StringComparison.Ordinal)
                    || button.name.StartsWith("CatTab_", StringComparison.Ordinal)
                    || button.name is "VanguardBtn" or "MysticBtn";

                var role = UIStyleToolkit.ClassifyButtonRole(button.name, caption != null ? caption.text : string.Empty);
                UIStyleToolkit.ApplyKitButton(button, role, keepColorTint: isTabOrToggle);
            }

            foreach (Transform child in root)
            {
                if (child.name.EndsWith("Title", StringComparison.OrdinalIgnoreCase)
                    && child.TryGetComponent<TextMeshProUGUI>(out var title))
                {
                    title.color = UIStyleToolkit.GoldHeaderText;
                    title.fontStyle |= FontStyles.Bold;
                    var shadow = title.GetComponent<Shadow>() ?? title.gameObject.AddComponent<Shadow>();
                    shadow.effectColor = new Color32(20, 12, 18, 240);
                    shadow.effectDistance = new Vector2(1.5f, -1.5f);
                }
            }
        }

        private static bool IsSlotName(string n) =>
            n.StartsWith("EquipSlot_", StringComparison.Ordinal)
            || n.StartsWith("BagSlot_", StringComparison.Ordinal)
            || n.StartsWith("BpSlot_", StringComparison.Ordinal)
            || n.StartsWith("StorageSlot_", StringComparison.Ordinal)
            || n.StartsWith("Slot_", StringComparison.Ordinal)
            || n.StartsWith("Mat_", StringComparison.Ordinal)
            || n.StartsWith("Pick_", StringComparison.Ordinal)
            || n.StartsWith("HotbarSlot_", StringComparison.Ordinal)
            || n.StartsWith("HB_", StringComparison.Ordinal)
            || n is "ScrollSlot" or "ResultSlot" or "TrashSellZone";

        private static bool IsCardButtonName(string n) =>
            n.StartsWith("ChestCard_", StringComparison.Ordinal)
            || n.StartsWith("OfferCard_", StringComparison.Ordinal)
            || n.StartsWith("EggCard_", StringComparison.Ordinal)
            || n.StartsWith("PetCard_", StringComparison.Ordinal)
            || n.StartsWith("WorldBtn_", StringComparison.Ordinal)
            || n.StartsWith("PublicRoomRow_", StringComparison.Ordinal)
            || n == "ActivePetBox";

        private static bool IsSubpanelSurfaceName(string n) =>
            n is "BagWoodFrame" or "StorageWoodFrame" or "EquipmentColumn" or "DetailBar"
                or "LeftBlock" or "RightCreationBlock" or "CraftDetailBar" or "RecipePreview"
                or "LeftColumn" or "RightColumn" or "StatsBox" or "ActivePetBox" or "ActivePetDetailBox"
                or "RewardTray" or "RewardIconFrame" or "IdentityCard" or "AddFriendCard"
                or "CopperCard" or "IronCard" or "UpgradeCard" or "StationBox"
                or "StepByStepBox" or "WhereToFindBox" or "StatusBannerBg" or "StatusBar"
                or "SharedTownBannerBg" or "CreateHeroBar" or "RoomCodeBox" or "LocalBox" or "CloudBox"
                or "PortraitFrame" or "UnlockTabBar" or "SearchBarRow"
            || n.StartsWith("CharSlotCard_", StringComparison.Ordinal)
            || n.StartsWith("PlayerSlot_", StringComparison.Ordinal)
            || n.EndsWith("Card", StringComparison.Ordinal)
            || n.EndsWith("Box", StringComparison.Ordinal)
            || n.EndsWith("Scroll", StringComparison.Ordinal)
            || n.EndsWith("Chip", StringComparison.Ordinal)
            || n.EndsWith("Column", StringComparison.Ordinal);

        public static void ApplyOverlay(Transform root, Transform card)
        {
            if (root != card && root.TryGetComponent<Image>(out var backdrop))
                SetFlatSurface(backdrop, new Color32(12, 10, 22, 222));
            UIStyleToolkit.ApplyModalTheme(card);
        }

        public static void ApplyMaterialChip(Image image) => SetFrame(image, Trim.Brass, Surface.Inset);

        internal static void ApplyHudFrame(Image image, Trim trim, bool action = false)
        {
            if (image == null) return;
            SetFrame(image, trim, action ? Surface.Button : Surface.Inset);
        }

        private static void SetFlatSurface(Image image, Color color)
        {
            image.sprite = null;
            image.overrideSprite = null;
            image.type = Image.Type.Simple;
            image.color = color;
        }

        private static Trim GetTrim(string name) => name switch
        {
            "PortalSelectorPanel" or "QuestPanel" or "PetHatcheryPanel" or "PetQuickSwitcherPanel" or "PetInfoCard" => Trim.Jade,
            "NewGamePanel" or "SettingsPanel" or "PausePanel" or "CreativeCatalogPanel" => Trim.Amethyst,
            "CoopLobbyPanel" or "FriendsPanel" or "CloudConflictDialog" or "ConflictCard" => Trim.Azure,
            "DeathCard" or "DeathPanel" => Trim.Ember,
            _ => Trim.Brass
        };

        private static Trim GetButtonTrim(string name, Trim section)
        {
            if (name.StartsWith("Close", StringComparison.Ordinal) || name.StartsWith("Cancel", StringComparison.Ordinal)
                || name is "QuitBtn" or "DropItemBtn" or "LeaveRoomBtn" or "SellBtn") return Trim.Ember;
            if (name is "ResumeBtn" or "PrimaryActionBtn" or "CreateRoomBtn" or "StartCoopBtn"
                or "JoinByCodeBtn" or "KeepLocalBtn" or "UseCloudBtn" or "SmeltBtn" or "CombineBtn"
                or "ActivateBtn" or "DirectCraftBtn") return Trim.Jade;
            return section;
        }

        private static bool SetFrame(Image image, Trim trim, Surface surface)
        {
            if (!Frames.TryGetValue((trim, surface), out var sprite) || sprite == null)
            {
                sprite = CreateFrame(trim, surface);
                Frames[(trim, surface)] = sprite;
            }
            if (image.sprite == sprite)
            {
                if (surface != Surface.Button) image.color = Color.white;
                return false;
            }
            image.sprite = sprite;
            image.overrideSprite = null;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = surface == Surface.Window ? 0.7f : 1f;
            image.color = Color.white;
            return true;
        }

        private static Sprite CreateFrame(Trim trim, Surface surface)
        {
            const int size = 24;
            var pixels = new Color32[size * size];
            Color accent = Accents[(int)trim];
            Color edge = new Color32(17, 14, 25, 255);
            Color baseColor = new Color32(32, 28, 45, 255);
            bool window = surface == Surface.Window;
            bool button = surface == Surface.Button;
            Color fill = Color.Lerp(baseColor, accent, button ? 0.24f : 0.07f);
            Color rim = Color.Lerp(edge, accent, window ? 0.78f : button ? 0.76f : 0.40f);
            Color bevel = Color.Lerp(fill, accent, 0.25f);

            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int dx = Mathf.Min(x, size - 1 - x);
                int dy = Mathf.Min(y, size - 1 - y);
                if (dx + dy < (window ? 4 : 2)) continue;

                int depth = Mathf.Min(Mathf.Min(dx, dy), dx + dy - (window ? 3 : 1));
                Color pixel = depth switch
                {
                    0 => edge,
                    1 => rim,
                    2 => window && y > size / 2 ? Color.Lerp(rim, accent, 0.35f) : bevel,
                    3 when window => edge,
                    _ => fill
                };
                if (window && dx >= 4 && dx <= 8 && dy >= 4 && dy <= 8)
                {
                    int diamond = Mathf.Abs(dx - 6) + Mathf.Abs(dy - 6);
                    if (diamond <= 2) pixel = diamond == 0 ? Color.Lerp(accent, Color.white, 0.55f) : accent;
                }
                pixels[y * size + x] = pixel;
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = $"Modal {trim} {surface}",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            float border = window ? 9f : 4f;
            var sprite = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f),
                100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
            sprite.name = texture.name;
            sprite.hideFlags = texture.hideFlags;
            return sprite;
        }
    }
}
