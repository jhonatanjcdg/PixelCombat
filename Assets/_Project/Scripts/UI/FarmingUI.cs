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
    /// Town Medicinal Garden & Agriculture UI modal (Phase 8).
    /// </summary>
    public sealed class FarmingUI : MonoBehaviour
    {
        [SerializeField] private TextMeshProUGUI plotsSummaryText;
        [SerializeField] private TextMeshProUGUI statusText;
        [SerializeField] private UnityEngine.UI.Button plantButton;
        [SerializeField] private UnityEngine.UI.Button waterButton;
        [SerializeField] private UnityEngine.UI.Button harvestButton;
        [SerializeField] private UnityEngine.UI.Button closeButton;

        private readonly UnityEngine.UI.Button[] _plotButtons = new UnityEngine.UI.Button[FarmingSystem.MaxFarmPlots];
        private readonly UnityEngine.UI.Button[] _cropButtons = new UnityEngine.UI.Button[6];
        private int _selectedPlot;
        private CropType _selectedCrop = CropType.HealingHerb;

        private void Awake()
        {
            BuildUiIfNeeded();
            UIStyleToolkit.ApplyUniformModalTheme(this);
            if (plantButton != null) plantButton.onClick.AddListener(HandlePlant);
            if (waterButton != null) waterButton.onClick.AddListener(HandleWater);
            if (harvestButton != null) harvestButton.onClick.AddListener(HandleHarvest);
            if (closeButton != null) closeButton.onClick.AddListener(HandleCloseClicked);

            for (int i = 0; i < _plotButtons.Length; i++)
            {
                if (_plotButtons[i] == null) continue;
                int idx = i;
                _plotButtons[i].onClick.AddListener(() => SelectPlot(idx));
            }
            for (int i = 0; i < _cropButtons.Length && i < FarmingSystem.AllCrops.Count; i++)
            {
                if (_cropButtons[i] == null) continue;
                CropType cType = FarmingSystem.AllCrops[i].Type;
                _cropButtons[i].onClick.AddListener(() => SelectCrop(cType));
            }
        }

        private void OnDestroy()
        {
            if (plantButton != null) plantButton.onClick.RemoveListener(HandlePlant);
            if (waterButton != null) waterButton.onClick.RemoveListener(HandleWater);
            if (harvestButton != null) harvestButton.onClick.RemoveListener(HandleHarvest);
            if (closeButton != null) closeButton.onClick.RemoveListener(HandleCloseClicked);
            for (int i = 0; i < _plotButtons.Length; i++)
            {
                if (_plotButtons[i] != null) _plotButtons[i].onClick.RemoveAllListeners();
            }
            for (int i = 0; i < _cropButtons.Length; i++)
            {
                if (_cropButtons[i] != null) _cropButtons[i].onClick.RemoveAllListeners();
            }
        }

        private void OnEnable()
        {
            BuildUiIfNeeded();
            Refresh();
        }

        public void SelectPlot(int index) { _selectedPlot = Mathf.Clamp(index, 0, FarmingSystem.MaxFarmPlots - 1); Refresh(); }
        public void SelectCrop(CropType crop) { _selectedCrop = crop; Refresh(); }

        public void Refresh()
        {
            BuildUiIfNeeded();
            var farm = FarmingSystem.Instance;
            if (farm == null) return;

            int count = farm.UnlockedPlotCount;
            if (_selectedPlot >= count) _selectedPlot = 0;

            for (int i = 0; i < _plotButtons.Length; i++)
            {
                if (_plotButtons[i] == null) continue;
                bool unlocked = i < count;
                _plotButtons[i].interactable = unlocked;
                var img = _plotButtons[i].GetComponent<Image>();
                if (img != null)
                {
                    img.color = !unlocked
                        ? UIStyleToolkit.MutedBtnTint
                        : (i == _selectedPlot ? UIStyleToolkit.ReadyGreenTint : UIStyleToolkit.TabWoodInactiveTint);
                }
            }

            for (int i = 0; i < _cropButtons.Length && i < FarmingSystem.AllCrops.Count; i++)
            {
                if (_cropButtons[i] == null) continue;
                var img = _cropButtons[i].GetComponent<Image>();
                if (img != null)
                {
                    img.color = FarmingSystem.AllCrops[i].Type == _selectedCrop
                        ? UIStyleToolkit.ReadyGreenTint
                        : UIStyleToolkit.TabWoodInactiveTint;
                }
            }

            if (plotsSummaryText != null)
            {
                var sb = new StringBuilder();
                sb.AppendLine($"<b>Jardín Medicinal</b> ({count} parcelas activas) · Semilla: <b>{FarmingSystem.GetCrop(_selectedCrop).DisplayName}</b>");
                for (int i = 0; i < count; i++)
                {
                    FarmPlotState p = farm.GetPlot(i);
                    string marker = i == _selectedPlot ? "> " : "• ";
                    if (!p.HasCrop) sb.AppendLine($"{marker}Parcela {i + 1}: Vacía");
                    else if (p.IsReady) sb.AppendLine($"{marker}Parcela {i + 1}: {FarmingSystem.GetCrop(p.Crop).DisplayName} [LISTA]");
                    else sb.AppendLine($"{marker}Parcela {i + 1}: {FarmingSystem.GetCrop(p.Crop).DisplayName} ({Mathf.CeilToInt(p.RemainingSeconds)}s){(p.Watered ? " [Regada]" : "")}");
                }
                plotsSummaryText.text = sb.ToString();
            }

            FarmPlotState sel = farm.GetPlot(_selectedPlot);
            if (plantButton != null) plantButton.interactable = sel != null && !sel.HasCrop;
            if (waterButton != null) waterButton.interactable = sel != null && sel.HasCrop && !sel.Watered && !sel.IsReady;
            if (harvestButton != null) harvestButton.interactable = sel != null && sel.IsReady;
        }

        private void HandlePlant()
        {
            if (FarmingSystem.Instance != null && FarmingSystem.Instance.PlantCrop(_selectedPlot, _selectedCrop))
            {
                FarmingSystem.Instance.SaveToPlayerData(GameManager.Instance?.CurrentSaveData);
                if (statusText != null) statusText.text = $"Sembraste {FarmingSystem.GetCrop(_selectedCrop).DisplayName} en Parcela {_selectedPlot + 1}.";
            }
            else if (statusText != null)
            {
                statusText.text = "Selecciona una parcela vacía desbloqueada.";
            }
            Refresh();
        }

        private void HandleWater()
        {
            if (FarmingSystem.Instance != null && FarmingSystem.Instance.WaterPlot(_selectedPlot))
            {
                if (statusText != null) statusText.text = $"Parcela {_selectedPlot + 1} regada (-35% tiempo).";
            }
            Refresh();
        }

        private void HandleHarvest()
        {
            var inv = InventoryManager.Instance;
            var db = inv != null ? inv.ItemDatabase : null;
            if (FarmingSystem.Instance != null && FarmingSystem.Instance.HarvestPlot(_selectedPlot, inv, db, out string yieldId, out int qty))
            {
                FarmingSystem.Instance.SaveToPlayerData(GameManager.Instance?.CurrentSaveData);
                if (statusText != null) statusText.text = $"¡Cosechaste {qty}x {yieldId}!";
            }
            else if (statusText != null)
            {
                statusText.text = "No hay cultivo listo o la mochila está llena.";
            }
            Refresh();
        }

        private void HandleCloseClicked()
        {
            if (UIModalManager.Instance != null) UIModalManager.Instance.CloseModal(gameObject);
            else gameObject.SetActive(false);
        }

        private void BuildUiIfNeeded()
        {
            if (plotsSummaryText != null && plantButton != null) return;

            var rt = GetComponent<RectTransform>();
            if (rt == null) rt = gameObject.AddComponent<RectTransform>();
            if (rt.sizeDelta.sqrMagnitude < 1f) rt.sizeDelta = new Vector2(800f, 540f);

            var bg = GetComponent<Image>();
            if (bg == null) bg = gameObject.AddComponent<Image>();
            bg.color = UIStyleToolkit.WoodInnerBg;

            CreateText("TitleText", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -14f), new Vector2(-120f, 40f), "JARDÍN MEDICINAL", 24f, TextAlignmentOptions.Center, UIStyleToolkit.GoldHeaderText);

            closeButton = CreateBtn("CloseBtn", "X", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-16f, -14f), new Vector2(44f, 38f), UIStyleToolkit.TabWoodInactiveTint);

            // 10 Plot selector buttons (2 rows x 5)
            for (int i = 0; i < FarmingSystem.MaxFarmPlots; i++)
            {
                int col = i % 5;
                int row = i / 5;
                _plotButtons[i] = CreateBtn($"PlotBtn_{i}", $"P{i + 1}", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(-280f + col * 140f, -62f - row * 38f), new Vector2(128f, 32f), UIStyleToolkit.TabWoodInactiveTint);
            }

            // 6 Crop selector buttons
            for (int i = 0; i < FarmingSystem.AllCrops.Count && i < _cropButtons.Length; i++)
            {
                int col = i % 3;
                int row = i / 3;
                _cropButtons[i] = CreateBtn($"CropBtn_{i}", FarmingSystem.AllCrops[i].DisplayName, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(-240f + col * 240f, -144f - row * 38f), new Vector2(226f, 32f), UIStyleToolkit.TabWoodInactiveTint);
            }

            if (plotsSummaryText == null)
            {
                plotsSummaryText = CreateText("PlotsSummaryText", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
                    Vector2.zero, Vector2.zero, string.Empty, 16f, TextAlignmentOptions.TopLeft, UIStyleToolkit.ParchmentBright);
                var pRt = plotsSummaryText.rectTransform;
                pRt.offsetMin = new Vector2(28f, 102f);
                pRt.offsetMax = new Vector2(-28f, -226f);
            }

            if (statusText == null)
            {
                statusText = CreateText("StatusText", new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                    new Vector2(0f, 68f), new Vector2(-48f, 28f), string.Empty, 15f, TextAlignmentOptions.Center, UIStyleToolkit.GoldHeaderText);
            }

            plantButton = CreateBtn("PlantBtn", "PLANTAR", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-210f, 18f), new Vector2(180f, 40f), UIStyleToolkit.ReadyGreenTint);
            waterButton = CreateBtn("WaterBtn", "REGAR", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 18f), new Vector2(180f, 40f), UIStyleToolkit.UpgradeAmberTint);
            harvestButton = CreateBtn("HarvestBtn", "COSECHAR", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(210f, 18f), new Vector2(180f, 40f), UIStyleToolkit.ReadyGreenTint);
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
