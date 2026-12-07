using PixelFrontier.Combat;
using UnityEngine;

namespace PixelFrontier.World
{
    public enum GameModeType
    {
        Exploration,
        Arena,
        Survival
    }

    [CreateAssetMenu(menuName = "PixelFrontier/WorldConfig")]
    public class WorldConfigSO : ScriptableObject
    {
        public string worldId;
        public string displayName;
        public GameModeType mode = GameModeType.Exploration;
        public string sceneName = "03_Exploration";
        public int recommendedLevel = 1;
        public int defaultSeed = 12345;
        public Color ambientColor = Color.white;
        public EnemyDataSO[] enemyPool;
        public GameObject[] resourcePool;
        public GameObject bossPrefab;

        [Header("Biome Multi-Layer Parallax Backgrounds (v0.7.1)")]
        public Sprite skyBackgroundSprite;
        public Sprite farParallaxSprite;
        public Sprite midParallaxSprite;
    }

    public static class WorldSelectionState
    {
        public static WorldConfigSO SelectedWorld { get; set; }
        public static int SessionGoldEarned { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            SelectedWorld = null;
            SessionGoldEarned = 0;
        }
    }
}
