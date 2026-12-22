using System.Text;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.World;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Interactive UI modal for upgrading all 10 TownHub buildings (Phase 8).
    /// </summary>
    public sealed class TownProgressionUI : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI detailsText;
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private UnityEngine.UI.Button upgradeButton;
        [SerializeField] private UnityEngine.UI.Button closeButton;

        private readonly UnityEngine.UI.Button[] _buildingButtons = new UnityEngine.UI.Button[10];
        private readonly TextMeshProUGUI[] _buildingLabels = new TextMeshProUGUI[10];
        private TownBuildingType _selected = TownBuildingType.Blacksmith;

        private void Awake()
        {
            BuildUiIfNeeded();
            UIStyleToolkit.ApplyUniformModalTheme(this);
            if (upgradeButton != null) upgradeButton.onClick.AddListener(HandleUpgradeClicked);
            if (closeButton != null) closeButton.onClick.AddListener(HandleCloseClicked);

            var defs = TownProgressionSystem.AllDefinitions;
            for (int i = 0; i < _buildingButtons.Length && i < defs.Count; i++)
            {
                if (_buildingButtons[i] == null) continue;
                TownBuildingType bType = defs[i].Type;
                _buildingButtons[i].onClick.AddListener(() => SelectBuilding(bType));
            }
        }

        private void OnDestroy()
        {
            if (upgradeButton != null) upgradeButton.onClick.RemoveListener(HandleUpgradeClicked);
            if (closeButton != null) closeButton.onClick.RemoveListener(HandleCloseClicked);
            for (int i = 0; i < _buildingButtons.Length; i++)
            {
                if (_buildingButtons[i] != null) _buildingButtons[i].onClick.RemoveAllListeners();
            }
        }

        private void OnEnable()
        {
            BuildUiIfNeeded();
            Refresh();
        }

        public void SelectBuilding(TownBuildingType type)
        {
            _selected = type;
            Refresh();
        }

        public void Refresh()
        {
            BuildUiIfNeeded();
            var sys = TownProgressionSystem.Instance;
            var defs = TownProgressionSystem.AllDefinitions;
            for (int i = 0; i < _buildingButtons.Length && i < defs.Count; i++)
            {
                if (_buildingButtons[i] == null) continue;
                int bLvl = sys != null ? sys.GetLevel(defs[i].Type) : 1;
                if (_buildingLabels[i] != null)
                {
                    _buildingLabels[i].text = $"{defs[i].DisplayName} ({bLvl})";
                }
                var img = _buildingButtons[i].GetComponent<Image>();
                if (img != null)
                {
                    img.color = defs[i].Type == _selected ? UIStyleToolkit.ReadyGreenTint : UIStyleToolkit.TabWoodInactiveTint;
                }
            }

            if (detailsText == null) return;
            int lvl = sys != null ? sys.GetLevel(_selected) : 1;
            TownBuildingDefinition def = TownProgressionSystem.GetDefinition(_selected);
            var (gold, pMat, sMat) = TownProgressionSystem.GetUpgradeCost(_selected, lvl);

            var sb = new StringBuilder();
            sb.AppendLine($"<b>{def.DisplayName}</b> (Nv.{lvl}/{TownProgressionSystem.MaxBuildingLevel})");
            sb.AppendLine(def.FunctionSummary);
            if (_selected == TownBuildingType.Blacksmith)
            {
                sb.AppendLine("<b>Maestría de Ranura</b> · +1 a +10 y encantamientos");
                sb.AppendLine("Cambia una pieza por otra para conservar las mejoras. Si dejas la ranura vacía, las pierdes.");
            }
            if (lvl >= TownProgressionSystem.MaxBuildingLevel)
                sb.Append("Nivel máximo alcanzado");
            else
                sb.Append($"Mejora Nv.{lvl + 1}: {gold} Oro · {pMat}x {def.PrimaryMatId} · {sMat}x {def.SecondaryMatId}");
            detailsText.text = sb.ToString();

            if (upgradeButton != null) upgradeButton.interactable = lvl < TownProgressionSystem.MaxBuildingLevel;
        }

        private void HandleUpgradeClicked()
        {
            var sys = TownProgressionSystem.Instance;
            if (sys == null) return;
            bool ok = sys.TryUpgradeBuilding(_selected, GameManager.Instance?.CurrentSaveData, InventoryManager.Instance, out string msg);
            if (statusText != null) statusText.text = msg;
            if (ok) GameManager.Instance?.SaveGame();
            Refresh();
        }

        private void HandleCloseClicked()
        {
            if (UIModalManager.Instance != null) UIModalManager.Instance.CloseModal(gameObject);
            else gameObject.SetActive(false);
        }

        private void BuildUiIfNeeded()
        {
            if (detailsText != null && upgradeButton != null && _buildingButtons[0] != null) return;

            var rt = GetComponent<RectTransform>();
            if (rt == null) rt = gameObject.AddComponent<RectTransform>();
            if (rt.sizeDelta.sqrMagnitude < 1f) rt.sizeDelta = new Vector2(820f, 540f);

            var bg = GetComponent<Image>();
            if (bg == null) bg = gameObject.AddComponent<Image>();
            bg.color = UIStyleToolkit.WoodInnerBg;

            CreateText("TitleText", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -14f), new Vector2(-120f, 40f), "MEJORA DEL PUEBLO", 24f, TextAlignmentOptions.Center, UIStyleToolkit.GoldHeaderText);

            closeButton = CreateBtn("CloseBtn", "X", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-16f, -14f), new Vector2(44f, 38f), UIStyleToolkit.TabWoodInactiveTint, out _);

            var defs = TownProgressionSystem.AllDefinitions;
            for (int i = 0; i < _buildingButtons.Length && i < defs.Count; i++)
            {
                int col = i % 2;
                int row = i / 2;
                _buildingButtons[i] = CreateBtn($"BuildingBtn_{i}", defs[i].DisplayName, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(-190f + col * 380f, -64f - row * 42f), new Vector2(360f, 36f), UIStyleToolkit.TabWoodInactiveTint, out _buildingLabels[i]);
            }

            if (detailsText == null)
            {
                detailsText = CreateText("DetailsText", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, string.Empty, 16f, TextAlignmentOptions.TopLeft, UIStyleToolkit.ParchmentBright);
                var dRt = detailsText.rectTransform;
                dRt.offsetMin = new Vector2(28f, 102f);
                dRt.offsetMax = new Vector2(-28f, -280f);
            }

            if (statusText == null)
            {
                statusText = CreateText("StatusText", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 68f), new Vector2(-48f, 28f), string.Empty, 15f, TextAlignmentOptions.Center, UIStyleToolkit.GoldHeaderText);
            }

            upgradeButton = CreateBtn("UpgradeBtn", "MEJORAR EDIFICIO", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 18f), new Vector2(240f, 42f), UIStyleToolkit.UpgradeAmberTint, out _);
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

        private UnityEngine.UI.Button CreateBtn(string name, string label, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color tint, out TextMeshProUGUI lbl)
        {
            var btn = UIStyleToolkit.CreateStyledButton(name, transform, null, tint, label, null, 14f, out lbl);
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
