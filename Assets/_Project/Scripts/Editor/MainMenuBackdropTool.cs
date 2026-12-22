using System;
using System.Collections.Generic;
using System.IO;
using PixelFrontier.Inventory;
using PixelFrontier.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PixelFrontier.Editor
{
    /// <summary>
    /// Generates an atmospheric 16-bit multi-layer pixel-art backdrop (16 PPU, Point, Uncompressed)
    /// for 01_MainMenu.unity: twilight sky gradient + crescent moon + twinkling stars + drifting clouds,
    /// 3 full-width parallax depth layers (mountains w/ ruined tower, rolling pine hills w/ lit cottages,
    /// detailed foreground camp terrain), unobstructed campfire + Vanguard/Mystic heroes, Light2D flicker,
    /// and rising ember + ambient firefly pixel particles.
    /// </summary>
    public static class MainMenuBackdropTool
    {
        private const string ParallaxDir = "Assets/_Project/Art/Sprites/Parallax/MainMenu";
        private const string UiMenuDir = "Assets/_Project/Art/Sprites/UI/MainMenu";
        private const string MaterialsDir = "Assets/_Project/Art/Materials";
        private const string MainMenuScenePath = "Assets/_Project/Scenes/01_MainMenu.unity";
        private const string ItemDatabasePath = "Assets/_Project/Data/ItemDatabase.asset";

        private static readonly int[,] Bayer4 =
        {
            {  0,  8,  2, 10 },
            { 12,  4, 14,  6 },
            {  3, 11,  1,  9 },
            { 15,  7, 13,  5 }
        };

        [MenuItem("PixelFrontier/Art/Build Atmospheric 01_MainMenu Backdrop")]
        public static void RunMainMenuBackdropUpgrade()
        {
            Directory.CreateDirectory(ParallaxDir);
            Directory.CreateDirectory(UiMenuDir);
            Directory.CreateDirectory(MaterialsDir);

            var sprites = GenerateAllBackdropSprites();
            Material litMat = EnsureSpriteMaterial($"{MaterialsDir}/Mat_MenuSpriteLit.mat", "Universal Render Pipeline/2D/Sprite-Lit-Default", null);
            Material unlitMat = EnsureSpriteMaterial($"{MaterialsDir}/Mat_MenuSpriteUnlit.mat", "Universal Render Pipeline/2D/Sprite-Unlit-Default", null);
            Material emberMat = EnsureSpriteMaterial($"{MaterialsDir}/Mat_MenuEmberParticle.mat", "Universal Render Pipeline/Particles/Unlit", sprites["MenuBG_ParticlePixel"].texture);
            Material fireflyMat = EnsureSpriteMaterial($"{MaterialsDir}/Mat_MenuFireflyParticle.mat", "Universal Render Pipeline/Particles/Unlit", sprites["MenuBG_ParticlePixel"].texture);

            string prevScene = SceneManager.GetActiveScene().path;
            Scene scene = EditorSceneManager.OpenScene(MainMenuScenePath, OpenSceneMode.Single);

            BuildMainMenuDiorama(scene, sprites, litMat, unlitMat, emberMat, fireflyMat);
            ApplyMainMenuUiPolish(scene);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            Phase5SpriteAtlasPrebuild.EnsureAllSpriteAtlases();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            if (!string.IsNullOrEmpty(prevScene) && File.Exists(prevScene) && prevScene != MainMenuScenePath)
            {
                EditorSceneManager.OpenScene(prevScene, OpenSceneMode.Single);
            }

            Debug.Log("[MainMenuBackdropTool] 01_MainMenu atmospheric 16-bit backdrop, Light2D, particles, and UI polish completed.");
        }

        // =====================================================================
        // SPRITE GENERATION (16 PPU, FilterMode.Point, Uncompressed)
        // =====================================================================
        private static Dictionary<string, Sprite> GenerateAllBackdropSprites()
        {
            var pending = new List<string>();
            void Make(string dir, string name, int w, int h, Action<Color32[], int, int> draw)
            {
                var px = new Color32[w * h];
                draw(px, w, h);
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                tex.SetPixels32(px);
                tex.Apply(false, false);
                byte[] png = tex.EncodeToPNG();
                UnityEngine.Object.DestroyImmediate(tex);
                string path = $"{dir}/{name}.png";
                File.WriteAllBytes(path, png);
                pending.Add(path);
            }

            // 3+1 Panoramic World Layers (640px wide = 40 world units @ 16 PPU)
            Make(ParallaxDir, "MenuBG_SkyTwilight", 640, 272, DrawTwilightSky);
            Make(ParallaxDir, "MenuBG_MountainsFar", 640, 160, DrawMountainsFar);
            Make(ParallaxDir, "MenuBG_HillsMid", 640, 128, DrawHillsMid);
            Make(ParallaxDir, "MenuBG_CampGround", 640, 80, DrawCampGround);

            // Sky, Camp & Particle Sprites (in UI/MainMenu -> auto-packed into UI_Atlas)
            Make(UiMenuDir, "MenuBG_MoonHalo", 64, 64, DrawMoonCrescent);
            Make(UiMenuDir, "MenuBG_CloudLarge", 88, 30, DrawCloudLarge);
            Make(UiMenuDir, "MenuBG_CloudSmall", 56, 22, DrawCloudSmall);
            Make(UiMenuDir, "MenuBG_StarSmall", 6, 6, DrawStarSmall);
            Make(UiMenuDir, "MenuBG_StarCross", 10, 10, DrawStarCross);
            Make(UiMenuDir, "MenuBG_Campfire1", 32, 32, (px, w, h) => DrawCampfireFrame(px, w, h, 0));
            Make(UiMenuDir, "MenuBG_Campfire2", 32, 32, (px, w, h) => DrawCampfireFrame(px, w, h, 1));
            Make(UiMenuDir, "MenuBG_Campfire3", 32, 32, (px, w, h) => DrawCampfireFrame(px, w, h, 2));
            Make(UiMenuDir, "MenuBG_FireGlow", 48, 48, DrawFireGlow);
            Make(UiMenuDir, "MenuBG_CampProps", 48, 32, DrawCampProps);
            Make(UiMenuDir, "MenuBG_ParticlePixel", 4, 4, DrawParticlePixel);

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var map = new Dictionary<string, Sprite>(pending.Count);
            for (int i = 0; i < pending.Count; i++)
            {
                string path = pending[i];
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
                    ti.ClearPlatformTextureSettings("Android");
                    ti.ClearPlatformTextureSettings("Standalone");
                    ti.ClearPlatformTextureSettings("iPhone");
                    ti.SaveAndReimport();
                }
                map[Path.GetFileNameWithoutExtension(path)] = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            }
            return map;
        }

        private static void Plot(Color32[] px, int w, int h, int x, int y, Color32 c)
        {
            if (x >= 0 && x < w && y >= 0 && y < h) px[y * w + x] = c;
        }

        private static void DrawTwilightSky(Color32[] px, int w, int h)
        {
            Color32[] stops =
            {
                new(238, 169, 107, 255), // 0: warm horizon amber-peach
                new(204, 118, 96, 255),  // 1: sunset rose
                new(124, 68, 102, 255),  // 2: twilight plum
                new(66, 48, 102, 255),   // 3: violet dusk
                new(30, 38, 82, 255),    // 4: deep indigo
                new(14, 20, 44, 255)     // 5: midnight zenith
            };
            float[] stopY = { 0.0f, 0.14f, 0.30f, 0.50f, 0.74f, 1.0f };

            for (int y = 0; y < h; y++)
            {
                float ny = y / (float)(h - 1);
                int idx = 0;
                while (idx < stopY.Length - 2 && ny > stopY[idx + 1]) idx++;
                float t = Mathf.InverseLerp(stopY[idx], stopY[idx + 1], ny);

                for (int x = 0; x < w; x++)
                {
                    float bayer = (Bayer4[x & 3, y & 3] + 0.5f) / 16f;
                    Color32 c = t > bayer ? stops[idx + 1] : stops[idx];
                    px[y * w + x] = c;
                }
            }
        }

        private static void DrawMountainsFar(Color32[] px, int w, int h)
        {
            Color32 ridgeHi = new(96, 94, 146, 255);
            Color32 slopeLit = new(62, 60, 104, 255);
            Color32 slopeDark = new(36, 34, 68, 255);
            Color32 mist = new(82, 70, 112, 255);

            // Height profile across 640px with dramatic peaks and a plateau for ruined tower at x~488
            float[] peakH = new float[w];
            float[] ridgeX = { 55, 138, 224, 315, 412, 488, 578 };
            float[] ridgeAmp = { 108, 136, 96, 144, 114, 122, 132 };
            for (int x = 0; x < w; x++)
            {
                float hVal = 42f;
                for (int i = 0; i < ridgeX.Length; i++)
                {
                    float d = Mathf.Abs(x - ridgeX[i]);
                    float span = 72f + (i % 2) * 20f;
                    if (d < span)
                    {
                        float crag = Mathf.Sin(x * 0.19f + i) * 4f + Mathf.Cos(x * 0.43f) * 2f;
                        hVal = Mathf.Max(hVal, 42f + (ridgeAmp[i] - 42f) * (1f - d / span) + crag);
                    }
                }
                // Flatten small plateau for ruined watchtower at x=480..500
                if (x >= 478 && x <= 502) hVal = 114f;
                peakH[x] = Mathf.Clamp(hVal, 24f, h - 10f);
            }

            for (int x = 0; x < w; x++)
            {
                int topY = Mathf.RoundToInt(peakH[x]);
                bool risingLeft = x > 0 && peakH[x] >= peakH[x - 1];
                for (int y = 0; y < topY; y++)
                {
                    Color32 c;
                    if (y >= topY - 2) c = ridgeHi;
                    else if (y < 26 && ((x + y) % 3 == 0 || y < 14)) c = mist;
                    else c = risingLeft ? slopeDark : slopeLit;
                    Plot(px, w, h, x, y, c);
                }
            }

            // Ruined watchtower silhouette on plateau (x=482..498, base y=114)
            Color32 towerCol = new(28, 24, 48, 255);
            for (int y = 114; y <= 142; y++)
            for (int x = 483; x <= 497; x++)
            {
                if (y > 136 && (x == 486 || x == 487 || x == 493 || x == 494)) continue; // crenellations
                if (y > 132 && x > 493) continue; // broken ruined corner
                Plot(px, w, h, x, y, towerCol);
            }
            // Tiny warm amber beacon window in tower
            Plot(px, w, h, 490, 128, new Color32(255, 198, 92, 255));
            Plot(px, w, h, 490, 129, new Color32(255, 232, 148, 255));
        }

        private static void DrawHillsMid(Color32[] px, int w, int h)
        {
            Color32 hillTop = new(34, 62, 64, 255);
            Color32 hillBody = new(22, 42, 48, 255);
            Color32 pineLit = new(28, 56, 54, 255);
            Color32 pineDark = new(16, 32, 36, 255);

            int[] hillH = new int[w];
            for (int x = 0; x < w; x++)
            {
                float y = 52f + Mathf.Sin(x * 0.018f) * 18f + Mathf.Cos(x * 0.043f) * 9f;
                hillH[x] = Mathf.Clamp(Mathf.RoundToInt(y), 24, 84);
                for (int yy = 0; yy < hillH[x]; yy++)
                    Plot(px, w, h, x, yy, yy >= hillH[x] - 3 ? hillTop : hillBody);
            }

            // Varied-size pixel pine trees along the rolling hills
            for (int tx = 8; tx < w - 8; tx += 13)
            {
                int jitter = (tx * 17) % 5 - 2;
                int cx = tx + jitter;
                int baseY = hillH[Mathf.Clamp(cx, 0, w - 1)] - 2;
                int treeH = 18 + ((tx * 7) % 18);
                for (int dy = 0; dy < treeH; dy++)
                {
                    int tier = (dy * 4) / treeH;
                    int halfW = Mathf.Max(1, ((treeH - dy) * 5) / treeH + (dy % 4 == 0 ? 1 : 0));
                    for (int dx = -halfW; dx <= halfW; dx++)
                    {
                        Color32 c = dx > 0 ? pineLit : pineDark;
                        if (tier == 3 && dx == 0) c = hillTop;
                        Plot(px, w, h, cx + dx, baseY + dy, c);
                    }
                }
            }

            // 3 cozy distant cottages with warm lit amber windows
            int[] cottageXs = { 132, 344, 536 };
            foreach (int cx in cottageXs)
            {
                int by = hillH[cx] - 1;
                for (int dy = 0; dy < 9; dy++)
                for (int dx = -7; dx <= 7; dx++)
                    Plot(px, w, h, cx + dx, by + dy, new Color32(38, 28, 34, 255));
                for (int dy = 0; dy < 6; dy++)
                for (int dx = -(8 - dy); dx <= (8 - dy); dx++)
                    Plot(px, w, h, cx + dx, by + 9 + dy, new Color32(62, 34, 34, 255));
                // Glowing warm windows
                Plot(px, w, h, cx - 3, by + 4, new Color32(255, 206, 88, 255));
                Plot(px, w, h, cx - 3, by + 5, new Color32(255, 236, 154, 255));
                Plot(px, w, h, cx + 3, by + 4, new Color32(255, 206, 88, 255));
                Plot(px, w, h, cx + 3, by + 5, new Color32(255, 236, 154, 255));
            }
        }

        private static void DrawCampGround(Color32[] px, int w, int h)
        {
            Color32 grassHi = new(82, 146, 74, 255);
            Color32 grassMid = new(54, 108, 56, 255);
            Color32 grassDark = new(34, 74, 44, 255);
            Color32 dirtTop = new(88, 56, 40, 255);
            Color32 dirtMid = new(62, 38, 30, 255);
            Color32 dirtDeep = new(38, 24, 24, 255);
            Color32 stoneHi = new(118, 122, 134, 255);
            Color32 stoneDark = new(74, 78, 90, 255);

            for (int x = 0; x < w; x++)
            {
                int surfaceY = 66 + Mathf.RoundToInt(Mathf.Sin(x * 0.032f) * 2.5f + Mathf.Cos(x * 0.09f) * 1.2f);
                for (int y = 0; y < surfaceY; y++)
                {
                    int depth = surfaceY - y;
                    Color32 c;
                    if (depth <= 2) c = (x % 3 == 0) ? grassHi : grassMid;
                    else if (depth <= 8) c = ((x + y) % 5 == 0) ? grassHi : (((x * 3 + y) % 4 == 0) ? grassDark : grassMid);
                    else if (depth <= 12) c = ((x + y * 2) % 3 == 0) ? grassDark : dirtTop;
                    else if (depth <= 28) c = ((x * 7 + y * 11) % 19 == 0) ? stoneDark : (((x + y) % 5 == 0) ? dirtTop : dirtMid);
                    else c = ((x * 13 + y * 7) % 23 == 0) ? dirtMid : dirtDeep;
                    Plot(px, w, h, x, y, c);
                }

                // Individual grass tufts & wildflowers
                if (x % 5 == 0)
                {
                    Plot(px, w, h, x, surfaceY, grassHi);
                    if (x % 15 == 0) Plot(px, w, h, x + 1, surfaceY + 1, grassHi);
                }
                if (x % 29 == 7)
                {
                    Color32 petal = ((x / 29) % 3) switch
                    {
                        0 => new Color32(252, 224, 108, 255),
                        1 => new Color32(220, 146, 242, 255),
                        _ => new Color32(246, 134, 118, 255)
                    };
                    Plot(px, w, h, x, surfaceY, grassMid);
                    Plot(px, w, h, x, surfaceY + 1, petal);
                }
            }

            // Scatter mossy cobblestones in camp ground
            for (int sx = 18; sx < w - 18; sx += 37)
            {
                int sy = 50 + (sx * 7) % 10;
                for (int dy = 0; dy < 3; dy++)
                for (int dx = 0; dx < 5; dx++)
                {
                    if ((dx == 0 || dx == 4) && dy == 2) continue;
                    Plot(px, w, h, sx + dx, sy + dy, dy == 2 ? stoneHi : stoneDark);
                }
            }
        }

        private static void DrawMoonCrescent(Color32[] px, int w, int h)
        {
            float cx = w * 0.5f;
            float cy = h * 0.5f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
                if (d > 11.5f && d < 28f)
                {
                    float a = Mathf.Clamp01(1f - (d - 11.5f) / 16.5f);
                    if ((Bayer4[x & 3, y & 3] + 0.5f) / 16f < a * 0.45f)
                        Plot(px, w, h, x, y, new Color32(224, 214, 248, (byte)(a * 95)));
                }
                if (d <= 11.5f)
                {
                    float dCut = Mathf.Sqrt((x - (cx + 4.8f)) * (x - (cx + 4.8f)) + (y - (cy + 3.2f)) * (y - (cy + 3.2f)));
                    if (dCut > 9.4f)
                    {
                        bool crater = ((x - 26) * (x - 26) + (y - 30) * (y - 30) <= 3);
                        Plot(px, w, h, x, y, crater ? new Color32(236, 206, 124, 255) : new Color32(255, 246, 204, 255));
                    }
                }
            }
        }

        private static void DrawCloudLarge(Color32[] px, int w, int h) => DrawPixelCloud(px, w, h, 4);
        private static void DrawCloudSmall(Color32[] px, int w, int h) => DrawPixelCloud(px, w, h, 3);

        private static void DrawPixelCloud(Color32[] px, int w, int h, int puffs)
        {
            Color32 top = new(196, 186, 224, 220);
            Color32 mid = new(132, 118, 168, 210);
            Color32 bot = new(194, 134, 138, 205); // subtle warm sunset underglow

            for (int i = 0; i < puffs; i++)
            {
                float fx = (i + 0.8f) / (puffs + 0.6f);
                float cx = fx * w;
                float cy = h * (0.42f + (i % 2) * 0.14f);
                float rx = w * (0.22f + (i == puffs / 2 ? 0.08f : 0f));
                float ry = h * (0.34f + (i == puffs / 2 ? 0.10f : 0f));

                for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float nx = (x - cx) / rx;
                    float ny = (y - cy) / ry;
                    if (nx * nx + ny * ny <= 1f && y >= 4)
                    {
                        Color32 c = y >= cy + 2 ? top : (y <= 6 ? bot : mid);
                        Plot(px, w, h, x, y, c);
                    }
                }
            }
        }

        private static void DrawStarSmall(Color32[] px, int w, int h)
        {
            Plot(px, w, h, 2, 2, Color.white); Plot(px, w, h, 3, 2, Color.white);
            Plot(px, w, h, 2, 3, Color.white); Plot(px, w, h, 3, 3, Color.white);
        }

        private static void DrawStarCross(Color32[] px, int w, int h)
        {
            Color32 dim = new(220, 232, 255, 160);
            for (int i = 1; i <= 8; i++)
            {
                Plot(px, w, h, 5, i, i is >= 4 and <= 6 ? Color.white : dim);
                Plot(px, w, h, i, 5, i is >= 4 and <= 6 ? Color.white : dim);
            }
            Plot(px, w, h, 4, 4, Color.white); Plot(px, w, h, 5, 4, Color.white);
            Plot(px, w, h, 4, 5, Color.white); Plot(px, w, h, 5, 5, Color.white);
        }

        private static void DrawCampfireFrame(Color32[] px, int w, int h, int frame)
        {
            Color32 stone = new(96, 102, 118, 255);
            Color32 stoneHi = new(142, 148, 164, 255);
            Color32 wood = new(118, 66, 36, 255);
            Color32 woodDark = new(72, 38, 22, 255);
            Color32 ember = new(255, 108, 36, 255);
            Color32 flameOut = new(246, 98, 32, 255);
            Color32 flameMid = new(255, 182, 54, 255);
            Color32 flameCore = new(255, 246, 178, 255);

            // Crossed oak logs
            for (int i = 0; i < 14; i++)
            {
                Plot(px, w, h, 9 + i, 5 + i / 3, wood);
                Plot(px, w, h, 9 + i, 4 + i / 3, woodDark);
                Plot(px, w, h, 22 - i, 5 + i / 3, wood);
                Plot(px, w, h, 22 - i, 4 + i / 3, woodDark);
            }
            // Stone ring
            for (int x = 8; x <= 23; x++)
            {
                Plot(px, w, h, x, 3, stoneHi);
                Plot(px, w, h, x, 2, stone);
                if (x >= 11 && x <= 20) Plot(px, w, h, x, 5, ember);
            }

            // Flickering 3-frame flame
            int sway = frame == 1 ? -1 : (frame == 2 ? 1 : 0);
            int flameH = frame == 1 ? 18 : (frame == 2 ? 17 : 16);
            for (int dy = 0; dy < flameH; dy++)
            {
                float ny = dy / (float)flameH;
                int halfW = Mathf.Max(1, Mathf.RoundToInt((1f - ny) * 6.5f));
                int cx = 16 + (dy > 6 ? sway : 0);
                for (int dx = -halfW; dx <= halfW; dx++)
                {
                    Color32 c = ny < 0.35f && Mathf.Abs(dx) <= 2 ? flameCore
                        : (ny < 0.72f && Mathf.Abs(dx) <= halfW - 1 ? flameMid : flameOut);
                    Plot(px, w, h, cx + dx, 6 + dy, c);
                }
            }
            if (frame != 0) Plot(px, w, h, 15 + sway * 2, 25, flameMid);
        }

        private static void DrawFireGlow(Color32[] px, int w, int h)
        {
            float cx = w * 0.5f;
            float cy = h * 0.5f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / (w * 0.5f);
                if (d < 1f)
                {
                    float a = (1f - d) * (1f - d);
                    Plot(px, w, h, x, y, new Color32(255, 174, 72, (byte)(a * 255)));
                }
            }
        }

        private static void DrawCampProps(Color32[] px, int w, int h)
        {
            // Small wooden supply crate + warm camp lantern post
            Color32 wood = new(134, 78, 42, 255);
            Color32 woodDark = new(82, 46, 24, 255);
            Color32 iron = new(74, 78, 92, 255);
            for (int y = 2; y <= 14; y++)
            for (int x = 6; x <= 19; x++)
            {
                bool edge = y == 2 || y == 14 || x == 6 || x == 19 || x - 6 == y - 2;
                Plot(px, w, h, x, y, edge ? woodDark : wood);
            }
            // Lantern post
            for (int y = 2; y <= 26; y++) Plot(px, w, h, 30, y, woodDark);
            for (int x = 30; x <= 37; x++) Plot(px, w, h, x, 26, woodDark);
            for (int y = 19; y <= 24; y++)
            for (int x = 35; x <= 39; x++)
            {
                bool frame = y == 19 || y == 24 || x == 35 || x == 39;
                Plot(px, w, h, x, y, frame ? iron : new Color32(255, 224, 114, 255));
            }
        }

        private static void DrawParticlePixel(Color32[] px, int w, int h)
        {
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool corner = (x == 0 || x == w - 1) && (y == 0 || y == h - 1);
                Plot(px, w, h, x, y, corner ? new Color32(255, 255, 255, 110) : Color.white);
            }
        }

        private static Material EnsureSpriteMaterial(string path, string shaderName, Texture2D mainTex)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find(shaderName) ?? Shader.Find("Sprites/Default");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader != shader)
            {
                mat.shader = shader;
            }
            if (mainTex != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
            if (mainTex != null && mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", mainTex);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        // =====================================================================
        // SCENE DIORAMA + UI RETOUCHES
        // =====================================================================
        private static void BuildMainMenuDiorama(
            Scene scene,
            Dictionary<string, Sprite> s,
            Material litMat,
            Material unlitMat,
            Material emberMat,
            Material fireflyMat)
        {
            // Deactivate legacy flat world objects
            string[] legacyNames = { "Menu_SkyBackdrop", "Menu_HorizonFloor", "Parallax_Mountains", "Parallax_Trees" };
            foreach (GameObject go in scene.GetRootGameObjects())
            {
                for (int i = 0; i < legacyNames.Length; i++)
                {
                    if (go.name == legacyNames[i]) go.SetActive(false);
                }
                if (go.name == "MainMenuDiorama") UnityEngine.Object.DestroyImmediate(go);
                if (go.name == "Global Light 2D" && go.TryGetComponent<Light2D>(out var gl))
                {
                    gl.color = new Color(0.76f, 0.82f, 0.98f, 1f);
                    gl.intensity = 0.78f;
                }
            }

            var diorama = new GameObject("MainMenuDiorama");
            Transform root = diorama.transform;

            // 1. Sky + Crescent Moon + Stars + Clouds
            CreateWorldSprite(root, "SkyTwilight", s["MenuBG_SkyTwilight"], new Vector3(0f, 1.5f, 0f), new Vector3(1.12f, 1.05f, 1f), -60, unlitMat);
            CreateWorldSprite(root, "MoonCrescent", s["MenuBG_MoonHalo"], new Vector3(10.6f, 7.1f, 0f), new Vector3(1.25f, 1.25f, 1f), -58, unlitMat);

            var starsRoot = new GameObject("StarsRoot").transform;
            starsRoot.SetParent(root, false);
            var starList = new List<SpriteRenderer>();
            var rng = new System.Random(1601);
            for (int i = 0; i < 24; i++)
            {
                float sx = -16.5f + (float)rng.NextDouble() * 33f;
                float sy = 2.6f + (float)rng.NextDouble() * 6.8f;
                Sprite sp = (i % 4 == 0) ? s["MenuBG_StarCross"] : s["MenuBG_StarSmall"];
                float sc = 0.65f + (float)rng.NextDouble() * 0.55f;
                var sr = CreateWorldSprite(starsRoot, $"Star_{i}", sp, new Vector3(sx, sy, 0f), new Vector3(sc, sc, 1f), -57, unlitMat);
                sr.color = (i % 3 == 0) ? new Color(1f, 0.94f, 0.76f, 1f) : new Color(0.86f, 0.93f, 1f, 1f);
                starList.Add(sr);
            }

            var cloudsRoot = new GameObject("CloudsRoot").transform;
            cloudsRoot.SetParent(root, false);
            var cloudTransforms = new Transform[6];
            float[] cloudSpeeds = { 0.22f, 0.34f, 0.18f, 0.29f, 0.24f, 0.38f };
            float[] cloudXs = { -15f, -7f, 1.5f, 8.5f, 14f, -19f };
            float[] cloudYs = { 7.4f, 5.8f, 8.1f, 6.2f, 4.9f, 4.4f };
            for (int i = 0; i < 6; i++)
            {
                Sprite csp = (i % 2 == 0) ? s["MenuBG_CloudLarge"] : s["MenuBG_CloudSmall"];
                var sr = CreateWorldSprite(cloudsRoot, $"Cloud_{i}", csp, new Vector3(cloudXs[i], cloudYs[i], 0f), Vector3.one * (1.05f + (i % 2) * 0.2f), -55, unlitMat);
                sr.color = new Color(1f, 1f, 1f, 0.88f);
                cloudTransforms[i] = sr.transform;
            }

            // 2. Three Parallax Depth Layers
            CreateWorldSprite(root, "MountainsFar", s["MenuBG_MountainsFar"], new Vector3(0f, 0.75f, 0f), new Vector3(1.12f, 1.05f, 1f), -45, litMat);
            CreateWorldSprite(root, "HillsMid", s["MenuBG_HillsMid"], new Vector3(0f, -2.0f, 0f), new Vector3(1.12f, 1.05f, 1f), -35, litMat);
            CreateWorldSprite(root, "CampGround", s["MenuBG_CampGround"], new Vector3(0f, -5.05f, 0f), new Vector3(1.12f, 1.05f, 1f), -20, litMat);

            // 3. Unobstructed Camp Composition (left props + right clearing campfire & heroes)
            CreateWorldSprite(root, "LeftCampProps", s["MenuBG_CampProps"], new Vector3(-8.4f, -3.95f, 0f), new Vector3(1.35f, 1.35f, 1f), -12, litMat);

            var fireSr = CreateWorldSprite(root, "Campfire", s["MenuBG_Campfire1"], new Vector3(9.6f, -4.10f, 0f), new Vector3(1.75f, 1.75f, 1f), -10, unlitMat);
            var glowSr = CreateWorldSprite(fireSr.transform, "CampfireGlow", s["MenuBG_FireGlow"], new Vector3(0f, 0.25f, 0f), new Vector3(2.6f, 2.2f, 1f), -11, unlitMat);
            glowSr.color = new Color(1f, 0.66f, 0.28f, 0.36f);

            var lightGo = new GameObject("CampfireLight2D", typeof(Light2D));
            lightGo.transform.SetParent(fireSr.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 0.45f, 0f);
            var light2d = lightGo.GetComponent<Light2D>();
            light2d.lightType = Light2D.LightType.Point;
            light2d.color = new Color(1f, 0.62f, 0.24f, 1f);
            light2d.intensity = 1.85f;
            light2d.pointLightInnerRadius = 1.2f;
            light2d.pointLightOuterRadius = 7.4f;
            light2d.falloffIntensity = 0.55f;

            CreateEmberParticles(fireSr.transform, emberMat);
            CreateFireflyParticles(root, fireflyMat);

            // Heroes placed cleanly in the open right clearing (no panel covers them!)
            var menuUi = UnityEngine.Object.FindAnyObjectByType<MainMenuUI>(FindObjectsInactive.Include);
            Sprite vgSp = null, mySp = null;
            if (menuUi != null)
            {
                var soMenu = new SerializedObject(menuUi);
                vgSp = soMenu.FindProperty("vanguardSprite").objectReferenceValue as Sprite;
                mySp = soMenu.FindProperty("mysticSprite").objectReferenceValue as Sprite;
            }
            var heroTransforms = new List<Transform>();
            if (vgSp != null)
            {
                float sVg = 2.4f / Mathf.Max(0.25f, vgSp.bounds.size.y);
                var vg = CreateWorldSprite(root, "HeroVanguard", vgSp, new Vector3(7.45f, -3.72f, 0f), Vector3.one * sVg, -9, litMat);
                heroTransforms.Add(vg.transform);
            }
            if (mySp != null)
            {
                float sMy = 2.4f / Mathf.Max(0.25f, mySp.bounds.size.y);
                var my = CreateWorldSprite(root, "HeroMystic", mySp, new Vector3(11.75f, -3.72f, 0f), Vector3.one * sMy, -9, litMat);
                my.flipX = true;
                heroTransforms.Add(my.transform);
            }

            // Disable old duplicate UI overlay children while keeping animator active
            var canvasGo = Array.Find(scene.GetRootGameObjects(), go => go.name == "HUDCanvas");
            Transform safeRoot = canvasGo != null ? (canvasGo.transform.Find("SafeAreaRoot") ?? canvasGo.transform) : null;
            if (safeRoot != null && safeRoot.Find("ScenicSkyOverlay") is Transform oldOverlay)
            {
                for (int i = 0; i < oldOverlay.childCount; i++)
                    oldOverlay.GetChild(i).gameObject.SetActive(false);
                if (oldOverlay.TryGetComponent<Image>(out var ovImg)) ovImg.enabled = false;
            }

            var animator = UnityEngine.Object.FindAnyObjectByType<MainMenuBackdropAnimator>(FindObjectsInactive.Include)
                ?? diorama.AddComponent<MainMenuBackdropAnimator>();
            var soAnim = new SerializedObject(animator);
            AssignArray(soAnim.FindProperty("worldClouds"), cloudTransforms);
            AssignFloatArray(soAnim.FindProperty("worldCloudSpeeds"), cloudSpeeds);
            AssignArray(soAnim.FindProperty("worldStars"), starList.ToArray());
            soAnim.FindProperty("worldCampfireRenderer").objectReferenceValue = fireSr;
            AssignArray(soAnim.FindProperty("campfireFrames"), new UnityEngine.Object[] { s["MenuBG_Campfire1"], s["MenuBG_Campfire2"], s["MenuBG_Campfire3"] });
            soAnim.FindProperty("worldCampfireGlowRenderer").objectReferenceValue = glowSr;
            soAnim.FindProperty("campfireLight2D").objectReferenceValue = light2d;
            AssignArray(soAnim.FindProperty("worldHeroTransforms"), heroTransforms.ToArray());
            soAnim.ApplyModifiedPropertiesWithoutUndo();
        }

        private static SpriteRenderer CreateWorldSprite(Transform parent, string name, Sprite sprite, Vector3 pos, Vector3 scale, int sortingOrder, Material mat)
        {
            var go = new GameObject(name, typeof(SpriteRenderer));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var sr = go.GetComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = sortingOrder;
            if (mat != null) sr.sharedMaterial = mat;
            return sr;
        }

        private static void CreateEmberParticles(Transform parent, Material mat)
        {
            var go = new GameObject("CampfireEmbers", typeof(ParticleSystem));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            var ps = go.GetComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 4f;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.09f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.56f, 0.16f, 1f), new Color(1f, 0.88f, 0.38f, 1f));
            main.gravityModifier = -0.18f;
            main.maxParticles = 32;

            var emission = ps.emission;
            emission.rateOverTime = 7f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.25f;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.45f;
            noise.frequency = 0.8f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.72f, 0.26f), 0f), new GradientColorKey(new Color(1f, 0.38f, 0.14f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sortingOrder = -8;
            if (mat != null) psr.sharedMaterial = mat;
        }

        private static void CreateFireflyParticles(Transform parent, Material mat)
        {
            var go = new GameObject("AmbientFireflies", typeof(ParticleSystem));
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, -2.5f, 0f);
            var ps = go.GetComponent<ParticleSystem>();
            var main = ps.main;
            main.duration = 6f;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.40f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.14f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.96f, 0.45f, 0.9f), new Color(0.76f, 1f, 0.46f, 0.9f));
            main.maxParticles = 24;

            var emission = ps.emission;
            emission.rateOverTime = 4.5f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(28f, 5.8f, 0.1f);

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.55f;
            noise.frequency = 0.45f;

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.95f, 0.48f), 0f), new GradientColorKey(new Color(0.84f, 1f, 0.52f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.45f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sortingOrder = -7;
            if (mat != null) psr.sharedMaterial = mat;
        }

        private static void ApplyMainMenuUiPolish(Scene scene)
        {
            var canvasGo = Array.Find(scene.GetRootGameObjects(), go => go.name == "HUDCanvas");
            if (canvasGo != null)
            {
                Transform safeRoot = canvasGo.transform.Find("SafeAreaRoot") ?? canvasGo.transform;
                if (safeRoot.Find("CloudSyncBar") is RectTransform cloudBar)
                {
                    cloudBar.sizeDelta = new Vector2(880f, 58f);
                    if (cloudBar.Find("CloudStatusText") is RectTransform st)
                    {
                        st.anchoredPosition = new Vector2(44f, 0f);
                        st.sizeDelta = new Vector2(536f, 44f);
                    }
                    if (cloudBar.Find("CloudSyncBtn") is RectTransform btnRt)
                    {
                        btnRt.anchoredPosition = new Vector2(-12f, 0f);
                        btnRt.sizeDelta = new Vector2(272f, 44f);
                        if (btnRt.Find("Label")?.GetComponent<TextMeshProUGUI>() is TextMeshProUGUI lbl)
                        {
                            lbl.rectTransform.offsetMin = new Vector2(14f, 4f);
                            lbl.rectTransform.offsetMax = new Vector2(-14f, -4f);
                            lbl.enableAutoSizing = true;
                            lbl.fontSizeMin = 12f;
                            lbl.fontSizeMax = 17f;
                            lbl.textWrappingMode = TextWrappingModes.NoWrap;
                        }
                    }
                }
            }

            var menuUi = UnityEngine.Object.FindAnyObjectByType<MainMenuUI>(FindObjectsInactive.Include);
            var db = AssetDatabase.LoadAssetAtPath<ItemDatabaseSO>(ItemDatabasePath);
            if (menuUi != null && db != null)
            {
                var so = new SerializedObject(menuUi);
                so.FindProperty("itemDatabase").objectReferenceValue = db;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void AssignArray(SerializedProperty prop, UnityEngine.Object[] objs)
        {
            if (prop == null || objs == null) return;
            prop.arraySize = objs.Length;
            for (int i = 0; i < objs.Length; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = objs[i];
        }

        private static void AssignFloatArray(SerializedProperty prop, float[] vals)
        {
            if (prop == null || vals == null) return;
            prop.arraySize = vals.Length;
            for (int i = 0; i < vals.Length; i++)
                prop.GetArrayElementAtIndex(i).floatValue = vals[i];
        }
    }
}
