using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.U2D;
using UnityEngine;
using UnityEngine.U2D;

namespace PixelFrontier.Editor
{
    /// <summary>
    /// Generates and maintains the 4 SpriteAtlas V2 assets (UI_Atlas, Town_Atlas, Characters_Atlas, World_Atlas)
    /// automatically before builds and via Builder invocations (GDD §8).
    /// </summary>
    public sealed class Phase5SpriteAtlasPrebuild : IPreprocessBuildWithReport
    {
        public const string AtlasesFolder = "Assets/_Project/Art/Atlases";
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            EnsureAllSpriteAtlases();
        }

        public static void EnsureAllSpriteAtlases()
        {
            EditorSettings.spritePackerMode = SpritePackerMode.SpriteAtlasV2;
            if (!Directory.Exists(AtlasesFolder))
            {
                Directory.CreateDirectory(AtlasesFolder);
            }

            BuildOrUpdateAtlas(
                $"{AtlasesFolder}/UI_Atlas.spriteatlasv2",
                new[] { "Assets/_Project/Art/Sprites/UI", "Assets/_Project/Art/Sprites/Items" });

            BuildOrUpdateAtlas(
                $"{AtlasesFolder}/Town_Atlas.spriteatlasv2",
                new[] { "Assets/_Project/Art/Sprites/Tilesets" });

            BuildOrUpdateAtlas(
                $"{AtlasesFolder}/Characters_Atlas.spriteatlasv2",
                new[] { "Assets/_Project/Art/Sprites/Characters", "Assets/_Project/Art/Sprites/Enemies", "Assets/_Project/Art/Sprites/Pets" });

            BuildOrUpdateAtlas(
                $"{AtlasesFolder}/World_Atlas.spriteatlasv2",
                new[] { "Assets/_Project/Art/Sprites/Traps" });

            AssetDatabase.SaveAssets();
        }

        private static void BuildOrUpdateAtlas(string atlasPath, string[] sourceFolders)
        {
            var validFolders = new List<string>();
            for (int i = 0; i < sourceFolders.Length; i++)
            {
                if (AssetDatabase.IsValidFolder(sourceFolders[i]))
                {
                    validFolders.Add(sourceFolders[i]);
                }
            }
            if (validFolders.Count == 0) return;

            string[] guids = AssetDatabase.FindAssets("t:Sprite", validFolders.ToArray());
            var sprites = new List<Object>(guids.Length);
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                if (!path.StartsWith("Assets/")) continue;
                Sprite s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                if (s != null) sprites.Add(s);
            }

            if (sprites.Count == 0) return;

            SpriteAtlasAsset atlasAsset;
            if (File.Exists(atlasPath))
            {
                atlasAsset = SpriteAtlasAsset.Load(atlasPath);
                var runtimeAtlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(atlasPath);
                if (runtimeAtlas != null)
                {
                    Object[] existing = runtimeAtlas.GetPackables();
                    if (existing != null && existing.Length > 0)
                    {
                        atlasAsset.Remove(existing);
                    }
                }
            }
            else
            {
                atlasAsset = new SpriteAtlasAsset();
            }

            atlasAsset.Add(sprites.ToArray());
            SpriteAtlasAsset.Save(atlasAsset, atlasPath);
            AssetDatabase.ImportAsset(atlasPath);

            var importer = AssetImporter.GetAtPath(atlasPath) as SpriteAtlasImporter;
            if (importer != null)
            {
                var texSettings = importer.textureSettings;
                texSettings.filterMode = FilterMode.Point;
                texSettings.generateMipMaps = false;
                texSettings.sRGB = true;
                importer.textureSettings = texSettings;

                var packSettings = importer.packingSettings;
                packSettings.padding = 4;
                packSettings.enableRotation = false;
                packSettings.enableTightPacking = false;
                importer.packingSettings = packSettings;

                bool dungeonAtlas = Path.GetFileNameWithoutExtension(atlasPath) == "World_Atlas";
                var androidSettings = new TextureImporterPlatformSettings
                {
                    name = "Android",
                    overridden = true,
                    maxTextureSize = 2048,
                    format = dungeonAtlas ? TextureImporterFormat.RGBA32 : TextureImporterFormat.ASTC_4x4,
                    textureCompression = dungeonAtlas ? TextureImporterCompression.Uncompressed : TextureImporterCompression.Compressed,
                    compressionQuality = 100
                };
                importer.SetPlatformSettings(androidSettings);

                importer.includeInBuild = true;
                importer.SaveAndReimport();
            }
        }
    }
}
