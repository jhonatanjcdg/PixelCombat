using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace PixelFrontier.Editor
{
    public static class Phase5VisualCaptureUtility
    {
        private const string OutputFolder = "docs/screenshots/phase5";
        private static readonly string[] TargetScenes =
        {
            "Assets/_Project/Scenes/02_TownHub.unity",
            "Assets/_Project/Scenes/03_Exploration.unity"
        };

        [MenuItem("PixelFrontier/Phase 5/Capture Before Screenshots")]
        public static void CaptureBeforeScreenshots()
        {
            CaptureAll("before");
        }

        [MenuItem("PixelFrontier/Phase 5/Capture After Screenshots")]
        public static void CaptureAfterScreenshots()
        {
            CaptureAll("after");
        }

        private static void CaptureAll(string prefix)
        {
            string fullDir = Path.Combine(Directory.GetCurrentDirectory(), OutputFolder);
            Directory.CreateDirectory(fullDir);

            for (int i = 0; i < TargetScenes.Length; i++)
            {
                string scenePath = TargetScenes[i];
                if (!File.Exists(scenePath)) continue;

                EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
                Camera cam = Camera.main;
                if (cam == null) cam = Object.FindAnyObjectByType<Camera>();
                if (cam == null) continue;

                string sceneName = Path.GetFileNameWithoutExtension(scenePath);
                string filePath = Path.Combine(fullDir, $"{prefix}_{sceneName}.png");
                RenderCameraToPng(cam, filePath, 960, 540);
                Debug.Log($"[Phase5Capture] Saved {filePath}");
            }

            if (File.Exists("Assets/_Project/Scenes/00_Boot.unity"))
            {
                EditorSceneManager.OpenScene("Assets/_Project/Scenes/00_Boot.unity", OpenSceneMode.Single);
            }
            AssetDatabase.Refresh();
        }

        private static void RenderCameraToPng(Camera cam, string filePath, int width, int height)
        {
            RenderTexture prevActive = RenderTexture.active;
            RenderTexture prevTarget = cam.targetTexture;

            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            try
            {
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                tex.Apply();
                File.WriteAllBytes(filePath, tex.EncodeToPNG());
            }
            finally
            {
                cam.targetTexture = prevTarget;
                RenderTexture.active = prevActive;
                Object.DestroyImmediate(rt);
                Object.DestroyImmediate(tex);
            }
        }
    }
}
