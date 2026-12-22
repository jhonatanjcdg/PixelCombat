using System.Text;
using PixelFrontier.Core;
using PixelFrontier.World;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    /// <summary>
    /// End-of-run Survival summary modal displaying all 8 metrics, personal best badge,
    /// rewards earned, and Retry / Return to Town actions (Phase 7).
    /// </summary>
    public sealed class SurvivalResultsUI : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI titleText;
        [SerializeField] private TextMeshProUGUI summaryText;
        [SerializeField] private UnityEngine.UI.Button retryButton;
        [SerializeField] private UnityEngine.UI.Button returnTownButton;

        private void Awake()
        {
            BuildUiIfNeeded();
            UIStyleToolkit.ApplyUniformModalTheme(this);
            if (TryGetComponent<UIModalEntry>(out var entry))
            {
                entry.NonDismissible = true;
            }
            if (retryButton != null) retryButton.onClick.AddListener(HandleRetryClicked);
            if (returnTownButton != null) returnTownButton.onClick.AddListener(HandleReturnTownClicked);
        }

        private void OnDestroy()
        {
            if (retryButton != null) retryButton.onClick.RemoveListener(HandleRetryClicked);
            if (returnTownButton != null) returnTownButton.onClick.RemoveListener(HandleReturnTownClicked);
        }

        public void ShowResults(SurvivalSessionStatsData stats, int personalBest, bool isNewRecord)
        {
            BuildUiIfNeeded();
            if (titleText != null)
            {
                titleText.text = isNewRecord ? "RESUMEN DE SUPERVIVENCIA *" : "RESUMEN DE SUPERVIVENCIA";
            }
            if (summaryText != null)
            {
                summaryText.text = FormatResultsSummary(stats, personalBest, isNewRecord);
            }
            if (UIModalManager.Instance != null) UIModalManager.Instance.OpenModal(gameObject, nonDismissible: true);
            else gameObject.SetActive(true);
        }

        public static string FormatResultsSummary(SurvivalSessionStatsData stats, int personalBest, bool isNewRecord)
        {
            stats ??= new SurvivalSessionStatsData();
            string recordBadge = isNewRecord ? " <color=#FFD84D>* ¡NUEVO RÉCORD!</color>" : string.Empty;

            var sb = new StringBuilder();
            sb.AppendLine($"Noches sobrevividas: <b>{stats.nightsSurvived}</b>");
            sb.AppendLine($"Enemigos derrotados: <b>{stats.enemiesDefeated}</b>");
            sb.AppendLine($"Jefes vencidos: <b>{stats.bossesDefeated}</b>");
            sb.AppendLine($"Recursos obtenidos: <b>{stats.resourcesGathered}</b>");
            sb.AppendLine($"Estructuras construidas: <b>{stats.structuresBuilt}</b>");
            sb.AppendLine($"Daño realizado: <b>{stats.totalDamageDealt}</b>");
            sb.AppendLine($"Récord personal: <b>{Mathf.Max(personalBest, stats.nightsSurvived)} noches</b>{recordBadge}");
            sb.Append($"Recompensas: <b>+{stats.rewardTokens} Tokens</b> · <b>+{stats.rewardGold} Oro</b>");
            return sb.ToString();
        }

        private void HandleRetryClicked()
        {
            UIModalManager.Instance?.CloseModal(gameObject, force: true);
            gameObject.SetActive(false);
            CoopRuntimeBridge.IsLocalInputPaused = false;
            Time.timeScale = 1f;
            if (SceneLoader.Instance != null) SceneLoader.Instance.LoadScene("05_Survival", useFade: true);
            else SceneManager.LoadScene("05_Survival");
        }

        private void HandleReturnTownClicked()
        {
            UIModalManager.Instance?.CloseModal(gameObject, force: true);
            gameObject.SetActive(false);
            CoopRuntimeBridge.IsLocalInputPaused = false;
            Time.timeScale = 1f;
            if (SceneLoader.Instance != null) SceneLoader.Instance.LoadScene("02_TownHub", useFade: true);
            else SceneManager.LoadScene("02_TownHub");
        }

        private void BuildUiIfNeeded()
        {
            if (summaryText != null) return;

            var rt = GetComponent<RectTransform>();
            if (rt != null && rt.sizeDelta.sqrMagnitude < 1f)
            {
                rt.sizeDelta = new Vector2(560f, 440f);
            }
            var bg = GetComponent<UnityEngine.UI.Image>();
            if (bg == null) bg = gameObject.AddComponent<UnityEngine.UI.Image>();
            bg.color = UIStyleToolkit.WoodInnerBg;

            var titleGo = new GameObject("TitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleGo.transform.SetParent(transform, false);
            var tRt = titleGo.GetComponent<RectTransform>();
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f);
            tRt.anchoredPosition = new Vector2(0f, -18f);
            tRt.sizeDelta = new Vector2(-32f, 40f);
            titleText = titleGo.GetComponent<TextMeshProUGUI>();
            titleText.alignment = TextAlignmentOptions.Center;
            titleText.fontSize = 24f;
            titleText.color = UIStyleToolkit.GoldHeaderText;

            var sumGo = new GameObject("SummaryText", typeof(RectTransform), typeof(TextMeshProUGUI));
            sumGo.transform.SetParent(transform, false);
            var sRt = sumGo.GetComponent<RectTransform>();
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(1f, 1f);
            sRt.offsetMin = new Vector2(28f, 76f);
            sRt.offsetMax = new Vector2(-28f, -68f);
            summaryText = sumGo.GetComponent<TextMeshProUGUI>();
            summaryText.fontSize = 18f;
            summaryText.color = UIStyleToolkit.ParchmentBright;
            summaryText.alignment = TextAlignmentOptions.TopLeft;

            retryButton = CreateBtn("RetryBtn", "REINTENTAR", new Vector2(-115f, 24f));
            returnTownButton = CreateBtn("TownBtn", "VOLVER AL PUEBLO", new Vector2(115f, 24f));
        }

        private UnityEngine.UI.Button CreateBtn(string name, string text, Vector2 pos)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image), typeof(UnityEngine.UI.Button));
            go.transform.SetParent(transform, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(200f, 42f);
            var img = go.GetComponent<UnityEngine.UI.Image>();
            img.color = UIStyleToolkit.ReadyGreenTint;
            var btn = go.GetComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;

            var lGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
            lGo.transform.SetParent(go.transform, false);
            var lrt = lGo.GetComponent<RectTransform>();
            lrt.anchorMin = Vector2.zero;
            lrt.anchorMax = Vector2.one;
            lrt.offsetMin = Vector2.zero;
            lrt.offsetMax = Vector2.zero;
            var tmp = lGo.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = 16f;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = UIStyleToolkit.GoldHeaderText;
            tmp.raycastTarget = false;
            return btn;
        }
    }
}
