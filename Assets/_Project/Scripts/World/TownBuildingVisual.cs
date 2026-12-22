using UnityEngine;

namespace PixelFrontier.World
{
    /// <summary>
    /// Updates a TownHub building's visual appearance (scale, tier ornaments, tint) as it upgrades (Phase 8).
    /// </summary>
    public sealed class TownBuildingVisual : MonoBehaviour
    {
        [SerializeField] private TownBuildingType buildingType = TownBuildingType.Blacksmith;
        [SerializeField] private SpriteRenderer targetRenderer;
        [SerializeField] private GameObject[] tierOrnaments;

        private Vector3 _baseScale = Vector3.one;
        private int _appliedLevel = 1;

        public TownBuildingType BuildingType => buildingType;
        public int AppliedLevel => _appliedLevel;

        private void Awake()
        {
            _baseScale = transform.localScale;
            if (targetRenderer == null) targetRenderer = GetComponent<SpriteRenderer>();
        }

        private void Start()
        {
            if (TownProgressionSystem.Instance != null)
            {
                ApplyLevelVisual(TownProgressionSystem.Instance.GetLevel(buildingType));
            }
        }

        public void ConfigureForTests(TownBuildingType type, SpriteRenderer sr = null, GameObject[] ornaments = null)
        {
            buildingType = type;
            targetRenderer = sr;
            tierOrnaments = ornaments;
            _baseScale = transform.localScale;
        }

        public void ApplyLevelVisual(int level)
        {
            _appliedLevel = Mathf.Clamp(level, 1, TownProgressionSystem.MaxBuildingLevel);
            float scaleMult = 1f + (_appliedLevel - 1) * 0.05f;
            transform.localScale = _baseScale * scaleMult;

            if (targetRenderer != null)
            {
                float tintBoost = 0.88f + (_appliedLevel - 1) * 0.03f;
                targetRenderer.color = new Color(tintBoost, tintBoost, 1f, 1f);
            }

            if (tierOrnaments != null)
            {
                for (int i = 0; i < tierOrnaments.Length; i++)
                {
                    if (tierOrnaments[i] != null)
                    {
                        tierOrnaments[i].SetActive(_appliedLevel >= i + 2);
                    }
                }
            }
        }
    }
}
