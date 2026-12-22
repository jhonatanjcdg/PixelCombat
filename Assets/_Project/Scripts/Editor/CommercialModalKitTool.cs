using System;
using System.Collections.Generic;
using System.IO;
using PixelFrontier.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PixelFrontier.Editor
{
    /// <summary>
    /// Generates the unified commercial 9-slice pixel-art UI Kit (16 PPU, Point, Uncompressed),
    /// saves Assets/Resources/UIStyleKit.asset, styles 01_MainMenu + all modals across all 5 scenes,
    /// and rebuilds UI_Atlas.
    /// </summary>
    public static class CommercialModalKitTool
    {
        private const string KitSpritesDir = "Assets/_Project/Art/Sprites/UI/Kit";
        private const string KitAssetPath = "Assets/Resources/UIStyleKit.asset";
        private const string MainMenuScene = "Assets/_Project/Scenes/01_MainMenu.unity";
        private static readonly string[] GameplayScenes =
        {
            "Assets/_Project/Scenes/02_TownHub.unity",
            "Assets/_Project/Scenes/03_Exploration.unity",
            "Assets/_Project/Scenes/04_Arena.unity",
            "Assets/_Project/Scenes/05_Survival.unity"
        };

        private static readonly string[] ModalPanelNames =
        {
            "PausePanel", "InventoryPanel", "CombinationPanel", "StoragePanel",
            "ShopPanel", "SmeltingPanel", "ChestPanel", "QuestPanel",
            "PetHatcheryPanel", "PortalSelectorPanel", "CoopLobbyPanel", "FriendsPanel",
            "CreativeCatalogPanel", "TownProgressionPanel", "CodexPanel", "FarmingPanel",
            "FishingMinigamePanel", "PetCollectionPanel", "PetQuickSwitcherPanel",
            "TownNpcDialoguePanel", "DeathPanel", "SurvivalResultsPanel", "CloudConflictDialog"
        };

        // Cohesive 16-bit dark-fantasy RPG palette
        private static readonly Color32 Outline = new(20, 16, 27, 255);
        private static readonly Color32 WoodDark = new(56, 32, 22, 255);
        private static readonly Color32 WoodMid = new(96, 54, 34, 255);
        private static readonly Color32 WoodLight = new(134, 78, 48, 255);
        private static readonly Color32 WoodInterior = new(34, 25, 36, 252);
        private static readonly Color32 CardInterior = new(44, 33, 44, 246);
        private static readonly Color32 ParchmentDark = new(196, 152, 102, 255);
        private static readonly Color32 ParchmentMid = new(232, 194, 142, 255);
        private static readonly Color32 ParchmentHi = new(248, 224, 180, 255);
        private static readonly Color32 BronzeDark = new(116, 70, 32, 255);
        private static readonly Color32 BronzeMid = new(178, 118, 52, 255);
        private static readonly Color32 GoldBright = new(246, 206, 98, 255);
        private static readonly Color32 GoldSpec = new(255, 244, 194, 255);

        [MenuItem("PixelFrontier/Art/Unify Commercial Modal Kit & Main Menu")]
        public static void RunFullModalUnification()
        {
            Directory.CreateDirectory(KitSpritesDir);
            Directory.CreateDirectory("Assets/Resources");

            var sprites = GenerateKitSprites();
            UIStyleKitSO kit = CreateOrUpdateKitAsset(sprites);
            UIStyleToolkit.SetKitOverride(kit);

            string prevScene = SceneManager.GetActiveScene().path;

            if (File.Exists(MainMenuScene))
            {
                Scene menuScene = EditorSceneManager.OpenScene(MainMenuScene, OpenSceneMode.Single);
                BakeMainMenuScene(menuScene, kit);
                EditorSceneManager.MarkSceneDirty(menuScene);
                EditorSceneManager.SaveScene(menuScene);
            }

            for (int i = 0; i < GameplayScenes.Length; i++)
            {
                string path = GameplayScenes[i];
                if (!File.Exists(path)) continue;
                Scene sc = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                BakeGameplayModals(sc);
                EditorSceneManager.MarkSceneDirty(sc);
                EditorSceneManager.SaveScene(sc);
            }

            Phase5SpriteAtlasPrebuild.EnsureAllSpriteAtlases();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string reopen = File.Exists(prevScene) ? prevScene : MainMenuScene;
            if (File.Exists(reopen))
            {
                EditorSceneManager.OpenScene(reopen, OpenSceneMode.Single);
            }

            Debug.Log("[CommercialModalKitTool] Unified 9-slice UI Kit applied to 01_MainMenu and all 4 gameplay scenes.");
        }

        private static Dictionary<string, Sprite> GenerateKitSprites()
        {
            var pending = new List<(string path, Vector4 border)>();
            void Make(string name, int w, int h, Vector4 border, Action<Color32[], int, int> draw)
            {
                var px = new Color32[w * h];
                draw(px, w, h);
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                tex.SetPixels32(px);
                tex.Apply(false, false);
                byte[] png = tex.EncodeToPNG();
                UnityEngine.Object.DestroyImmediate(tex);
                string path = $"{KitSpritesDir}/{name}.png";
                File.WriteAllBytes(path, png);
                pending.Add((path, border));
            }

            Make("UIKit_WindowMain", 40, 40, new Vector4(12, 12, 12, 12), DrawWindowMain);
            Make("UIKit_CardWood", 32, 32, new Vector4(8, 8, 8, 8), DrawCardWood);
            Make("UIKit_CardParchment", 32, 32, new Vector4(8, 8, 8, 8), DrawCardParchment);
            Make("UIKit_InputField", 24, 24, new Vector4(6, 6, 6, 6), DrawInputField);
            Make("UIKit_TitleBanner", 64, 28, new Vector4(18, 8, 18, 8), DrawTitleBanner);

            Make("UIKit_BtnPrimary_Normal", 32, 32, new Vector4(8, 8, 8, 8),
                (px, w, h) => DrawKitButton(px, w, h, new Color32(46, 152, 78, 255), new Color32(94, 214, 124, 255), new Color32(24, 88, 46, 255), GoldBright, BronzeMid, false));
            Make("UIKit_BtnPrimary_Pressed", 32, 32, new Vector4(8, 8, 8, 8),
                (px, w, h) => DrawKitButton(px, w, h, new Color32(36, 122, 62, 255), new Color32(72, 178, 98, 255), new Color32(20, 70, 36, 255), GoldSpec, BronzeDark, true));

            Make("UIKit_BtnSecondary_Normal", 32, 32, new Vector4(8, 8, 8, 8),
                (px, w, h) => DrawKitButton(px, w, h, WoodMid, WoodLight, WoodDark, BronzeMid, BronzeDark, false));
            Make("UIKit_BtnSecondary_Pressed", 32, 32, new Vector4(8, 8, 8, 8),
                (px, w, h) => DrawKitButton(px, w, h, WoodDark, WoodMid, new Color32(38, 22, 16, 255), GoldBright, BronzeDark, true));

            Make("UIKit_BtnDanger_Normal", 32, 32, new Vector4(8, 8, 8, 8),
                (px, w, h) => DrawKitButton(px, w, h, new Color32(168, 44, 58, 255), new Color32(224, 88, 98, 255), new Color32(102, 22, 32, 255), GoldBright, BronzeDark, false));
            Make("UIKit_BtnDanger_Pressed", 32, 32, new Vector4(8, 8, 8, 8),
                (px, w, h) => DrawKitButton(px, w, h, new Color32(132, 32, 44, 255), new Color32(184, 62, 74, 255), new Color32(78, 16, 24, 255), GoldSpec, BronzeDark, true));

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var map = new Dictionary<string, Sprite>(pending.Count);
            for (int i = 0; i < pending.Count; i++)
            {
                var (path, border) = pending[i];
                if (AssetImporter.GetAtPath(path) is TextureImporter ti)
                {
                    ti.textureType = TextureImporterType.Sprite;
                    ti.spriteImportMode = SpriteImportMode.Single;
                    ti.spritePixelsPerUnit = 16f;
                    ti.filterMode = FilterMode.Point;
                    ti.mipmapEnabled = false;
                    ti.alphaIsTransparency = true;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.textureCompression = TextureImporterCompression.Uncompressed;
                    ti.spriteBorder = border;
                    ti.ClearPlatformTextureSettings("Android");
                    ti.ClearPlatformTextureSettings("Standalone");
                    ti.ClearPlatformTextureSettings("iPhone");
                    ti.SaveAndReimport();
                }
                map[Path.GetFileNameWithoutExtension(path)] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
            return map;
        }

        private static UIStyleKitSO CreateOrUpdateKitAsset(Dictionary<string, Sprite> m)
        {
            var kit = AssetDatabase.LoadAssetAtPath<UIStyleKitSO>(KitAssetPath);
            if (kit == null)
            {
                kit = ScriptableObject.CreateInstance<UIStyleKitSO>();
                AssetDatabase.CreateAsset(kit, KitAssetPath);
            }
            kit.windowMain = m["UIKit_WindowMain"];
            kit.cardWood = m["UIKit_CardWood"];
            kit.cardParchment = m["UIKit_CardParchment"];
            kit.inputField = m["UIKit_InputField"];
            kit.titleBanner = m["UIKit_TitleBanner"];
            kit.btnPrimaryNormal = m["UIKit_BtnPrimary_Normal"];
            kit.btnPrimaryPressed = m["UIKit_BtnPrimary_Pressed"];
            kit.btnSecondaryNormal = m["UIKit_BtnSecondary_Normal"];
            kit.btnSecondaryPressed = m["UIKit_BtnSecondary_Pressed"];
            kit.btnDangerNormal = m["UIKit_BtnDanger_Normal"];
            kit.btnDangerPressed = m["UIKit_BtnDanger_Pressed"];
            EditorUtility.SetDirty(kit);
            AssetDatabase.SaveAssets();
            return kit;
        }

        // =====================================================================
        // PIXEL ART DRAWING PRIMITIVES
        // =====================================================================
        private static void Plot(Color32[] px, int w, int h, int x, int y, Color32 c)
        {
            if (x >= 0 && x < w && y >= 0 && y < h) px[y * w + x] = c;
        }

        private static void DrawWindowMain(Color32[] px, int w, int h)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int dx = Mathf.Min(x, w - 1 - x);
                int dy = Mathf.Min(y, h - 1 - y);
                if (dx + dy <= 2) continue;
                if (dx == 0 || dy == 0 || dx + dy == 3) { Plot(px, w, h, x, y, Outline); continue; }
                if (dx == 1 || dy == 1)
                {
                    Plot(px, w, h, x, y, (y >= h - 3 || x <= 2) ? GoldSpec : BronzeDark);
                    continue;
                }
                if (dx == 2 || dy == 2)
                {
                    Plot(px, w, h, x, y, GoldBright);
                    continue;
                }
                if (dx == 3 || dy == 3)
                {
                    Plot(px, w, h, x, y, BronzeMid);
                    continue;
                }
                if (dx <= 7 || dy <= 7)
                {
                    bool grain = ((x * 3 + y * 5) % 11 == 0) || dx == 5 || dy == 5;
                    Plot(px, w, h, x, y, grain ? WoodDark : WoodMid);
                    continue;
                }
                if (dx == 8 || dy == 8) { Plot(px, w, h, x, y, Outline); continue; }
                if (dx == 9 || dy == 9)
                {
                    Plot(px, w, h, x, y, (y <= 9 || x >= w - 10) ? WoodLight : new Color32(22, 16, 26, 255));
                    continue;
                }
                Plot(px, w, h, x, y, WoodInterior);
            }

            // Corner bronze brackets + rivets
            int[] cx = { 4, w - 7 };
            int[] cy = { 4, h - 7 };
            foreach (int bx in cx)
            foreach (int by in cy)
            {
                for (int oy = 0; oy < 3; oy++)
                for (int ox = 0; ox < 3; ox++)
                    Plot(px, w, h, bx + ox, by + oy, (ox == 1 && oy == 1) ? GoldSpec : GoldBright);
            }
        }

        private static void DrawCardWood(Color32[] px, int w, int h)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int dx = Mathf.Min(x, w - 1 - x);
                int dy = Mathf.Min(y, h - 1 - y);
                if (dx + dy <= 1) continue;
                if (dx == 0 || dy == 0 || dx + dy == 2) { Plot(px, w, h, x, y, Outline); continue; }
                if (dx == 1 || dy == 1) { Plot(px, w, h, x, y, (y >= h - 3 || x <= 2) ? BronzeMid : BronzeDark); continue; }
                if (dx <= 3 || dy <= 3) { Plot(px, w, h, x, y, ((x + y) % 5 == 0) ? WoodDark : WoodMid); continue; }
                if (dx == 4 || dy == 4) { Plot(px, w, h, x, y, Outline); continue; }
                Plot(px, w, h, x, y, CardInterior);
            }
            int[] rx = { 2, w - 3 };
            int[] ry = { 2, h - 3 };
            foreach (int x in rx)
            foreach (int y in ry)
                Plot(px, w, h, x, y, GoldBright);
        }

        private static void DrawCardParchment(Color32[] px, int w, int h)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int dx = Mathf.Min(x, w - 1 - x);
                int dy = Mathf.Min(y, h - 1 - y);
                if (dx + dy <= 1) continue;
                if (dx == 0 || dy == 0 || dx + dy == 2) { Plot(px, w, h, x, y, Outline); continue; }
                if (dx <= 2 || dy <= 2) { Plot(px, w, h, x, y, (dx == 1 || dy == 1) ? BronzeMid : WoodDark); continue; }
                if (dx == 3 || dy == 3) { Plot(px, w, h, x, y, ParchmentDark); continue; }
                Plot(px, w, h, x, y, (y >= h - 6) ? ParchmentHi : ParchmentMid);
            }
            int[] rx = { 2, w - 3 };
            int[] ry = { 2, h - 3 };
            foreach (int x in rx)
            foreach (int y in ry)
                Plot(px, w, h, x, y, GoldSpec);
        }

        private static void DrawInputField(Color32[] px, int w, int h)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int dx = Mathf.Min(x, w - 1 - x);
                int dy = Mathf.Min(y, h - 1 - y);
                if (dx == 0 && dy == 0) continue;
                if (dx == 0 || dy == 0 || (dx == 1 && dy == 1)) { Plot(px, w, h, x, y, Outline); continue; }
                if (dx == 1 || dy == 1) { Plot(px, w, h, x, y, (y <= 2 || x >= w - 3) ? BronzeMid : BronzeDark); continue; }
                if (dx == 2 || dy == 2) { Plot(px, w, h, x, y, Outline); continue; }
                Plot(px, w, h, x, y, new Color32(22, 18, 30, 248));
            }
        }

        private static void DrawTitleBanner(Color32[] px, int w, int h)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int dx = Mathf.Min(x, w - 1 - x);
                int dy = Mathf.Min(y, h - 1 - y);
                if (dx + dy <= 2) continue;
                if (dx == 0 || dy == 0 || dx + dy == 3) { Plot(px, w, h, x, y, Outline); continue; }
                if (dx == 1 || dy == 1) { Plot(px, w, h, x, y, (y >= h - 3 || x <= 2) ? GoldSpec : BronzeDark); continue; }
                if (dx == 2 || dy == 2) { Plot(px, w, h, x, y, GoldBright); continue; }
                if (dx == 3 || dy == 3) { Plot(px, w, h, x, y, WoodDark); continue; }
                Plot(px, w, h, x, y, (y > h / 2) ? new Color32(48, 34, 48, 248) : WoodInterior);
            }
            // Side heraldic studs
            for (int dy = -2; dy <= 2; dy++)
            for (int dx = -2; dx <= 2; dx++)
            {
                if (Mathf.Abs(dx) + Mathf.Abs(dy) <= 2)
                {
                    Color32 c = (dx == 0 && dy == 0) ? GoldSpec : GoldBright;
                    Plot(px, w, h, 8 + dx, h / 2 + dy, c);
                    Plot(px, w, h, w - 9 + dx, h / 2 + dy, c);
                }
            }
        }

        private static void DrawKitButton(Color32[] px, int w, int h, Color32 body, Color32 topHi, Color32 botSh, Color32 rimHi, Color32 rimDark, bool pressed)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int dx = Mathf.Min(x, w - 1 - x);
                int dy = Mathf.Min(y, h - 1 - y);
                if (dx + dy <= 1) continue;
                if (dx == 0 || dy == 0 || dx + dy == 2) { Plot(px, w, h, x, y, Outline); continue; }
                if (dx == 1 || dy == 1)
                {
                    bool lit = pressed ? (y <= 2 || x >= w - 3) : (y >= h - 3 || x <= 2);
                    Plot(px, w, h, x, y, lit ? rimHi : rimDark);
                    continue;
                }
                if (dx == 2 || dy == 2)
                {
                    Plot(px, w, h, x, y, pressed ? botSh : (y >= h - 4 ? topHi : botSh));
                    continue;
                }
                Color32 c = body;
                if (!pressed && y >= h - 7) c = Color32.Lerp(body, topHi, 0.45f);
                else if (y <= 5) c = Color32.Lerp(body, botSh, 0.55f);
                Plot(px, w, h, x, y, c);
            }
            int[] rx = { 3, w - 4 };
            int[] ry = { 3, h - 4 };
            foreach (int x in rx)
            foreach (int y in ry)
                Plot(px, w, h, x, y, pressed ? rimDark : GoldSpec);
        }

        // =====================================================================
        // SCENE BAKING
        // =====================================================================
        private static void BakeMainMenuScene(Scene scene, UIStyleKitSO kit)
        {
            GameObject canvasGo = Array.Find(scene.GetRootGameObjects(), go => go.name == "HUDCanvas");
            if (canvasGo == null) return;
            Transform safeRoot = canvasGo.transform.Find("SafeAreaRoot") ?? canvasGo.transform;

            // 1. Title Banner
            if (safeRoot.Find("TitleBannerRoot") is RectTransform bannerRt)
            {
                bannerRt.sizeDelta = new Vector2(880f, 150f);
                UIStyleToolkit.ApplyPanelSurface(bannerRt.GetComponent<Image>(), UIStyleToolkit.PanelSurface.TitleBanner);
                if (bannerRt.Find("TitleShadow") is Transform ts) ts.gameObject.SetActive(false);
                if (bannerRt.Find("TitleMain") is RectTransform tm && tm.TryGetComponent<TextMeshProUGUI>(out var tmTxt))
                {
                    tm.anchoredPosition = new Vector2(0f, -18f);
                    tm.sizeDelta = new Vector2(820f, 68f);
                    tmTxt.color = new Color32(255, 218, 112, 255);
                    tmTxt.enableAutoSizing = true;
                    tmTxt.fontSizeMin = 38f;
                    tmTxt.fontSizeMax = 64f;
                    tmTxt.fontStyle |= FontStyles.Bold;
                    tmTxt.characterSpacing = 4f;
                }
                if (bannerRt.Find("TitleSub") is RectTransform sub && sub.TryGetComponent<TextMeshProUGUI>(out var subTxt))
                {
                    sub.anchoredPosition = new Vector2(0f, -92f);
                    sub.sizeDelta = new Vector2(760f, 32f);
                    subTxt.color = ParchmentHi;
                    subTxt.enableAutoSizing = true;
                    subTxt.fontSizeMin = 14f;
                    subTxt.fontSizeMax = 21f;
                    subTxt.characterSpacing = 6f;
                }
            }

            // 2. MenuCard & Main Buttons
            if (safeRoot.Find("MenuCard") is RectTransform cardRt)
            {
                cardRt.anchoredPosition = new Vector2(0f, -28f);
                UIStyleToolkit.ApplyPanelSurface(cardRt.GetComponent<Image>(), UIStyleToolkit.PanelSurface.WindowMain);
                if (cardRt.Find("Inner")?.GetComponent<Image>() is Image innerImg) innerImg.enabled = false;

                if (cardRt.Find("ContinueCurrencyStrip") is Transform strip)
                {
                    foreach (Transform chip in strip)
                        UIStyleToolkit.ApplyPanelSurface(chip.GetComponent<Image>(), UIStyleToolkit.PanelSurface.CardWood);
                }

                ApplyMainMenuButton(cardRt.Find("ContinueButton"), UIStyleToolkit.ButtonRole.Primary);
                ApplyMainMenuButton(cardRt.Find("NewGameButton"), UIStyleToolkit.ButtonRole.Secondary);
                ApplyMainMenuButton(cardRt.Find("CoopButton"), UIStyleToolkit.ButtonRole.Secondary);
                ApplyMainMenuButton(cardRt.Find("FriendsButton"), UIStyleToolkit.ButtonRole.Secondary);
                ApplyMainMenuButton(cardRt.Find("SettingsButton"), UIStyleToolkit.ButtonRole.Secondary);
                ApplyMainMenuButton(cardRt.Find("QuitButton"), UIStyleToolkit.ButtonRole.Danger);
            }

            // 3. CloudSyncBar
            if (safeRoot.Find("CloudSyncBar") is RectTransform cloudRt)
            {
                UIStyleToolkit.ApplyPanelSurface(cloudRt.GetComponent<Image>(), UIStyleToolkit.PanelSurface.CardWood);
                ApplyMainMenuButton(cloudRt.Find("CloudSyncBtn"), UIStyleToolkit.ButtonRole.Secondary);
            }

            // 4. Modals including 3-Slot Character Selector (NewGamePanel)
            BakeGameplayModals(scene);
            Transform newGame = safeRoot.Find("NewGamePanel");
            if (newGame != null)
            {
                UIStyleToolkit.ApplyModalTheme(newGame);
                if (newGame.Find("CreateHeroBar/VanguardBtn")?.GetComponent<Button>() is Button vgBtn)
                    UIStyleToolkit.ApplyKitButton(vgBtn, UIStyleToolkit.ButtonRole.Primary, keepColorTint: true);
                if (newGame.Find("CreateHeroBar/MysticBtn")?.GetComponent<Button>() is Button myBtn)
                    UIStyleToolkit.ApplyKitButton(myBtn, UIStyleToolkit.ButtonRole.Secondary, keepColorTint: true);
                for (int i = 0; i < 3; i++)
                {
                    Transform slotCard = newGame.Find($"CharSlotCard_{i}");
                    if (slotCard == null) continue;
                    UIStyleToolkit.ApplyPanelSurface(slotCard.GetComponent<Image>(), UIStyleToolkit.PanelSurface.CardWood);
                    if (slotCard.Find("Inner")?.GetComponent<Image>() is Image sInner) sInner.enabled = false;
                    if (slotCard.Find("PortraitFrame")?.GetComponent<Image>() is Image pf)
                        UIStyleToolkit.ApplyPanelSurface(pf, UIStyleToolkit.PanelSurface.CardWood);
                    if (slotCard.Find("PrimaryBtn")?.GetComponent<Button>() is Button pBtn)
                        UIStyleToolkit.ApplyKitButton(pBtn, UIStyleToolkit.ButtonRole.Primary);
                    if (slotCard.Find("DeleteBtn")?.GetComponent<Button>() is Button dBtn)
                        UIStyleToolkit.ApplyKitButton(dBtn, UIStyleToolkit.ButtonRole.Danger);
                    if (slotCard.Find("SlotTitle")?.GetComponent<TextMeshProUGUI>() is TextMeshProUGUI st)
                    {
                        st.enableAutoSizing = true;
                        st.fontSizeMin = 14f;
                        st.fontSizeMax = 22f;
                        st.textWrappingMode = TextWrappingModes.NoWrap;
                    }
                    if (slotCard.Find("SlotDetails")?.GetComponent<TextMeshProUGUI>() is TextMeshProUGUI sd)
                    {
                        sd.enableAutoSizing = true;
                        sd.fontSizeMin = 12f;
                        sd.fontSizeMax = 16f;
                    }
                }
            }
            Transform settings = safeRoot.Find("SettingsPanel");
            if (settings != null) UIStyleToolkit.ApplyModalTheme(settings);
        }

        private static void ApplyMainMenuButton(Transform btnTransform, UIStyleToolkit.ButtonRole role)
        {
            if (btnTransform == null || !btnTransform.TryGetComponent<Button>(out var btn)) return;
            UIStyleToolkit.ApplyKitButton(btn, role);
            if (btnTransform.Find("Label")?.GetComponent<TextMeshProUGUI>() is TextMeshProUGUI lbl)
            {
                lbl.enableAutoSizing = true;
                lbl.fontSizeMin = 14f;
                lbl.fontSizeMax = 24f;
                lbl.textWrappingMode = TextWrappingModes.NoWrap;
                lbl.overflowMode = TextOverflowModes.Truncate;
            }
        }

        private static void BakeGameplayModals(Scene scene)
        {
            GameObject canvasGo = Array.Find(scene.GetRootGameObjects(), go => go.name == "HUDCanvas");
            if (canvasGo == null) return;
            Transform safeRoot = canvasGo.transform.Find("SafeAreaRoot") ?? canvasGo.transform;

            for (int i = 0; i < ModalPanelNames.Length; i++)
            {
                Transform modal = safeRoot.Find(ModalPanelNames[i]);
                if (modal == null) continue;
                if (ModalPanelNames[i] == "CloudConflictDialog" && modal.Find("ConflictCard") is Transform card)
                {
                    UIStyleToolkit.ApplyModalTheme(card);
                }
                else
                {
                    UIStyleToolkit.ApplyModalTheme(modal);
                }
            }
        }
    }
}
