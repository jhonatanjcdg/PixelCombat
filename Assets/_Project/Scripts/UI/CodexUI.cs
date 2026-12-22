using System.Text;
using PixelFrontier.Core;
using PixelFrontier.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Tabbed Codex & Achievements modal (Bestiary, Items, Bosses, Pets, Stats, Achievements) (Phase 8).
    /// </summary>
    public sealed class CodexUI : MonoBehaviour
    {
        public enum CodexTab { Bestiary = 0, Items = 1, Bosses = 2, Pets = 3, Stats = 4, Achievements = 5 }

        [SerializeField] private TextMeshProUGUI contentText;
        [SerializeField] private UnityEngine.UI.Button closeButton;

        private readonly UnityEngine.UI.Button[] _tabButtons = new UnityEngine.UI.Button[6];
        private UnityEngine.UI.Button _claimAchievementsButton;
        private CodexTab _activeTab = CodexTab.Bestiary;

        private void Awake()
        {
            BuildUiIfNeeded();
            UIStyleToolkit.ApplyUniformModalTheme(this);
            if (closeButton != null) closeButton.onClick.AddListener(HandleCloseClicked);
            for (int i = 0; i < _tabButtons.Length; i++)
            {
                if (_tabButtons[i] == null) continue;
                CodexTab tab = (CodexTab)i;
                _tabButtons[i].onClick.AddListener(() => SelectTab(tab));
            }
            if (_claimAchievementsButton != null)
            {
                _claimAchievementsButton.onClick.AddListener(HandleClaimAllAchievements);
            }
        }

        private void OnDestroy()
        {
            if (closeButton != null) closeButton.onClick.RemoveListener(HandleCloseClicked);
            for (int i = 0; i < _tabButtons.Length; i++)
            {
                if (_tabButtons[i] != null) _tabButtons[i].onClick.RemoveAllListeners();
            }
            if (_claimAchievementsButton != null) _claimAchievementsButton.onClick.RemoveListener(HandleClaimAllAchievements);
        }

        private void OnEnable()
        {
            BuildUiIfNeeded();
            Refresh();
        }

        public void SelectTab(CodexTab tab)
        {
            _activeTab = tab;
            Refresh();
        }

        public void Refresh()
        {
            BuildUiIfNeeded();
            UpdateTabVisuals();

            var sys = CodexAchievementSystem.Instance;
            CodexSaveData codex = sys != null ? sys.Codex : GameManager.Instance?.CurrentSaveData?.codex;

            if (_claimAchievementsButton != null)
            {
                bool showClaim = _activeTab == CodexTab.Achievements && sys != null && codex != null;
                _claimAchievementsButton.gameObject.SetActive(showClaim);
                if (showClaim)
                {
                    bool anyClaimable = false;
                    foreach (var a in CodexAchievementSystem.AllAchievements)
                    {
                        if (sys.IsAchievementUnlocked(a.AchievementId) && !sys.IsAchievementClaimed(a.AchievementId))
                        {
                            anyClaimable = true;
                            break;
                        }
                    }
                    _claimAchievementsButton.interactable = anyClaimable;
                }
            }

            if (contentText == null) return;
            if (codex == null)
            {
                contentText.text = "Sin datos del Códice.";
                return;
            }
            codex.EnsureInitialized();

            var sb = new StringBuilder();
            switch (_activeTab)
            {
                case CodexTab.Bestiary:
                    sb.AppendLine($"<b>Bestiario ({codex.discoveredEnemyIds.Count} especies)</b>");
                    if (codex.discoveredEnemyIds.Count == 0)
                        sb.AppendLine("Derrota enemigos en Exploración, Arena o Supervivencia para registrarlos.");
                    for (int i = 0; i < codex.discoveredEnemyIds.Count; i++)
                    {
                        int kills = i < codex.enemyKillCounts.Count ? codex.enemyKillCounts[i] : 0;
                        sb.AppendLine($"• {codex.discoveredEnemyIds[i]}: {kills} derrotados");
                    }
                    break;
                case CodexTab.Items:
                    sb.AppendLine($"<b>Objetos descubiertos ({codex.discoveredItemIds.Count})</b>");
                    if (codex.discoveredItemIds.Count == 0)
                        sb.AppendLine("Recoge recursos y botín para completar tu libro de objetos.");
                    for (int i = 0; i < codex.discoveredItemIds.Count; i++) sb.AppendLine($"• {codex.discoveredItemIds[i]}");
                    break;
                case CodexTab.Bosses:
                    sb.AppendLine($"<b>Jefes derrotados ({codex.defeatedBossIds.Count})</b>");
                    if (codex.defeatedBossIds.Count == 0)
                        sb.AppendLine("Aún no has vencido jefes de bioma o arena.");
                    for (int i = 0; i < codex.defeatedBossIds.Count; i++) sb.AppendLine($"• {codex.defeatedBossIds[i]} [OK]");
                    break;
                case CodexTab.Pets:
                    sb.AppendLine($"<b>Mascotas descubiertas ({codex.discoveredPetIds.Count})</b>");
                    if (codex.discoveredPetIds.Count == 0)
                        sb.AppendLine("Incuba huevos en la Incubadora para registrar mascotas.");
                    for (int i = 0; i < codex.discoveredPetIds.Count; i++) sb.AppendLine($"• {codex.discoveredPetIds[i]}");
                    break;
                case CodexTab.Stats:
                    sb.AppendLine("<b>Estadísticas Personales</b>");
                    sb.AppendLine($"Enemigos derrotados: {codex.totalEnemiesDefeated}");
                    sb.AppendLine($"Peces capturados: {codex.totalFishCaught}");
                    sb.AppendLine($"Cultivos cosechados: {codex.totalCropsHarvested}");
                    sb.AppendLine($"Edificios mejorados: {codex.totalBuildingsUpgraded}");
                    sb.AppendLine($"Trofeos desbloqueados: {codex.defeatedBossIds.Count + codex.unlockedAchievementIds.Count}");
                    break;
                case CodexTab.Achievements:
                    sb.AppendLine($"<b>Logros ({codex.unlockedAchievementIds.Count}/{CodexAchievementSystem.AllAchievements.Count})</b>");
                    foreach (var a in CodexAchievementSystem.AllAchievements)
                    {
                        bool unlocked = codex.unlockedAchievementIds.Contains(a.AchievementId);
                        bool claimed = codex.claimedAchievementIds.Contains(a.AchievementId);
                        string mark = claimed ? "[RECLAMADO]" : (unlocked ? "[OK]" : "[PENDIENTE]");
                        sb.AppendLine($"{mark} <b>{a.Title}</b>: {a.Description} (+{a.RewardGold}g, +{a.RewardGems} gem)");
                    }
                    break;
            }
            contentText.text = sb.ToString();
        }

        private void HandleClaimAllAchievements()
        {
            var sys = CodexAchievementSystem.Instance;
            PlayerSaveData save = GameManager.Instance?.CurrentSaveData;
            if (sys == null || save == null) return;

            bool anyClaimed = false;
            foreach (var a in CodexAchievementSystem.AllAchievements)
            {
                if (sys.TryClaimAchievement(a.AchievementId, save))
                {
                    anyClaimed = true;
                }
            }
            if (anyClaimed) GameManager.Instance?.SaveGame();
            Refresh();
        }

        private void HandleCloseClicked()
        {
            if (UIModalManager.Instance != null) UIModalManager.Instance.CloseModal(gameObject);
            else gameObject.SetActive(false);
        }

        private void UpdateTabVisuals()
        {
            for (int i = 0; i < _tabButtons.Length; i++)
            {
                if (_tabButtons[i] == null) continue;
                var img = _tabButtons[i].GetComponent<Image>();
                if (img != null)
                {
                    img.color = (int)_activeTab == i ? UIStyleToolkit.ReadyGreenTint : UIStyleToolkit.TabWoodInactiveTint;
                }
            }
        }

        private void BuildUiIfNeeded()
        {
            if (contentText != null && _tabButtons[0] != null) return;

            var rt = GetComponent<RectTransform>();
            if (rt == null) rt = gameObject.AddComponent<RectTransform>();
            if (rt.sizeDelta.sqrMagnitude < 1f) rt.sizeDelta = new Vector2(780f, 520f);

            var bg = GetComponent<Image>();
            if (bg == null) bg = gameObject.AddComponent<Image>();
            bg.color = UIStyleToolkit.WoodInnerBg;

            CreateText("TitleText", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -14f), new Vector2(-120f, 40f), "CÓDICE Y LOGROS", 24f, TextAlignmentOptions.Center, UIStyleToolkit.GoldHeaderText);

            closeButton = CreateBtn("CloseBtn", "X", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-16f, -14f), new Vector2(44f, 38f), UIStyleToolkit.TabWoodInactiveTint);

            string[] tabNames = { "Bestiario", "Ítems", "Jefes", "Mascotas", "Estadíst.", "Logros" };
            float startX = -305f;
            float stepX = 122f;
            for (int i = 0; i < tabNames.Length; i++)
            {
                _tabButtons[i] = CreateBtn($"TabBtn_{i}", tabNames[i], new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(startX + i * stepX, -62f), new Vector2(114f, 36f), UIStyleToolkit.TabWoodInactiveTint);
            }

            if (contentText == null)
            {
                contentText = CreateText("ContentText", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, string.Empty, 16f, TextAlignmentOptions.TopLeft, UIStyleToolkit.ParchmentBright);
                var cRt = contentText.rectTransform;
                cRt.offsetMin = new Vector2(28f, 68f);
                cRt.offsetMax = new Vector2(-28f, -110f);
            }

            _claimAchievementsButton = CreateBtn("ClaimAchievementsBtn", "RECLAMAR LOGROS", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 18f), new Vector2(230f, 40f), UIStyleToolkit.ReadyGreenTint);
            _claimAchievementsButton.gameObject.SetActive(false);
        }

        private TextMeshProUGUI CreateText(string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, string text, float fontSize, TextAlignmentOptions align, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = align;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }

        private UnityEngine.UI.Button CreateBtn(string name, string label, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color tint)
        {
            var btn = UIStyleToolkit.CreateStyledButton(name, transform, null, tint, label, null, 15f, out _);
            var rt = btn.GetComponent<RectTransform>();
            rt.anchorMin = aMin;
            rt.anchorMax = aMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return btn;
        }
    }
}
