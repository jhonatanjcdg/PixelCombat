using PixelFrontier.Core;
using UnityEngine;

namespace PixelFrontier.World
{
    /// <summary>
    /// Activates visible TownHub Trophy Hall pedestals based on defeated bosses & unlocked achievements (Phase 8).
    /// </summary>
    public sealed class TownTrophyDisplay : MonoBehaviour
    {
        [SerializeField] private GameObject[] trophyPedestals;

        private void Start()
        {
            RefreshTrophies(GameManager.Instance?.CurrentSaveData?.codex);
        }

        public void ConfigureForTests(GameObject[] pedestals)
        {
            trophyPedestals = pedestals;
        }

        public int RefreshTrophies(CodexSaveData codex)
        {
            if (trophyPedestals == null) return 0;
            int totalUnlocked = 0;
            if (codex != null)
            {
                codex.EnsureInitialized();
                totalUnlocked = codex.defeatedBossIds.Count + codex.unlockedAchievementIds.Count;
            }

            int visible = 0;
            for (int i = 0; i < trophyPedestals.Length; i++)
            {
                if (trophyPedestals[i] == null) continue;
                bool show = i < totalUnlocked;
                trophyPedestals[i].SetActive(show);
                if (show) visible++;
            }
            return visible;
        }
    }
}
