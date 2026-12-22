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
    /// Generates commercial 16-bit pixel-art HUD & Touch Control sprites (16 PPU, Point, Uncompressed),
    /// applies the ergonomic arc & clean HUD layout across the 4 playable scenes, and rebuilds UI_Atlas.
    /// </summary>
    public static class CommercialHudRedesignTool
    {
        private const string HudSpritesDir = "Assets/_Project/Art/Sprites/UI/HUD";
        private static readonly string[] PlayableScenes =
        {
            "Assets/_Project/Scenes/02_TownHub.unity",
            "Assets/_Project/Scenes/03_Exploration.unity",
            "Assets/_Project/Scenes/04_Arena.unity",
            "Assets/_Project/Scenes/05_Survival.unity"
        };

        // Cohesive 16-bit dark-fantasy RPG palette
        private static readonly Color32 Outline = new(20, 16, 27, 255);
        private static readonly Color32 ShadowDark = new(30, 24, 42, 255);
        private static readonly Color32 SlateDark = new(44, 38, 60, 255);
        private static readonly Color32 SlateMid = new(62, 55, 82, 255);
        private static readonly Color32 SlateLight = new(96, 88, 120, 255);
        private static readonly Color32 BronzeDark = new(118, 72, 34, 255);
        private static readonly Color32 BronzeMid = new(176, 114, 52, 255);
        private static readonly Color32 GoldBright = new(246, 206, 98, 255);
        private static readonly Color32 GoldSpec = new(255, 244, 194, 255);
        private static readonly Color32 WoodDark = new(78, 42, 26, 255);
        private static readonly Color32 WoodMid = new(126, 70, 40, 255);
        private static readonly Color32 WoodLight = new(168, 98, 56, 255);
        private static readonly Color32 WoodHighlight = new(204, 134, 82, 255);
        private static readonly Color32 Parchment = new(248, 236, 206, 255);

        private readonly struct SpriteSet
        {
            public readonly Sprite DPadLeftNormal, DPadLeftPressed, DPadRightNormal, DPadRightPressed, DPadKnob;
            public readonly Sprite AttackNormal, AttackPressed, JumpNormal, JumpPressed, DodgeNormal, DodgePressed;
            public readonly Sprite Skill1Normal, Skill1Pressed, Skill2Normal, Skill2Pressed, CooldownCircle;
            public readonly Sprite InteractNormal, InteractPressed;
            public readonly Sprite IconSword, IconJumpBoot, IconDashWind, IconSkillHeavy, IconSkillMagic, IconSkillShield, IconSkillHeal, IconSkillDash, IconInteractSpark;
            public readonly Sprite VitalsFrame, PortraitFrame, LevelMedal, BarFrame, BarFill, CurrencyPill, PetBadgeFrame, QuestTrackerFrame;
            public readonly Sprite TopBtnNormal, TopBtnPressed, TopBtnActive;
            public readonly Sprite IconBackpack, IconScroll, IconSocialCoop, IconAutoOn, IconAutoOff, IconMap, IconGear, NotificationDot;
            public readonly Sprite HotbarWoodFrame, HotbarSlotNormal, HotbarSlotActive;

            public SpriteSet(Dictionary<string, Sprite> m)
            {
                DPadLeftNormal = m["HUD_DPad_Left_Normal"];
                DPadLeftPressed = m["HUD_DPad_Left_Pressed"];
                DPadRightNormal = m["HUD_DPad_Right_Normal"];
                DPadRightPressed = m["HUD_DPad_Right_Pressed"];
                DPadKnob = m["HUD_DPad_Knob"];
                AttackNormal = m["HUD_Btn_Attack_Normal"];
                AttackPressed = m["HUD_Btn_Attack_Pressed"];
                JumpNormal = m["HUD_Btn_Jump_Normal"];
                JumpPressed = m["HUD_Btn_Jump_Pressed"];
                DodgeNormal = m["HUD_Btn_Dodge_Normal"];
                DodgePressed = m["HUD_Btn_Dodge_Pressed"];
                Skill1Normal = m["HUD_Btn_Skill1_Normal"];
                Skill1Pressed = m["HUD_Btn_Skill1_Pressed"];
                Skill2Normal = m["HUD_Btn_Skill2_Normal"];
                Skill2Pressed = m["HUD_Btn_Skill2_Pressed"];
                CooldownCircle = m["HUD_Cooldown_Circle"];
                InteractNormal = m["HUD_Interact_Pill_Normal"];
                InteractPressed = m["HUD_Interact_Pill_Pressed"];
                IconSword = m["HUD_Icon_Sword"];
                IconJumpBoot = m["HUD_Icon_JumpBoot"];
                IconDashWind = m["HUD_Icon_DashWind"];
                IconSkillHeavy = m["HUD_Icon_Skill_HeavyStrike"];
                IconSkillMagic = m["HUD_Icon_Skill_MagicBurst"];
                IconSkillShield = m["HUD_Icon_Skill_Shield"];
                IconSkillHeal = m["HUD_Icon_Skill_Heal"];
                IconSkillDash = m["HUD_Icon_Skill_Dash"];
                IconInteractSpark = m["HUD_Icon_InteractSpark"];
                VitalsFrame = m["HUD_VitalsFrame"];
                PortraitFrame = m["HUD_PortraitFrame"];
                LevelMedal = m["HUD_LevelMedal"];
                BarFrame = m["HUD_BarFrame"];
                BarFill = m["HUD_BarFill"];
                CurrencyPill = m["HUD_CurrencyPill"];
                PetBadgeFrame = m["HUD_PetBadgeFrame"];
                QuestTrackerFrame = m["HUD_QuestTrackerFrame"];
                TopBtnNormal = m["HUD_TopBtn_Normal"];
                TopBtnPressed = m["HUD_TopBtn_Pressed"];
                TopBtnActive = m["HUD_TopBtn_Active"];
                IconBackpack = m["HUD_Icon_Backpack"];
                IconScroll = m["HUD_Icon_Scroll"];
                IconSocialCoop = m["HUD_Icon_SocialCoop"];
                IconAutoOn = m["HUD_Icon_AutoSword_On"];
                IconAutoOff = m["HUD_Icon_AutoSword_Off"];
                IconMap = m["HUD_Icon_Map"];
                IconGear = m["HUD_Icon_Gear"];
                NotificationDot = m["HUD_NotificationDot"];
                HotbarWoodFrame = m["HUD_Hotbar_WoodFrame"];
                HotbarSlotNormal = m["HUD_Hotbar_Slot_Normal"];
                HotbarSlotActive = m["HUD_Hotbar_Slot_Active"];
            }
        }

        [MenuItem("PixelFrontier/Art/Redesign Commercial HUD & Touch Controls")]
        public static void RunFullRedesign()
        {
            Directory.CreateDirectory(HudSpritesDir);
            var sprites = GenerateAllSprites();

            string prevScene = SceneManager.GetActiveScene().path;
            for (int i = 0; i < PlayableScenes.Length; i++)
            {
                string scenePath = PlayableScenes[i];
                if (!File.Exists(scenePath)) continue;
                Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                ApplyRedesignToScene(scene, sprites);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }

            Phase5SpriteAtlasPrebuild.EnsureAllSpriteAtlases();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string reopen = File.Exists(prevScene) ? prevScene : PlayableScenes[0];
            if (File.Exists(reopen))
            {
                EditorSceneManager.OpenScene(reopen, OpenSceneMode.Single);
            }
            Debug.Log("[CommercialHudRedesignTool] HUD & Touch Controls redesigned across 4 scenes and UI_Atlas rebuilt.");
        }

        // =====================================================================
        // PART A: PROCEDURAL 16-BIT PIXEL ART GENERATION (16 PPU, Point, Raw)
        // =====================================================================
        private static SpriteSet GenerateAllSprites()
        {
            var map = new Dictionary<string, Sprite>();
            var pendingImports = new List<(string path, Vector4 border)>();

            void Make(string name, int w, int h, Vector4 border, Action<Color32[], int, int> draw)
            {
                var px = new Color32[w * h];
                draw(px, w, h);
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                tex.SetPixels32(px);
                tex.Apply(false, false);
                byte[] png = tex.EncodeToPNG();
                UnityEngine.Object.DestroyImmediate(tex);
                string path = $"{HudSpritesDir}/{name}.png";
                File.WriteAllBytes(path, png);
                pendingImports.Add((path, border));
            }

            // D-Pad carved stone/wood plaques with directional chevron
            Make("HUD_DPad_Left_Normal", 36, 32, Vector4.zero, (px, w, h) => DrawDPadPlaque(px, w, h, true, false));
            Make("HUD_DPad_Left_Pressed", 36, 32, Vector4.zero, (px, w, h) => DrawDPadPlaque(px, w, h, true, true));
            Make("HUD_DPad_Right_Normal", 36, 32, Vector4.zero, (px, w, h) => DrawDPadPlaque(px, w, h, false, false));
            Make("HUD_DPad_Right_Pressed", 36, 32, Vector4.zero, (px, w, h) => DrawDPadPlaque(px, w, h, false, true));
            Make("HUD_DPad_Knob", 24, 24, Vector4.zero, (px, w, h) => DrawCircleButton(px, w, h, BronzeMid, GoldBright, SlateMid, false));

            // Ergonomic arc circular medallions
            Make("HUD_Btn_Attack_Normal", 40, 40, Vector4.zero, (px, w, h) => DrawCircleButton(px, w, h, BronzeMid, GoldBright, new Color32(158, 36, 52, 255), false, true));
            Make("HUD_Btn_Attack_Pressed", 40, 40, Vector4.zero, (px, w, h) => DrawCircleButton(px, w, h, GoldBright, GoldSpec, new Color32(204, 52, 68, 255), true, true));
            Make("HUD_Btn_Jump_Normal", 32, 32, Vector4.zero, (px, w, h) => DrawCircleButton(px, w, h, new Color32(62, 134, 88, 255), new Color32(126, 224, 152, 255), new Color32(34, 96, 62, 255), false));
            Make("HUD_Btn_Jump_Pressed", 32, 32, Vector4.zero, (px, w, h) => DrawCircleButton(px, w, h, new Color32(102, 198, 132, 255), new Color32(194, 252, 206, 255), new Color32(48, 138, 86, 255), true));
            Make("HUD_Btn_Dodge_Normal", 32, 32, Vector4.zero, (px, w, h) => DrawCircleButton(px, w, h, new Color32(58, 126, 178, 255), new Color32(122, 214, 250, 255), new Color32(32, 74, 124, 255), false));
            Make("HUD_Btn_Dodge_Pressed", 32, 32, Vector4.zero, (px, w, h) => DrawCircleButton(px, w, h, new Color32(94, 182, 236, 255), new Color32(190, 240, 255, 255), new Color32(46, 112, 176, 255), true));
            Make("HUD_Btn_Skill1_Normal", 32, 32, Vector4.zero, (px, w, h) => DrawCircleButton(px, w, h, new Color32(124, 80, 176, 255), new Color32(198, 156, 248, 255), new Color32(72, 42, 118, 255), false));
            Make("HUD_Btn_Skill1_Pressed", 32, 32, Vector4.zero, (px, w, h) => DrawCircleButton(px, w, h, new Color32(164, 120, 224, 255), new Color32(232, 208, 255, 255), new Color32(102, 62, 162, 255), true));
            Make("HUD_Btn_Skill2_Normal", 32, 32, Vector4.zero, (px, w, h) => DrawCircleButton(px, w, h, BronzeMid, GoldBright, new Color32(138, 74, 28, 255), false));
            Make("HUD_Btn_Skill2_Pressed", 32, 32, Vector4.zero, (px, w, h) => DrawCircleButton(px, w, h, GoldBright, GoldSpec, new Color32(184, 108, 38, 255), true));
            Make("HUD_Cooldown_Circle", 32, 32, Vector4.zero, DrawSolidCircle);
            Make("HUD_Interact_Pill_Normal", 48, 20, new Vector4(10, 6, 10, 6), (px, w, h) => DrawBevelBox(px, w, h, BronzeMid, GoldBright, new Color32(38, 74, 58, 255), false, true));
            Make("HUD_Interact_Pill_Pressed", 48, 20, new Vector4(10, 6, 10, 6), (px, w, h) => DrawBevelBox(px, w, h, GoldBright, GoldSpec, new Color32(54, 106, 82, 255), true, true));

            // Touch Icons
            Make("HUD_Icon_Sword", 24, 24, Vector4.zero, DrawSwordIcon);
            Make("HUD_Icon_JumpBoot", 20, 20, Vector4.zero, DrawBootIcon);
            Make("HUD_Icon_DashWind", 20, 20, Vector4.zero, DrawDashWindIcon);
            Make("HUD_Icon_Skill_HeavyStrike", 20, 20, Vector4.zero, DrawSkillHeavyIcon);
            Make("HUD_Icon_Skill_MagicBurst", 20, 20, Vector4.zero, DrawSkillMagicIcon);
            Make("HUD_Icon_Skill_Shield", 20, 20, Vector4.zero, DrawSkillShieldIcon);
            Make("HUD_Icon_Skill_Heal", 20, 20, Vector4.zero, DrawSkillHealIcon);
            Make("HUD_Icon_Skill_Dash", 20, 20, Vector4.zero, DrawDashWindIcon);
            Make("HUD_Icon_InteractSpark", 16, 16, Vector4.zero, DrawSparkIcon);

            // Top-Left HUD frames
            Make("HUD_VitalsFrame", 32, 32, new Vector4(8, 8, 8, 8), (px, w, h) => DrawBevelBox(px, w, h, BronzeMid, GoldBright, SlateDark, false, true));
            Make("HUD_PortraitFrame", 32, 32, new Vector4(8, 8, 8, 8), (px, w, h) => DrawBevelBox(px, w, h, GoldBright, GoldSpec, new Color32(28, 24, 40, 255), false, true));
            Make("HUD_LevelMedal", 24, 14, new Vector4(6, 4, 6, 4), (px, w, h) => DrawBevelBox(px, w, h, BronzeMid, GoldBright, new Color32(46, 30, 18, 255), false, false));
            Make("HUD_BarFrame", 24, 12, new Vector4(4, 3, 4, 3), (px, w, h) => DrawBevelBox(px, w, h, SlateMid, SlateLight, new Color32(18, 15, 26, 255), true, false));
            Make("HUD_BarFill", 8, 8, Vector4.zero, DrawBarFill);
            Make("HUD_CurrencyPill", 24, 16, new Vector4(5, 4, 5, 4), (px, w, h) => DrawBevelBox(px, w, h, BronzeDark, BronzeMid, new Color32(28, 23, 38, 235), false, false));
            Make("HUD_PetBadgeFrame", 24, 24, new Vector4(6, 6, 6, 6), (px, w, h) => DrawBevelBox(px, w, h, new Color32(70, 144, 102, 255), new Color32(132, 218, 162, 255), SlateDark, false, true));
            Make("HUD_QuestTrackerFrame", 24, 24, new Vector4(6, 6, 6, 6), (px, w, h) => DrawBevelBox(px, w, h, BronzeDark, BronzeMid, new Color32(26, 22, 36, 228), false, false));

            // Top-Right square buttons & 16x16 icons
            Make("HUD_TopBtn_Normal", 24, 24, Vector4.zero, (px, w, h) => DrawBevelBox(px, w, h, BronzeMid, GoldBright, SlateMid, false, true));
            Make("HUD_TopBtn_Pressed", 24, 24, Vector4.zero, (px, w, h) => DrawBevelBox(px, w, h, GoldBright, GoldSpec, SlateLight, true, true));
            Make("HUD_TopBtn_Active", 24, 24, Vector4.zero, (px, w, h) => DrawBevelBox(px, w, h, new Color32(74, 168, 104, 255), new Color32(148, 236, 174, 255), new Color32(36, 88, 56, 255), false, true));
            Make("HUD_Icon_Backpack", 16, 16, Vector4.zero, DrawBackpackIcon);
            Make("HUD_Icon_Scroll", 16, 16, Vector4.zero, DrawScrollIcon);
            Make("HUD_Icon_SocialCoop", 16, 16, Vector4.zero, DrawSocialIcon);
            Make("HUD_Icon_AutoSword_On", 16, 16, Vector4.zero, (px, w, h) => DrawAutoSwordIcon(px, w, h, true));
            Make("HUD_Icon_AutoSword_Off", 16, 16, Vector4.zero, (px, w, h) => DrawAutoSwordIcon(px, w, h, false));
            Make("HUD_Icon_Map", 16, 16, Vector4.zero, DrawMapIcon);
            Make("HUD_Icon_Gear", 16, 16, Vector4.zero, DrawGearIcon);
            Make("HUD_NotificationDot", 10, 10, Vector4.zero, DrawNotificationDot);

            // Bottom Hotbar 9-slice wood frame with corner rivets & slots
            Make("HUD_Hotbar_WoodFrame", 36, 36, new Vector4(10, 10, 10, 10), DrawHotbarWoodFrame);
            Make("HUD_Hotbar_Slot_Normal", 24, 24, new Vector4(5, 5, 5, 5), (px, w, h) => DrawBevelBox(px, w, h, WoodDark, BronzeMid, new Color32(34, 26, 36, 240), true, false));
            Make("HUD_Hotbar_Slot_Active", 24, 24, new Vector4(5, 5, 5, 5), (px, w, h) => DrawBevelBox(px, w, h, GoldBright, GoldSpec, new Color32(74, 54, 28, 250), false, true));

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            for (int i = 0; i < pendingImports.Count; i++)
            {
                var (path, border) = pendingImports[i];
                ConfigureSpriteImporter(path, border);
                string key = Path.GetFileNameWithoutExtension(path);
                map[key] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }

            return new SpriteSet(map);
        }

        private static void ConfigureSpriteImporter(string assetPath, Vector4 border)
        {
            if (AssetImporter.GetAtPath(assetPath) is not TextureImporter ti) return;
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

        private static void Plot(Color32[] px, int w, int h, int x, int y, Color32 c)
        {
            if (x >= 0 && x < w && y >= 0 && y < h) px[y * w + x] = c;
        }

        private static void DrawBevelBox(Color32[] px, int w, int h, Color32 rim, Color32 rimHi, Color32 fill, bool recessed, bool cornerRivets)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int dx = Mathf.Min(x, w - 1 - x);
                int dy = Mathf.Min(y, h - 1 - y);
                if (dx == 0 && dy == 0) continue; // 1px chamfered pixel corners
                if (dx == 0 || dy == 0 || (dx == 1 && dy == 1))
                {
                    Plot(px, w, h, x, y, Outline);
                    continue;
                }

                bool topEdge = y == h - 2 || y == h - 3;
                bool botEdge = y == 1 || y == 2;
                bool leftEdge = x == 1 || x == 2;
                bool rightEdge = x == w - 2 || x == w - 3;

                if (dx == 1 || dy == 1)
                {
                    bool isHighlight = recessed ? (botEdge || rightEdge) : (topEdge || leftEdge);
                    Plot(px, w, h, x, y, isHighlight ? rimHi : rim);
                }
                else if (dx == 2 || dy == 2)
                {
                    bool isHighlight = recessed ? (y == 2 || x == w - 3) : (y == h - 3 || x == 2);
                    Plot(px, w, h, x, y, isHighlight ? rim : ShadowDark);
                }
                else
                {
                    Color32 c = fill;
                    if (!recessed && y > h - 6) c = Color32.Lerp(fill, rimHi, 0.12f);
                    else if (!recessed && y < 5) c = Color32.Lerp(fill, Outline, 0.22f);
                    Plot(px, w, h, x, y, c);
                }
            }

            if (cornerRivets && w >= 20 && h >= 20)
            {
                int[] rx = { 3, w - 4 };
                int[] ry = { 3, h - 4 };
                foreach (int cx in rx)
                foreach (int cy in ry)
                {
                    Plot(px, w, h, cx, cy, GoldBright);
                    Plot(px, w, h, cx, cy + 1, GoldSpec);
                    Plot(px, w, h, cx + (cx < w / 2 ? -1 : 1), cy, BronzeDark);
                }
            }
        }

        private static void DrawHotbarWoodFrame(Color32[] px, int w, int h)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int dx = Mathf.Min(x, w - 1 - x);
                int dy = Mathf.Min(y, h - 1 - y);
                if (dx + dy <= 1) continue;
                if (dx == 0 || dy == 0 || dx + dy == 2)
                {
                    Plot(px, w, h, x, y, Outline);
                    continue;
                }
                if (dx == 1 || dy == 1)
                {
                    Plot(px, w, h, x, y, (y >= h - 3 || x <= 2) ? WoodHighlight : WoodDark);
                    continue;
                }
                if (dx == 2 || dy == 2)
                {
                    Plot(px, w, h, x, y, WoodLight);
                    continue;
                }
                if (dx <= 5 || dy <= 5)
                {
                    bool grain = ((x + y * 3) % 7 == 0) || (y == 4 || y == h - 5);
                    Plot(px, w, h, x, y, grain ? WoodDark : WoodMid);
                    continue;
                }
                if (dx == 6 || dy == 6)
                {
                    Plot(px, w, h, x, y, Outline);
                    continue;
                }
                Plot(px, w, h, x, y, new Color32(28, 22, 32, 238));
            }

            // Bronze corner brackets + specular rivets
            int[] cx = { 3, w - 5 };
            int[] cy = { 3, h - 5 };
            foreach (int bx in cx)
            foreach (int by in cy)
            {
                for (int oy = 0; oy < 2; oy++)
                for (int ox = 0; ox < 2; ox++)
                    Plot(px, w, h, bx + ox, by + oy, (ox == 0 && oy == 1) ? GoldSpec : GoldBright);
            }
        }

        private static void DrawCircleButton(Color32[] px, int w, int h, Color32 rim, Color32 rimHi, Color32 fill, bool pressed, bool ornate = false)
        {
            float cx = (w - 1) * 0.5f;
            float cy = (h - 1) * 0.5f;
            float rOuter = Mathf.Min(w, h) * 0.5f - 0.5f;
            float rRim = rOuter - 1.3f;
            float rInner = rOuter - (ornate ? 4.2f : 3.4f);

            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                if (d > rOuter) continue;
                if (d > rRim)
                {
                    Plot(px, w, h, x, y, Outline);
                }
                else if (d > rInner)
                {
                    bool topLight = pressed ? (y < cy) : (y > cy + 1f);
                    Plot(px, w, h, x, y, topLight ? rimHi : rim);
                }
                else if (d > rInner - 1.0f)
                {
                    Plot(px, w, h, x, y, Outline);
                }
                else
                {
                    Color32 c = fill;
                    if (!pressed && y > cy + 2f && d < rInner - 2f)
                        c = Color32.Lerp(fill, Color.white, 0.22f);
                    else if (y < cy - 2f)
                        c = Color32.Lerp(fill, Outline, 0.28f);
                    Plot(px, w, h, x, y, c);
                }
            }

            if (ornate)
            {
                int m = w / 2;
                Plot(px, w, h, m, h - 3, GoldSpec);
                Plot(px, w, h, m, 2, GoldBright);
                Plot(px, w, h, 2, m, GoldBright);
                Plot(px, w, h, w - 3, m, GoldBright);
            }
        }

        private static void DrawSolidCircle(Color32[] px, int w, int h)
        {
            float cx = (w - 1) * 0.5f;
            float cy = (h - 1) * 0.5f;
            float r = Mathf.Min(w, h) * 0.5f - 0.5f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                if (d <= r) Plot(px, w, h, x, y, new Color32(255, 255, 255, 255));
            }
        }

        private static void DrawDPadPlaque(Color32[] px, int w, int h, bool left, bool pressed)
        {
            Color32 rim = pressed ? GoldBright : BronzeMid;
            Color32 rimHi = pressed ? GoldSpec : GoldBright;
            Color32 fill = pressed ? new Color32(72, 66, 98, 250) : SlateMid;
            DrawBevelBox(px, w, h, rim, rimHi, fill, pressed, false);

            // Carved directional arrow in center
            int cx = w / 2;
            int cy = h / 2;
            Color32 arrowFill = pressed ? GoldSpec : Parchment;
            Color32 arrowEdge = Outline;
            for (int dy = -6; dy <= 6; dy++)
            {
                int span = 6 - Mathf.Abs(dy);
                for (int s = 0; s <= span; s++)
                {
                    int ax = left ? (cx - 4 + s) : (cx + 4 - s);
                    Plot(px, w, h, ax, cy + dy, (s == 0 || Mathf.Abs(dy) == 6 - s) ? arrowEdge : arrowFill);
                }
            }
        }

        private static void DrawBarFill(Color32[] px, int w, int h)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                byte v = y >= h - 2 ? (byte)255 : (y <= 1 ? (byte)195 : (byte)235);
                Plot(px, w, h, x, y, new Color32(v, v, v, 255));
            }
        }

        private static void DrawSwordIcon(Color32[] px, int w, int h)
        {
            Color32 steel = new(226, 236, 248, 255);
            Color32 steelHi = Color.white;
            for (int i = 6; i <= 19; i++)
            {
                Plot(px, w, h, i, i, steelHi);
                Plot(px, w, h, i - 1, i, steel);
                Plot(px, w, h, i, i - 1, new Color32(158, 174, 198, 255));
                Plot(px, w, h, i - 2, i, Outline);
                Plot(px, w, h, i, i - 2, Outline);
            }
            Plot(px, w, h, 20, 20, steelHi);
            Plot(px, w, h, 20, 19, Outline);
            Plot(px, w, h, 19, 20, Outline);
            // Crossguard & hilt
            for (int k = -3; k <= 3; k++)
            {
                Plot(px, w, h, 8 + k, 8 - k, GoldBright);
                Plot(px, w, h, 8 + k, 7 - k, Outline);
            }
            for (int i = 3; i <= 6; i++)
            {
                Plot(px, w, h, i, i, BronzeMid);
                Plot(px, w, h, i - 1, i, Outline);
                Plot(px, w, h, i, i - 1, Outline);
            }
            Plot(px, w, h, 3, 3, GoldSpec);
        }

        private static void DrawBootIcon(Color32[] px, int w, int h)
        {
            Color32 leather = new(228, 172, 92, 255);
            Color32 cuff = Parchment;
            // Upward arrow + winged boot silhouette
            for (int y = 4; y <= 14; y++)
            for (int x = 6; x <= 11; x++)
                Plot(px, w, h, x, y, y >= 12 ? cuff : leather);
            for (int y = 4; y <= 7; y++)
            for (int x = 11; x <= 15; x++)
                Plot(px, w, h, x, y, leather);
            // Up arrow wing accent
            for (int i = 0; i < 4; i++)
            {
                Plot(px, w, h, 14, 12 + i, GoldSpec);
                Plot(px, w, h, 14 - i, 15 - i, GoldBright);
                Plot(px, w, h, 14 + i, 15 - i, GoldBright);
            }
        }

        private static void DrawDashWindIcon(Color32[] px, int w, int h)
        {
            Color32 wind = new(214, 246, 255, 255);
            Color32 trail = new(118, 212, 248, 255);
            for (int x = 3; x <= 15; x++) Plot(px, w, h, x, 13, x > 10 ? wind : trail);
            for (int x = 5; x <= 17; x++) Plot(px, w, h, x, 10, x > 11 ? Color.white : wind);
            for (int x = 3; x <= 14; x++) Plot(px, w, h, x, 7, x > 9 ? wind : trail);
            Plot(px, w, h, 15, 11, Color.white);
            Plot(px, w, h, 15, 9, Color.white);
            Plot(px, w, h, 14, 12, wind);
            Plot(px, w, h, 14, 8, wind);
        }

        private static void DrawSkillHeavyIcon(Color32[] px, int w, int h)
        {
            // Fiery cleave arc
            for (int y = 4; y < 16; y++)
            for (int x = 4; x < 16; x++)
            {
                int d = (x - 6) * (x - 6) + (y - 6) * (y - 6);
                if (d >= 45 && d <= 98 && (x > 8 || y > 8))
                    Plot(px, w, h, x, y, d > 78 ? GoldSpec : new Color32(255, 134, 72, 255));
            }
            DrawSwordIcon(px, 20, 20);
        }

        private static void DrawSkillMagicIcon(Color32[] px, int w, int h)
        {
            Color32 core = new(244, 224, 255, 255);
            Color32 aura = new(168, 96, 255, 255);
            for (int y = 3; y < 17; y++)
            for (int x = 3; x < 17; x++)
            {
                int man = Mathf.Abs(x - 10) + Mathf.Abs(y - 10);
                if (man <= 2) Plot(px, w, h, x, y, Color.white);
                else if (man <= 4) Plot(px, w, h, x, y, core);
                else if (man <= 6 || ((x == 10 || y == 10) && man <= 8)) Plot(px, w, h, x, y, aura);
            }
        }

        private static void DrawSkillShieldIcon(Color32[] px, int w, int h)
        {
            for (int y = 3; y <= 16; y++)
            for (int x = 4; x <= 15; x++)
            {
                int dx = Mathf.Abs(x - 9);
                if (y < 7 && dx > (y - 2)) continue;
                bool edge = y == 16 || x == 4 || x == 15 || (y < 7 && dx == (y - 2));
                Plot(px, w, h, x, y, edge ? GoldBright : new Color32(82, 136, 208, 255));
            }
            for (int y = 6; y <= 13; y++) Plot(px, w, h, 9, y, GoldSpec);
            for (int x = 7; x <= 12; x++) Plot(px, w, h, x, 10, GoldSpec);
        }

        private static void DrawSkillHealIcon(Color32[] px, int w, int h)
        {
            Color32 green = new(118, 242, 152, 255);
            for (int y = 4; y <= 15; y++)
            for (int x = 8; x <= 11; x++) Plot(px, w, h, x, y, y > 13 ? Color.white : green);
            for (int x = 4; x <= 15; x++)
            for (int y = 8; y <= 11; y++) Plot(px, w, h, x, y, y > 10 ? Color.white : green);
        }

        private static void DrawSparkIcon(Color32[] px, int w, int h)
        {
            for (int i = 2; i < 14; i++)
            {
                Plot(px, w, h, 8, i, GoldBright);
                Plot(px, w, h, i, 8, GoldBright);
            }
            for (int y = 6; y <= 10; y++)
            for (int x = 6; x <= 10; x++)
                if (Mathf.Abs(x - 8) + Mathf.Abs(y - 8) <= 2) Plot(px, w, h, x, y, GoldSpec);
        }

        private static void DrawBackpackIcon(Color32[] px, int w, int h)
        {
            for (int y = 2; y <= 12; y++)
            for (int x = 3; x <= 12; x++)
            {
                bool edge = y == 2 || y == 12 || x == 3 || x == 12;
                Plot(px, w, h, x, y, edge ? Outline : (y >= 9 ? WoodLight : WoodMid));
            }
            for (int x = 5; x <= 10; x++) Plot(px, w, h, x, 8, GoldBright);
            Plot(px, w, h, 7, 7, GoldSpec);
            Plot(px, w, h, 8, 7, GoldSpec);
            for (int x = 6; x <= 9; x++) Plot(px, w, h, x, 13, BronzeMid);
        }

        private static void DrawScrollIcon(Color32[] px, int w, int h)
        {
            for (int y = 3; y <= 13; y++)
            for (int x = 4; x <= 11; x++)
                Plot(px, w, h, x, y, (y == 3 || y == 13 || x == 4 || x == 11) ? BronzeDark : Parchment);
            for (int x = 3; x <= 12; x++)
            {
                Plot(px, w, h, x, 13, GoldBright);
                Plot(px, w, h, x, 3, BronzeMid);
            }
            for (int x = 6; x <= 9; x++)
            {
                Plot(px, w, h, x, 10, WoodDark);
                Plot(px, w, h, x, 8, WoodDark);
                Plot(px, w, h, x, 6, WoodDark);
            }
        }

        private static void DrawSocialIcon(Color32[] px, int w, int h)
        {
            Color32 c1 = new(132, 214, 255, 255);
            Color32 c2 = GoldBright;
            // Two side-by-side silhouettes
            for (int y = 8; y <= 12; y++)
            for (int x = 3; x <= 6; x++) Plot(px, w, h, x, y, c1);
            for (int y = 3; y <= 7; y++)
            for (int x = 2; x <= 7; x++) Plot(px, w, h, x, y, c1);
            for (int y = 7; y <= 11; y++)
            for (int x = 9; x <= 12; x++) Plot(px, w, h, x, y, c2);
            for (int y = 2; y <= 6; y++)
            for (int x = 8; x <= 13; x++) Plot(px, w, h, x, y, c2);
        }

        private static void DrawAutoSwordIcon(Color32[] px, int w, int h, bool on)
        {
            Color32 blade = on ? GoldSpec : new Color32(170, 178, 194, 255);
            for (int i = 4; i <= 12; i++)
            {
                Plot(px, w, h, i, i, blade);
                Plot(px, w, h, i - 1, i, on ? GoldBright : new Color32(126, 134, 148, 255));
            }
            Plot(px, w, h, 4, 6, BronzeMid);
            Plot(px, w, h, 6, 4, BronzeMid);
            if (on)
            {
                Plot(px, w, h, 12, 5, new Color32(126, 244, 168, 255));
                Plot(px, w, h, 13, 6, new Color32(126, 244, 168, 255));
                Plot(px, w, h, 11, 6, new Color32(126, 244, 168, 255));
                Plot(px, w, h, 12, 7, new Color32(126, 244, 168, 255));
            }
        }

        private static void DrawMapIcon(Color32[] px, int w, int h)
        {
            for (int y = 3; y <= 12; y++)
            for (int x = 2; x <= 13; x++)
            {
                int fold = (x < 6) ? 0 : (x < 10 ? 1 : 0);
                int yy = y + fold;
                if (yy > 13) continue;
                bool edge = x == 2 || x == 13 || y == 3 || y == 12;
                Plot(px, w, h, x, yy, edge ? WoodDark : Parchment);
            }
            Plot(px, w, h, 5, 7, new Color32(216, 66, 66, 255));
            Plot(px, w, h, 6, 8, new Color32(216, 66, 66, 255));
            Plot(px, w, h, 9, 9, new Color32(74, 152, 92, 255));
        }

        private static void DrawGearIcon(Color32[] px, int w, int h)
        {
            Color32 gear = new(218, 224, 236, 255);
            for (int y = 2; y <= 13; y++)
            for (int x = 2; x <= 13; x++)
            {
                float d = Mathf.Sqrt((x - 7.5f) * (x - 7.5f) + (y - 7.5f) * (y - 7.5f));
                if (d >= 2.2f && d <= 4.8f) Plot(px, w, h, x, y, gear);
            }
            int[] t = { 7, 8 };
            foreach (int k in t)
            {
                Plot(px, w, h, k, 2, gear); Plot(px, w, h, k, 13, gear);
                Plot(px, w, h, 2, k, gear); Plot(px, w, h, 13, k, gear);
            }
            Plot(px, w, h, 3, 3, gear); Plot(px, w, h, 12, 3, gear);
            Plot(px, w, h, 3, 12, gear); Plot(px, w, h, 12, 12, gear);
        }

        private static void DrawNotificationDot(Color32[] px, int w, int h)
        {
            float c = (w - 1) * 0.5f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                if (d <= 4.6f) Plot(px, w, h, x, y, d > 3.5f ? Outline : new Color32(255, 76, 86, 255));
            }
            Plot(px, w, h, 3, 6, GoldSpec);
        }

        // =====================================================================
        // PART B: APPLY REDESIGN TO ALL 4 PLAYABLE SCENES
        // =====================================================================
        private static void ApplyRedesignToScene(Scene scene, SpriteSet s)
        {
            GameObject canvasGo = Array.Find(scene.GetRootGameObjects(), go => go.name == "HUDCanvas");
            if (canvasGo == null) return;
            Transform safeRoot = canvasGo.transform.Find("SafeAreaRoot") ?? canvasGo.transform;

            var hud = canvasGo.GetComponentInChildren<HUDController>(true);
            var touch = canvasGo.GetComponentInChildren<TouchControls>(true);
            var hotbar = canvasGo.GetComponentInChildren<HotbarUI>(true);
            var petHud = canvasGo.GetComponentInChildren<PetInfoHUD>(true);
            var questHud = canvasGo.GetComponentInChildren<QuestTrackerHUD>(true);
            var minimapHud = canvasGo.GetComponentInChildren<MinimapHUD>(true);

            ApplyTouchControlsRedesign(touch, safeRoot, s);
            ApplyTopLeftHudRedesign(hud, safeRoot, petHud, questHud, s);
            ApplyTopRightHudRedesign(hud, safeRoot, minimapHud, s);
            ApplyHotbarRedesign(hotbar, s);
        }

        private static void ApplyTouchControlsRedesign(TouchControls touch, Transform safeRoot, SpriteSet s)
        {
            if (touch == null) return;
            Transform tcRoot = touch.transform;

            // Left D-Pad Cluster
            Transform leftCluster = tcRoot.Find("LeftCluster");
            if (leftCluster is RectTransform lcRt)
            {
                lcRt.sizeDelta = new Vector2(310f, 144f);
                var pad = leftCluster.GetComponentInChildren<TouchDirectionPad>(true);
                if (pad != null)
                {
                    ((RectTransform)pad.transform).sizeDelta = new Vector2(310f, 144f);
                    Transform leftArrow = pad.transform.Find("LeftArrow");
                    Transform rightArrow = pad.transform.Find("RightArrow");
                    Transform knob = pad.transform.Find("JoystickKnob");

                    if (leftArrow is RectTransform laRt)
                    {
                        laRt.anchorMin = laRt.anchorMax = laRt.pivot = Vector2.zero;
                        laRt.anchoredPosition = new Vector2(8f, 10f);
                        laRt.sizeDelta = new Vector2(140f, 124f);
                        var img = laRt.GetComponent<Image>();
                        if (img != null) { img.sprite = s.DPadLeftNormal; img.type = Image.Type.Simple; img.color = Color.white; }
                        DisableChildLabel(laRt);
                    }
                    if (rightArrow is RectTransform raRt)
                    {
                        raRt.anchorMin = raRt.anchorMax = raRt.pivot = Vector2.zero;
                        raRt.anchoredPosition = new Vector2(162f, 10f);
                        raRt.sizeDelta = new Vector2(140f, 124f);
                        var img = raRt.GetComponent<Image>();
                        if (img != null) { img.sprite = s.DPadRightNormal; img.type = Image.Type.Simple; img.color = Color.white; }
                        DisableChildLabel(raRt);
                    }
                    if (knob is RectTransform kRt)
                    {
                        kRt.sizeDelta = new Vector2(64f, 64f);
                        var kImg = kRt.GetComponent<Image>();
                        if (kImg != null) { kImg.sprite = s.DPadKnob; kImg.type = Image.Type.Simple; kImg.color = Color.white; }
                    }

                    var soPad = new SerializedObject(pad);
                    SetProp(soPad, "leftNormalSprite", s.DPadLeftNormal);
                    SetProp(soPad, "leftPressedSprite", s.DPadLeftPressed);
                    SetProp(soPad, "rightNormalSprite", s.DPadRightNormal);
                    SetProp(soPad, "rightPressedSprite", s.DPadRightPressed);
                    SetProp(soPad, "knobSprite", s.DPadKnob);
                    soPad.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            // Right Ergonomic Thumb Arc Cluster
            Transform rightCluster = tcRoot.Find("RightCluster");
            if (rightCluster is RectTransform rcRt)
            {
                rcRt.anchorMin = rcRt.anchorMax = rcRt.pivot = new Vector2(1f, 0f);
                rcRt.anchoredPosition = new Vector2(-20f, 64f);
                rcRt.sizeDelta = new Vector2(380f, 330f);

                // 1. Primary Attack (bottom-right)
                var atk = rightCluster.Find("Btn_Attack") as RectTransform;
                if (atk != null)
                {
                    ConfigureCircleHoldButton(atk, new Vector2(180f, 4f), new Vector2(152f, 152f),
                        s.AttackNormal, s.AttackPressed, s.IconSword, 92f);
                }

                // 2. Jump (bottom-left of Attack, 10px gap)
                var jmp = rightCluster.Find("Btn_Jump") as RectTransform;
                if (jmp != null)
                {
                    ConfigureCircleHoldButton(jmp, new Vector2(66f, 8f), new Vector2(104f, 104f),
                        s.JumpNormal, s.JumpPressed, s.IconJumpBoot, 60f);
                }

                // 3. Dodge (upper-left of Attack)
                var dodge = rightCluster.Find("Btn_Dodge") as RectTransform;
                Image dodgeCd = null;
                TextMeshProUGUI dodgeCdTxt = null;
                if (dodge != null)
                {
                    ConfigureCircleActionButton(dodge, new Vector2(112f, 118f), new Vector2(84f, 84f),
                        s.DodgeNormal, s.DodgePressed, s.IconDashWind, 48f, s.CooldownCircle, false,
                        out _, out dodgeCd, out dodgeCdTxt, out _);
                }

                // 4. Skill 1 (top-center of arc)
                var sk1 = rightCluster.Find("Btn_Skill1") as RectTransform;
                Image sk1Icon = null, sk1Cd = null;
                TextMeshProUGUI sk1Mp = null;
                if (sk1 != null)
                {
                    ConfigureCircleActionButton(sk1, new Vector2(194f, 166f), new Vector2(84f, 84f),
                        s.Skill1Normal, s.Skill1Pressed, s.IconSkillHeavy, 48f, s.CooldownCircle, true,
                        out sk1Icon, out sk1Cd, out _, out sk1Mp);
                }

                // 5. Skill 2 (top-right of arc)
                var sk2 = rightCluster.Find("Btn_Skill2") as RectTransform;
                Image sk2Icon = null, sk2Cd = null;
                TextMeshProUGUI sk2Mp = null;
                if (sk2 != null)
                {
                    ConfigureCircleActionButton(sk2, new Vector2(286f, 146f), new Vector2(84f, 84f),
                        s.Skill2Normal, s.Skill2Pressed, s.IconSkillMagic, 48f, s.CooldownCircle, true,
                        out sk2Icon, out sk2Cd, out _, out sk2Mp);
                }

                // 6. Contextual Interact Pill floating above the arc
                var interact = rightCluster.Find("InteractButton") as RectTransform;
                if (interact != null)
                {
                    interact.anchorMin = interact.anchorMax = interact.pivot = Vector2.zero;
                    interact.anchoredPosition = new Vector2(106f, 266f);
                    interact.sizeDelta = new Vector2(264f, 52f);
                    var bg = interact.GetComponent<Image>();
                    if (bg != null)
                    {
                        bg.sprite = s.InteractNormal;
                        bg.type = Image.Type.Sliced;
                        bg.pixelsPerUnitMultiplier = 3.125f;
                        bg.color = Color.white;
                    }
                    var btn = interact.GetComponent<Button>();
                    if (btn != null)
                    {
                        btn.transition = Selectable.Transition.SpriteSwap;
                        btn.spriteState = new SpriteState { pressedSprite = s.InteractPressed };
                    }
                    Image ic = EnsureChildImage(interact, "Icon", new Vector2(24f, 24f), s.IconInteractSpark);
                    var icRt = ic.rectTransform;
                    icRt.anchorMin = icRt.anchorMax = new Vector2(0f, 0.5f);
                    icRt.pivot = new Vector2(0f, 0.5f);
                    icRt.anchoredPosition = new Vector2(14f, 0f);
                    var lbl = interact.Find("Label")?.GetComponent<TextMeshProUGUI>();
                    if (lbl != null)
                    {
                        lbl.gameObject.SetActive(true);
                        lbl.rectTransform.anchorMin = Vector2.zero;
                        lbl.rectTransform.anchorMax = Vector2.one;
                        lbl.rectTransform.offsetMin = new Vector2(42f, 4f);
                        lbl.rectTransform.offsetMax = new Vector2(-12f, -4f);
                        lbl.fontSize = 18f;
                        lbl.enableAutoSizing = true;
                        lbl.fontSizeMin = 12f;
                        lbl.fontSizeMax = 19f;
                        lbl.alignment = TextAlignmentOptions.MidlineLeft;
                        lbl.color = Parchment;
                    }
                }

                var soTouch = new SerializedObject(touch);
                SetProp(soTouch, "dodgeCooldownOverlay", dodgeCd);
                SetProp(soTouch, "dodgeCooldownText", dodgeCdTxt);
                SetProp(soTouch, "skill1IconImage", sk1Icon);
                SetProp(soTouch, "skill1CooldownOverlay", sk1Cd);
                SetProp(soTouch, "skill1MpCostText", sk1Mp);
                SetProp(soTouch, "skill2IconImage", sk2Icon);
                SetProp(soTouch, "skill2CooldownOverlay", sk2Cd);
                SetProp(soTouch, "skill2MpCostText", sk2Mp);
                SetProp(soTouch, "defaultAttackSwordIcon", s.IconSword);
                SetProp(soTouch, "skillIconHeavyStrike", s.IconSkillHeavy);
                SetProp(soTouch, "skillIconMagicBurst", s.IconSkillMagic);
                SetProp(soTouch, "skillIconShield", s.IconSkillShield);
                SetProp(soTouch, "skillIconHeal", s.IconSkillHeal);
                SetProp(soTouch, "skillIconDash", s.IconSkillDash);
                soTouch.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void ConfigureCircleHoldButton(
            RectTransform rt, Vector2 pos, Vector2 size, Sprite normal, Sprite pressed, Sprite icon, float iconSize)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var bg = rt.GetComponent<Image>();
            if (bg != null) { bg.sprite = normal; bg.type = Image.Type.Simple; bg.color = Color.white; }
            DisableChildLabel(rt);
            Image iconImg = EnsureChildImage(rt, "Icon", new Vector2(iconSize, iconSize), icon);
            var hold = rt.GetComponent<TouchHoldButton>();
            if (hold != null)
            {
                var so = new SerializedObject(hold);
                SetProp(so, "backgroundImage", bg);
                SetProp(so, "normalSprite", normal);
                SetProp(so, "pressedSprite", pressed);
                SetProp(so, "iconImage", iconImg);
                SetProp(so, "defaultIconSprite", icon);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void ConfigureCircleActionButton(
            RectTransform rt, Vector2 pos, Vector2 size, Sprite normal, Sprite pressed, Sprite icon, float iconSize,
            Sprite cdCircle, bool withMpCost, out Image iconImg, out Image cdOverlay, out TextMeshProUGUI cdText, out TextMeshProUGUI mpText)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var bg = rt.GetComponent<Image>();
            if (bg != null) { bg.sprite = normal; bg.type = Image.Type.Simple; bg.color = Color.white; }
            var btn = rt.GetComponent<Button>();
            if (btn != null)
            {
                btn.transition = Selectable.Transition.SpriteSwap;
                btn.spriteState = new SpriteState { pressedSprite = pressed };
            }
            DisableChildLabel(rt);
            iconImg = EnsureChildImage(rt, "Icon", new Vector2(iconSize, iconSize), icon);

            cdOverlay = EnsureChildImage(rt, "CooldownOverlay", size - new Vector2(10f, 10f), cdCircle);
            cdOverlay.type = Image.Type.Filled;
            cdOverlay.fillMethod = Image.FillMethod.Radial360;
            cdOverlay.fillOrigin = (int)Image.Origin360.Top;
            cdOverlay.fillClockwise = false;
            cdOverlay.fillAmount = 0f;
            cdOverlay.color = new Color32(10, 12, 22, 185);
            cdOverlay.enabled = false;

            cdText = null;
            if (!withMpCost)
            {
                cdText = EnsureChildText(rt, "CooldownText", "", 18f, TextAlignmentOptions.Center, Color.white);
                cdText.rectTransform.anchorMin = Vector2.zero;
                cdText.rectTransform.anchorMax = Vector2.one;
                cdText.rectTransform.offsetMin = Vector2.zero;
                cdText.rectTransform.offsetMax = Vector2.zero;
                cdText.enabled = false;
                mpText = null;
            }
            else
            {
                mpText = EnsureChildText(rt, "MpCost", "", 15f, TextAlignmentOptions.BottomRight, new Color32(138, 224, 255, 255));
                mpText.rectTransform.anchorMin = Vector2.zero;
                mpText.rectTransform.anchorMax = Vector2.one;
                mpText.rectTransform.offsetMin = new Vector2(4f, 4f);
                mpText.rectTransform.offsetMax = new Vector2(-6f, -4f);
                mpText.enabled = false;
            }
        }

        private static void ApplyTopLeftHudRedesign(HUDController hud, Transform safeRoot, PetInfoHUD petHud, QuestTrackerHUD questHud, SpriteSet s)
        {
            var vitals = safeRoot.Find("VitalsPanel") as RectTransform;
            if (vitals != null)
            {
                vitals.anchorMin = vitals.anchorMax = vitals.pivot = new Vector2(0f, 1f);
                vitals.anchoredPosition = new Vector2(16f, -14f);
                vitals.sizeDelta = new Vector2(388f, 108f);
                var vImg = vitals.GetComponent<Image>();
                if (vImg != null)
                {
                    vImg.sprite = s.VitalsFrame;
                    vImg.type = Image.Type.Sliced;
                    vImg.pixelsPerUnitMultiplier = 2.083333f;
                    vImg.color = Color.white;
                }
                Transform inner = vitals.Find("Inner");
                if (inner != null) inner.gameObject.SetActive(false);

                var portraitFrame = vitals.Find("HeroPortraitFrame") as RectTransform;
                if (portraitFrame != null)
                {
                    portraitFrame.anchorMin = portraitFrame.anchorMax = portraitFrame.pivot = new Vector2(0f, 0.5f);
                    portraitFrame.anchoredPosition = new Vector2(12f, 2f);
                    portraitFrame.sizeDelta = new Vector2(82f, 82f);
                    var pfImg = portraitFrame.GetComponent<Image>();
                    if (pfImg != null)
                    {
                        pfImg.sprite = s.PortraitFrame;
                        pfImg.type = Image.Type.Sliced;
                        pfImg.pixelsPerUnitMultiplier = 2.083333f;
                        pfImg.color = Color.white;
                    }
                    var hpRt = portraitFrame.Find("HeroPortrait") as RectTransform;
                    if (hpRt != null)
                    {
                        hpRt.offsetMin = new Vector2(8f, 8f);
                        hpRt.offsetMax = new Vector2(-8f, -8f);
                    }
                }

                // Level medal in lower corner of portrait
                Transform lvlBadge = safeRoot.Find("LevelBadge") ?? vitals.Find("LevelBadge") ?? vitals.Find("LevelMedalFrame/LevelBadge");
                if (lvlBadge is RectTransform lbRt)
                {
                    var medal = vitals.Find("LevelMedalFrame") as RectTransform;
                    if (medal == null)
                    {
                        var mGo = new GameObject("LevelMedalFrame", typeof(RectTransform), typeof(Image));
                        mGo.transform.SetParent(vitals, false);
                        medal = (RectTransform)mGo.transform;
                    }
                    medal.anchorMin = medal.anchorMax = new Vector2(0f, 0f);
                    medal.pivot = new Vector2(0.5f, 0.5f);
                    medal.anchoredPosition = new Vector2(53f, 15f);
                    medal.sizeDelta = new Vector2(66f, 24f);
                    var mImg = medal.GetComponent<Image>();
                    mImg.sprite = s.LevelMedal;
                    mImg.type = Image.Type.Sliced;
                    mImg.pixelsPerUnitMultiplier = 3.125f;
                    mImg.color = Color.white;
                    mImg.raycastTarget = false;

                    lbRt.SetParent(medal, false);
                    lbRt.anchorMin = Vector2.zero;
                    lbRt.anchorMax = Vector2.one;
                    lbRt.offsetMin = new Vector2(4f, 1f);
                    lbRt.offsetMax = new Vector2(-4f, -1f);
                    var tmp = lbRt.GetComponent<TextMeshProUGUI>();
                    if (tmp != null)
                    {
                        tmp.fontSize = 14f;
                        tmp.enableAutoSizing = true;
                        tmp.fontSizeMin = 10f;
                        tmp.fontSizeMax = 15f;
                        tmp.fontStyle = FontStyles.Bold;
                        tmp.alignment = TextAlignmentOptions.Center;
                        tmp.color = GoldSpec;
                        tmp.raycastTarget = false;
                    }
                }

                StyleVitalBar(vitals.Find("Bar_HP") as RectTransform, -15f, s.BarFrame, s.BarFill);
                StyleVitalBar(vitals.Find("Bar_MP") as RectTransform, -50f, s.BarFrame, s.BarFill);

                var xpBg = vitals.Find("XPBarBackground") as RectTransform;
                if (xpBg != null)
                {
                    xpBg.anchorMin = xpBg.anchorMax = xpBg.pivot = Vector2.zero;
                    xpBg.anchoredPosition = new Vector2(134f, 10f);
                    xpBg.sizeDelta = new Vector2(240f, 8f);
                    var bgImg = xpBg.GetComponent<Image>();
                    if (bgImg != null)
                    {
                        bgImg.sprite = s.BarFrame;
                        bgImg.type = Image.Type.Sliced;
                        bgImg.pixelsPerUnitMultiplier = 4.1667f;
                        bgImg.color = Color.white;
                    }
                    var xpFill = xpBg.Find("XPBarFill") as RectTransform;
                    if (xpFill != null)
                    {
                        xpFill.anchorMin = Vector2.zero;
                        xpFill.anchorMax = Vector2.one;
                        xpFill.offsetMin = new Vector2(3f, 2f);
                        xpFill.offsetMax = new Vector2(-3f, -2f);
                        var fImg = xpFill.GetComponent<Image>();
                        if (fImg != null) { fImg.sprite = s.BarFill; fImg.color = new Color32(82, 219, 160, 255); }
                    }
                }
            }

            // Currency strip directly below VitalsPanel
            var currency = safeRoot.Find("HudCurrencyStrip") as RectTransform;
            if (currency != null)
            {
                currency.anchorMin = currency.anchorMax = currency.pivot = new Vector2(0f, 1f);
                currency.anchoredPosition = new Vector2(16f, -126f);
                currency.sizeDelta = new Vector2(336f, 30f);
                string[] chips = { "HudGoldChip", "HudTokenChip", "HudGemChip" };
                for (int i = 0; i < chips.Length; i++)
                {
                    var chip = currency.Find(chips[i]) as RectTransform;
                    if (chip == null) continue;
                    chip.anchoredPosition = new Vector2(i * 114f, 0f);
                    chip.sizeDelta = new Vector2(108f, 28f);
                    var cImg = chip.GetComponent<Image>();
                    if (cImg != null)
                    {
                        cImg.sprite = s.CurrencyPill;
                        cImg.type = Image.Type.Sliced;
                        cImg.pixelsPerUnitMultiplier = 3.125f;
                        cImg.color = Color.white;
                    }
                }
            }

            // FPS Counter placed neatly right of currency strip, clear of QuestTrackerHUD
            var fps = safeRoot.Find("FpsCounterHUD") as RectTransform;
            if (fps != null)
            {
                fps.anchorMin = fps.anchorMax = fps.pivot = new Vector2(0f, 1f);
                fps.anchoredPosition = new Vector2(358f, -128f);
                fps.sizeDelta = new Vector2(84f, 24f);
            }

            // Pet Badge right beside VitalsPanel
            if (petHud != null && petHud.transform is RectTransform petRt)
            {
                petRt.anchorMin = petRt.anchorMax = petRt.pivot = new Vector2(0f, 1f);
                petRt.anchoredPosition = new Vector2(412f, -16f);
                petRt.sizeDelta = new Vector2(176f, 68f);
                var badge = petRt.Find("PetBadge");
                if (badge != null)
                {
                    var bImg = badge.GetComponent<Image>();
                    if (bImg != null)
                    {
                        bImg.sprite = s.PetBadgeFrame;
                        bImg.type = Image.Type.Sliced;
                        bImg.pixelsPerUnitMultiplier = 3.125f;
                        bImg.color = Color.white;
                    }
                    Transform inner = badge.Find("BadgeInner");
                    if (inner != null) inner.gameObject.SetActive(false);
                    if (badge.Find("PetIcon") is RectTransform pi) { pi.anchoredPosition = new Vector2(8f, 0f); pi.sizeDelta = new Vector2(40f, 40f); }
                    if (badge.Find("PetTitle") is RectTransform pt) { pt.anchoredPosition = new Vector2(54f, -8f); pt.sizeDelta = new Vector2(114f, 24f); }
                    if (badge.Find("XpBg") is RectTransform px)
                    {
                        px.anchoredPosition = new Vector2(54f, 12f);
                        px.sizeDelta = new Vector2(112f, 8f);
                        var pxImg = px.Find("XpFill")?.GetComponent<Image>();
                        if (pxImg != null) pxImg.sprite = s.BarFill;
                    }
                }
            }

            // Collapsible Quest Tracker below Currency Strip
            if (questHud != null && questHud.transform is RectTransform qRt)
            {
                HUDController.PositionWidget(qRt, false);
                var qBg = qRt.GetComponent<Image>() ?? qRt.gameObject.AddComponent<Image>();
                qBg.sprite = s.QuestTrackerFrame;
                qBg.type = Image.Type.Sliced;
                qBg.pixelsPerUnitMultiplier = 3.125f;
                qBg.color = Color.white;
                var qBtn = qRt.GetComponent<Button>() ?? qRt.gameObject.AddComponent<Button>();
                qBtn.targetGraphic = qBg;

                var tTxt = EnsureChildText(qRt, "TrackerText", "Misión activa", 13f, TextAlignmentOptions.MidlineLeft, Parchment);
                tTxt.rectTransform.anchorMin = Vector2.zero;
                tTxt.rectTransform.anchorMax = Vector2.one;
                tTxt.rectTransform.offsetMin = new Vector2(12f, 4f);
                tTxt.rectTransform.offsetMax = new Vector2(-28f, -4f);
                tTxt.enableAutoSizing = true;
                tTxt.fontSizeMin = 10f;
                tTxt.fontSizeMax = 17f;

                var chevron = EnsureChildText(qRt, "CollapseChevron", "v", 14f, TextAlignmentOptions.Center, GoldBright);
                chevron.rectTransform.anchorMin = new Vector2(1f, 0.5f);
                chevron.rectTransform.anchorMax = new Vector2(1f, 0.5f);
                chevron.rectTransform.pivot = new Vector2(1f, 0.5f);
                chevron.rectTransform.anchoredPosition = new Vector2(-8f, 0f);
                chevron.rectTransform.sizeDelta = new Vector2(18f, 24f);

                var soQ = new SerializedObject(questHud);
                SetProp(soQ, "trackerText", tTxt);
                SetProp(soQ, "openQuestButton", qBtn);
                SetProp(soQ, "backgroundImage", qBg);
                SetProp(soQ, "frameSprite", s.QuestTrackerFrame);
                SetProp(soQ, "collapseIndicatorText", chevron);
                soQ.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void StyleVitalBar(RectTransform bar, float posY, Sprite barFrame, Sprite barFill)
        {
            if (bar == null) return;
            bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(0f, 1f);
            bar.anchoredPosition = new Vector2(104f, posY);
            bar.sizeDelta = new Vector2(272f, 30f);
            if (bar.Find("Icon") is RectTransform ic) ic.sizeDelta = new Vector2(24f, 24f);
            if (bar.Find("BarTrough") is RectTransform tr)
            {
                tr.anchoredPosition = new Vector2(30f, 0f);
                tr.sizeDelta = new Vector2(240f, 24f);
                var trImg = tr.GetComponent<Image>();
                if (trImg != null)
                {
                    trImg.sprite = barFrame;
                    trImg.type = Image.Type.Sliced;
                    trImg.pixelsPerUnitMultiplier = 3.125f;
                    trImg.color = Color.white;
                }
                if (tr.Find("BarInner") is RectTransform bi)
                {
                    bi.offsetMin = new Vector2(4f, 4f);
                    bi.offsetMax = new Vector2(-4f, -4f);
                    if (bi.Find("Fill")?.GetComponent<Image>() is Image fImg) fImg.sprite = barFill;
                    if (bi.Find("DamageTrail")?.GetComponent<Image>() is Image dImg) dImg.sprite = barFill;
                }
                if (tr.Find("ValueText")?.GetComponent<TextMeshProUGUI>() is TextMeshProUGUI vTxt)
                {
                    vTxt.fontSize = 14f;
                    vTxt.enableAutoSizing = true;
                    vTxt.fontSizeMin = 10f;
                    vTxt.fontSizeMax = 15f;
                    vTxt.fontStyle = FontStyles.Bold;
                    vTxt.outlineWidth = 0.25f;
                    vTxt.outlineColor = Outline;
                }
            }
        }

        private static void ApplyTopRightHudRedesign(HUDController hud, Transform safeRoot, MinimapHUD minimapHud, SpriteSet s)
        {
            if (hud == null) return;
            var soHud = new SerializedObject(hud);

            // Hide legacy TopRightPanel background & ResourceCounters
            Transform oldTopRight = safeRoot.Find("TopRightPanel");
            if (oldTopRight != null)
            {
                if (oldTopRight.TryGetComponent<Image>(out var oldImg)) oldImg.enabled = false;
                Transform rc = oldTopRight.Find("ResourceCounters");
                if (rc != null) rc.gameObject.SetActive(false);
            }

            // Create/reuse clean TopRightIconBar
            var bar = safeRoot.Find("TopRightIconBar") as RectTransform;
            if (bar == null)
            {
                var barGo = new GameObject("TopRightIconBar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
                barGo.transform.SetParent(safeRoot, false);
                bar = (RectTransform)barGo.transform;
            }
            bar.anchorMin = bar.anchorMax = bar.pivot = new Vector2(1f, 1f);
            bar.anchoredPosition = new Vector2(-16f, -14f);
            bar.sizeDelta = new Vector2(440f, 64f);
            var hlg = bar.GetComponent<HorizontalLayoutGroup>() ?? bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.childAlignment = TextAnchor.UpperRight;
            hlg.spacing = 8f;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            Button invBtn = soHud.FindProperty("inventoryButton").objectReferenceValue as Button;
            Button pauseBtn = soHud.FindProperty("pauseButton").objectReferenceValue as Button;
            Button autoBtn = soHud.FindProperty("autoAttackButton").objectReferenceValue as Button;
            Button questsBtn = FindButton(safeRoot, "QuestsButton", "QuickQuestBtn");
            Button coopBtn = FindButton(safeRoot, "CoopButton");
            Button friendsBtn = FindButton(safeRoot, "FriendsButton");
            if (friendsBtn != null) friendsBtn.gameObject.SetActive(false);

            // 1. Social / Co-op
            if (coopBtn != null) FormatTopRightSquareButton(coopBtn, bar, s.TopBtnNormal, s.TopBtnPressed, s.IconSocialCoop, out _);

            // 2. Backpack (Inventory)
            if (invBtn != null) FormatTopRightSquareButton(invBtn, bar, s.TopBtnNormal, s.TopBtnPressed, s.IconBackpack, out _);

            // 3. Quests Scroll + Notification Badge
            GameObject badgeGo = null;
            if (questsBtn != null)
            {
                FormatTopRightSquareButton(questsBtn, bar, s.TopBtnNormal, s.TopBtnPressed, s.IconScroll, out _);
                Image badgeImg = EnsureChildImage((RectTransform)questsBtn.transform, "NotificationBadge", new Vector2(14f, 14f), s.NotificationDot);
                var bRt = badgeImg.rectTransform;
                bRt.anchorMin = bRt.anchorMax = new Vector2(1f, 1f);
                bRt.pivot = new Vector2(1f, 1f);
                bRt.anchoredPosition = new Vector2(-4f, -4f);
                badgeGo = badgeImg.gameObject;
                badgeGo.SetActive(false);
            }

            // 4. Auto-Attack Sword ON/OFF
            Image autoIcon = null;
            if (autoBtn != null)
            {
                FormatTopRightSquareButton(autoBtn, bar, s.TopBtnNormal, s.TopBtnPressed, s.IconAutoOff, out autoIcon);
            }

            // 5. Map Toggle Button
            Button mapBtn = FindButton(safeRoot, "HudMapToggleBtn");
            if (mapBtn == null)
            {
                var mGo = new GameObject("HudMapToggleBtn", typeof(RectTransform), typeof(Image), typeof(Button));
                mGo.transform.SetParent(bar, false);
                mapBtn = mGo.GetComponent<Button>();
            }
            FormatTopRightSquareButton(mapBtn, bar, s.TopBtnActive, s.TopBtnPressed, s.IconMap, out Image mapIcon);

            // 6. Pause Gear
            if (pauseBtn != null) FormatTopRightSquareButton(pauseBtn, bar, s.TopBtnNormal, s.TopBtnPressed, s.IconGear, out _);

            // Wire HUDController
            SetProp(soHud, "autoAttackIconImage", autoIcon);
            SetProp(soHud, "autoAttackOnBgSprite", s.TopBtnActive);
            SetProp(soHud, "autoAttackOffBgSprite", s.TopBtnNormal);
            SetProp(soHud, "autoAttackOnIconSprite", s.IconAutoOn);
            SetProp(soHud, "autoAttackOffIconSprite", s.IconAutoOff);
            SetProp(soHud, "questNotificationBadge", badgeGo);
            soHud.ApplyModifiedPropertiesWithoutUndo();

            // Configure MinimapHUD slim bar cleanly below TopRightIconBar
            if (minimapHud != null && minimapHud.transform is RectTransform mapRt)
            {
                HUDController.PositionWidget(mapRt, true);
                Transform oldToggle = mapRt.Find("MinimapToggleBtn");
                if (oldToggle != null) oldToggle.gameObject.SetActive(false);

                var track = mapRt.Find("MinimapTrack") as RectTransform;
                if (track == null)
                {
                    var trGo = new GameObject("MinimapTrack", typeof(RectTransform), typeof(Image));
                    trGo.transform.SetParent(mapRt, false);
                    track = (RectTransform)trGo.transform;
                }
                track.anchorMin = Vector2.zero;
                track.anchorMax = Vector2.one;
                track.offsetMin = Vector2.zero;
                track.offsetMax = Vector2.zero;
                var trImg = track.GetComponent<Image>();
                trImg.sprite = s.QuestTrackerFrame;
                trImg.type = Image.Type.Sliced;
                trImg.pixelsPerUnitMultiplier = 3.125f;
                trImg.color = Color.white;

                var soMap = new SerializedObject(minimapHud);
                SetProp(soMap, "mapBodyRoot", track.gameObject);
                SetProp(soMap, "trackArea", track);
                SetProp(soMap, "toggleButton", mapBtn);
                SetProp(soMap, "toggleButtonBackground", mapBtn.GetComponent<Image>());
                SetProp(soMap, "toggleButtonIcon", mapIcon);
                SetProp(soMap, "toggleOnBgSprite", s.TopBtnActive);
                SetProp(soMap, "toggleOffBgSprite", s.TopBtnNormal);
                SetProp(soMap, "mapTrackFrameSprite", s.QuestTrackerFrame);
                soMap.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void FormatTopRightSquareButton(
            Button btn, RectTransform bar, Sprite normal, Sprite pressed, Sprite icon, out Image iconImg)
        {
            var rt = (RectTransform)btn.transform;
            rt.SetParent(bar, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(64f, 64f);
            var le = rt.GetComponent<LayoutElement>() ?? rt.gameObject.AddComponent<LayoutElement>();
            le.minWidth = le.preferredWidth = 64f;
            le.minHeight = le.preferredHeight = 64f;

            var bg = rt.GetComponent<Image>();
            if (bg != null)
            {
                bg.sprite = normal;
                bg.type = Image.Type.Simple;
                bg.color = Color.white;
            }
            btn.targetGraphic = bg;
            btn.transition = Selectable.Transition.SpriteSwap;
            btn.spriteState = new SpriteState { pressedSprite = pressed };
            DisableChildLabel(rt);
            iconImg = EnsureChildImage(rt, "Icon", new Vector2(40f, 40f), icon);
        }

        private static void ApplyHotbarRedesign(HotbarUI hotbar, SpriteSet s)
        {
            if (hotbar == null) return;
            var hbRt = (RectTransform)hotbar.transform;
            hbRt.anchorMin = hbRt.anchorMax = new Vector2(0.5f, 0f);
            hbRt.pivot = new Vector2(0.5f, 0f);
            hbRt.anchoredPosition = new Vector2(0f, 18f);
            hbRt.sizeDelta = new Vector2(516f, 104f);

            var frameImg = hotbar.GetComponent<Image>();
            if (frameImg != null)
            {
                frameImg.sprite = s.HotbarWoodFrame;
                frameImg.type = Image.Type.Sliced;
                frameImg.pixelsPerUnitMultiplier = 2.083333f;
                frameImg.color = Color.white;
            }

            var so = new SerializedObject(hotbar);
            var bgs = so.FindProperty("slotBackgrounds");
            if (bgs != null && bgs.isArray)
            {
                for (int i = 0; i < bgs.arraySize; i++)
                {
                    if (bgs.GetArrayElementAtIndex(i).objectReferenceValue is not Image slotBg) continue;
                    var sRt = slotBg.rectTransform;
                    sRt.anchorMin = sRt.anchorMax = sRt.pivot = Vector2.zero;
                    sRt.anchoredPosition = new Vector2(18f + i * 96f, 10f);
                    sRt.sizeDelta = new Vector2(84f, 84f);
                    slotBg.sprite = i == 0 ? s.HotbarSlotActive : s.HotbarSlotNormal;
                    slotBg.type = Image.Type.Sliced;
                    slotBg.pixelsPerUnitMultiplier = 2.083333f;
                    slotBg.color = Color.white;
                }
            }

            SetProp(so, "hotbarFrameSprite", s.HotbarWoodFrame);
            SetProp(so, "slotNormalSprite", s.HotbarSlotNormal);
            SetProp(so, "slotActiveSprite", s.HotbarSlotActive);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // =====================================================================
        // HELPERS
        // =====================================================================
        private static void DisableChildLabel(Transform parent)
        {
            Transform lbl = parent.Find("Label");
            if (lbl != null) lbl.gameObject.SetActive(false);
        }

        private static Image EnsureChildImage(RectTransform parent, string name, Vector2 size, Sprite sprite)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform), typeof(Image));
            if (existing == null) go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>() ?? go.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Simple;
            img.preserveAspect = true;
            img.color = Color.white;
            img.raycastTarget = false;
            return img;
        }

        private static TextMeshProUGUI EnsureChildText(RectTransform parent, string name, string text, float fontSize, TextAlignmentOptions align, Color color)
        {
            Transform existing = parent.Find(name);
            GameObject go = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            if (existing == null) go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>() ?? go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.fontStyle = FontStyles.Bold;
            tmp.alignment = align;
            tmp.color = color;
            tmp.outlineWidth = 0.25f;
            tmp.outlineColor = Outline;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button FindButton(Transform root, params string[] names)
        {
            foreach (Button b in root.GetComponentsInChildren<Button>(true))
            {
                for (int i = 0; i < names.Length; i++)
                {
                    if (b.name == names[i]) return b;
                }
            }
            return null;
        }

        private static void SetProp(SerializedObject so, string propName, UnityEngine.Object value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.objectReferenceValue = value;
        }
    }
}
